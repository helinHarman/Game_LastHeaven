using System.Collections.Generic;
using System.IO;
using LastHaven.Items;
using LastHaven.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Üç haritaya oyuncuyu yönlendiren yol, lamba ve eşya izi EKLER.
    /// Haritaları yeniden üretmez: duvar, ağaç, sandık, zombi, tabela ve görevlere dokunmaz.
    /// - Yol: sadece zemin karosunu değiştirir (engel olan karelere boyamaz). Her toprak kare, komşularına
    ///   bakılarak kenarı yumuşak bir karoyla değiştirilir (BlendDirt), böylece yol çime karışır.
    /// - Lambalar ve eşyalar: her sahnede "GuidePath" adlı nesnenin altına konur.
    /// Tekrar çalıştırınca eski yol görünümünü temizler, "GuidePath" altını silip yeniden kurar
    /// (lambaları elle taşıdıysan yerleri plandaki haline döner).
    /// Kullanım: LAST HAVEN > Haritaları Yönlendirici Yap (Play modunda DEĞİLKEN)
    /// </summary>
    public static class MapGuidanceBuilder
    {
        private const string Root = Phase7ContentBuilder.Root;
        private const string TileFolder = Root + "/Sprites/Placeholders/Tiles";
        private const string PathFolder = TileFolder + "/Path";
        private const string PropFolder = Root + "/Sprites/Placeholders/Props";
        private const string PickupPrefabPath = Root + "/Prefabs/Items/ItemPickup.prefab";
        private const string LanternPath = Root + "/Prefabs/Environment/GuideLantern.prefab";
        private const string StreetLampPath = Root + "/Prefabs/Environment/GuideStreetLamp.prefab";
        private const string GroupName = "GuidePath";

        private static readonly Color Warm = new Color(1f, 0.8f, 0.55f);
        private static readonly Color Green = new Color(0.62f, 0.95f, 0.7f);
        private static readonly Color Blue = new Color(0.62f, 0.76f, 1f);
        private static readonly Color Orange = new Color(1f, 0.68f, 0.42f);

        // İşlenen sahnenin bilgileri.
        private static Scene scene;
        private static MapLayers layers;
        private static Transform group;
        private static int painted, lamps, items;
        private static readonly List<string> Report = new List<string>();

        // =====================================================================
        // HARİTA PLANLARI (sayılar: Tilemap kare koordinatları)
        // =====================================================================

        private static void Settlement()
        {
            // Aracın ilk sürümünün düz boyadığı kareler.
            Replace("tile_path", "tile_dirt", 17, -6, 18, -5);
            Replace("tile_path", "tile_grass");

            Trail(1.25f, 0, -1, 1, -4, 3, -7, 9, -7.6f, 15, -7, 18, -5); // Başlangıç -> kamp ateşi
            Trail(1.1f, 6, -7, 7, -3, 6, 1, 6.5f, 4);                // Kuzey yolu: Ölü Şehir
            Trail(1.25f, 3, -7, -3, -8, -7, -9, -10.5f, -8, -11.5f, -5); // Batı yolu: Orman
            BlendDirt("g");

            // Hep yanan fenerler: başlangıçtan kamp ateşine.
            Lamp(LanternPath, "Lamp_Camp_1", -1, -4, Warm);
            Lamp(LanternPath, "Lamp_Camp_2", 12, -5, Warm);

            // Yol açılınca yanan fenerler.
            MapTransition city = FindExit("ToDeadCity"), forest = FindExit("ToForest");
            Lamp(LanternPath, "Lamp_North_1", 8, 0, Warm, city);
            Lamp(LanternPath, "Lamp_North_2", 4, 4, Warm, city);
            Lamp(LanternPath, "Lamp_West_1", -4, -6, Warm, forest);
            Lamp(LanternPath, "Lamp_West_2", -9, -6, Warm, forest);

            Item("Trail_Wood_1", "wood", 1, 1, -4);
            Item("Trail_Wood_2", "wood", 1, 5, -7);
            Item("Trail_Wood_3", "wood", 1, 11, -7);
            Item("Trail_Bandage", "bandage", 1, 7, 0);
            Item("Trail_Water", "water_bottle", 1, -7, -8);
        }

        private static void DeadCity()
        {
            Tile lineV = GetTile("tile_asphalt_line_v"), lineH = GetTile("tile_asphalt_line_h");
            Tile paving = GetTile("tile_sidewalk_worn");
            Paint(lineV, -1, -20, -1, -4);   // Girişten kavşağa silik şerit
            Paint(lineH, -18, -1, -4, -1);   // Kavşaktan batıya (market, depo)
            Paint(lineH, 3, -1, 15, -1);     // Kavşaktan doğuya (eczane, polis)
            Paint(paving, -18, 3, -17, 5);   // Market kapısı
            Paint(paving, 12, 3, 13, 5);     // Eczane kapısı
            Paint(paving, -18, -6, -17, -4); // Depo kapısı
            Paint(paving, 14, -6, 15, -4);   // Polis merkezi kapısı

            Lamp(StreetLampPath, "Lamp_Exit", -4, -19, Warm);
            Lamp(StreetLampPath, "Lamp_Avenue_1", 3, -13, Warm);
            Lamp(StreetLampPath, "Lamp_Avenue_2", -4, -7, Warm);
            Lamp(StreetLampPath, "Lamp_Corner", 3, 3, Warm);

            // Her binanın kapısında kendi rengi: uzaktan ayırt edilsin.
            Lamp(StreetLampPath, "Lamp_Market", -16, 5, Warm);
            Lamp(StreetLampPath, "Lamp_Pharmacy", 14, 5, Green);
            Lamp(StreetLampPath, "Lamp_Warehouse", -16, -6, Orange);
            Lamp(StreetLampPath, "Lamp_Police", 17, -6, Blue);

            Item("Trail_Bandage", "bandage", 1, 0, -14);
            Item("Trail_Canned_1", "canned_food", 1, 1, -7);
            Item("Trail_Water", "water_bottle", 1, -8, 0);
            Item("Trail_Canned_2", "canned_food", 1, -14, 1);
            Item("Trail_Metal", "metal", 1, -17, -4);
            Item("Trail_Ammo", "pistol_ammo", 3, 15, -4);
        }

        private static void Forest()
        {
            Replace("tile_path", "tile_dirt"); // Aracın ilk sürümünün düz boyadığı kareler.

            // Var olan patikanın kenarlarını yer yer genişletir, düz çizgi görünümünü bozar.
            Trail(1.7f, 27, 0, 21, 0.9f, 13, -1, 5, 1, -1, -0.8f, -5, 0);
            Trail(1.7f, -5, 0, -5.6f, 3, -5, 5, -11, 4.2f, -17.5f, 5);
            BlendDirt("f");
            BlendGrass();

            Lamp(LanternPath, "Lamp_Path_1", 21, 3, Warm);
            Lamp(LanternPath, "Lamp_Path_2", 11, -4, Warm);
            Lamp(LanternPath, "Lamp_Path_3", 3, 3, Warm);
            Lamp(LanternPath, "Lamp_Turn", -8, 2, Warm);
            Lamp(LanternPath, "Lamp_Cabin", -20, 6, Orange);
            Lamp(LanternPath, "Lamp_Cabin_Inside", -17, 12, Orange);

            Item("Trail_Bandage", "bandage", 1, 18, 0);
            Item("Trail_Wood_1", "wood", 2, 10, 0);
            Item("Trail_Canned", "canned_food", 1, 2, 0);
            Item("Trail_Wood_2", "wood", 2, -5, 3);
            Item("Trail_Ammo", "pistol_ammo", 3, -12, 5);
        }

        // =====================================================================
        // Araç
        // =====================================================================

        [MenuItem("LAST HAVEN/Haritaları Yönlendirici Yap")]
        private static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play modundan çık.", "Tamam");
                return;
            }
            if (!AssetsReady()) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Report.Clear();
            string openedBefore = SceneManager.GetActiveScene().path;
            Apply(Phase7ContentBuilder.SettlementScenePath, "Sığınak", Settlement);
            Apply(Phase7ContentBuilder.CityScenePath, "Ölü Şehir", DeadCity);
            Apply(Phase7ContentBuilder.ForestScenePath, "Orman", Forest);
            AssetDatabase.DeleteAsset(TileFolder + "/tile_path.asset"); // İlk sürümün artık kullanılmayan karosu.
            AssetDatabase.DeleteAsset(TileFolder + "/tile_path.png");
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(openedBefore)) EditorSceneManager.OpenScene(openedBefore, OpenSceneMode.Single);

            string message = string.Join("\n", Report);
            Debug.Log("[MapGuidanceBuilder] " + message.Replace("\n", " | "));
            EditorUtility.DisplayDialog("LAST HAVEN", message, "Tamam");
        }

        /// <summary>Bir sahneyi açar, planı uygular ve kaydeder.</summary>
        private static void Apply(string scenePath, string label, System.Action plan)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            {
                Report.Add($"UYARI: {label} sahnesi bulunamadı ({scenePath}).");
                return;
            }
            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            layers = MapLayers.Find(scene);
            if (layers.ground == null)
            {
                Report.Add($"UYARI: {label} sahnesinde zemin Tilemap'i bulunamadı.");
                return;
            }
            group = CreateEmptyGroup();
            painted = lamps = items = 0;
            plan();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Report.Add($"{label}: {painted} zemin karesi, {lamps} lamba, {items} eşya.");
        }

        private static bool AssetsReady()
        {
            string missing = null;
            foreach (string prefix in new[] { "tile_path_g_", "tile_path_f_", "tile_grass_f_" })
            {
                if (!SliceSheet(prefix)) missing = $"Path/{prefix}sheet.png";
            }
            foreach (string tile in new[] { "tile_dirt", "tile_grass", "tile_asphalt_line_v", "tile_asphalt_line_h", "tile_sidewalk_worn" })
            {
                if (GetTile(tile) == null) missing = tile;
            }
            if (GetTile("tile_path_g_255", PathFolder) == null) missing = "Path/tile_path_g_255";
            if (GetTile("tile_path_f_255", PathFolder) == null) missing = "Path/tile_path_f_255";
            if (GetTile("tile_grass_f_255", PathFolder) == null) missing = "Path/tile_grass_f_255";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PickupPrefabPath) == null) missing = PickupPrefabPath;
            if (CreateLampPrefab(LanternPath, "prop_lantern", 0.8f, 5.5f) == null) missing = "prop_lantern";
            if (CreateLampPrefab(StreetLampPath, "prop_street_lamp", 1.6f, 7f) == null) missing = "prop_street_lamp";
            if (missing == null) return true;
            EditorUtility.DisplayDialog("LAST HAVEN", "Gerekli dosya bulunamadı: " + missing, "Tamam");
            return false;
        }

        // ---------------- Yerleştirme ----------------

        /// <summary>Dikdörtgen alandaki zemin karolarını değiştirir. Zemini olmayan ya da engelli kareyi atlar.</summary>
        private static void Paint(Tile tile, int x0, int y0, int x1, int y1)
        {
            for (int x = x0; x <= x1; x++)
            {
                for (int y = y0; y <= y1; y++)
                {
                    Vector3Int cell = new Vector3Int(x, y, 0);
                    if (!layers.IsFree(cell) || layers.ground.GetTile(cell) == tile) continue;
                    layers.ground.SetTile(cell, tile);
                    painted++;
                }
            }
        }

        /// <summary>Alandaki belirli bir zemin karosunu başkasıyla değiştirir.</summary>
        private static void Replace(string from, string to, int x0 = -100, int y0 = -100, int x1 = 100, int y1 = 100)
        {
            Tile target = GetTile(to);
            foreach (Vector3Int cell in layers.ground.cellBounds.allPositionsWithin)
            {
                if (cell.x < x0 || cell.x > x1 || cell.y < y0 || cell.y > y1) continue;
                if (GroundName(cell) == from) layers.ground.SetTile(cell, target);
            }
        }

        /// <summary>
        /// Noktaları birleştiren toprak yol çizer (x0, y0, x1, y1, ...). Çizgiye "radius" kareden yakın
        /// kareler toprak olur. Noktalar hafif zikzak seçildi ki yol cetvelle çizilmiş gibi durmasın.
        /// </summary>
        private static void Trail(float radius, params float[] points)
        {
            Tile dirt = GetTile("tile_dirt");
            foreach (Vector3Int cell in layers.ground.cellBounds.allPositionsWithin)
            {
                string ground = GroundName(cell);
                if (ground == "tile_floor" || IsDirt(ground) || !layers.IsFree(cell)) continue;
                for (int i = 0; i + 3 < points.Length; i += 2)
                {
                    Vector2 a = new Vector2(points[i], points[i + 1]), b = new Vector2(points[i + 2], points[i + 3]);
                    if (DistanceToSegment(new Vector2(cell.x, cell.y), a, b) > radius) continue;
                    layers.ground.SetTile(cell, dirt);
                    break;
                }
            }
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>
        /// Her toprak kareye, 8 komşusundan hangileri toprak ise ona uygun kenarlı karoyu koyar ("autotile").
        /// Komşular bir sayıya çevrilir: K=1, D=2, G=4, B=8, KD=16, GD=32, GB=64, KB=128; toplam, karonun adıdır.
        /// surface: "g" = çim zemin, "f" = orman zemini.
        /// </summary>
        private static void BlendDirt(string surface) => Blend(IsDirt, "tile_path_" + surface + "_");

        /// <summary>Ormandaki köşeli çimen öbeklerinin kenarlarını aynı yöntemle orman zeminine karıştırır.</summary>
        private static void BlendGrass() => Blend(IsGrass, "tile_grass_f_");

        private static void Blend(System.Predicate<string> isSame, string tilePrefix)
        {
            // Önce liste çıkar: döngü sırasında karolar değişeceği için.
            List<Vector3Int> cells = new List<Vector3Int>();
            foreach (Vector3Int cell in layers.ground.cellBounds.allPositionsWithin)
            {
                if (isSame(GroundName(cell))) cells.Add(cell);
            }
            foreach (Vector3Int cell in cells)
            {
                // Yol, bina döşemesine (kapı eşiğine) kesilmeden bağlansın.
                bool Connects(int dx, int dy)
                {
                    string ground = GroundName(cell + new Vector3Int(dx, dy, 0));
                    return ground == "tile_floor" || isSame(ground);
                }

                bool n = Connects(0, 1), e = Connects(1, 0), s = Connects(0, -1), w = Connects(-1, 0);
                int mask = (n ? 1 : 0) + (e ? 2 : 0) + (s ? 4 : 0) + (w ? 8 : 0);
                // Köşe, ancak iki yanındaki komşu da aynıysa önemlidir.
                if (n && e && Connects(1, 1)) mask += 16;
                if (s && e && Connects(1, -1)) mask += 32;
                if (s && w && Connects(-1, -1)) mask += 64;
                if (n && w && Connects(-1, 1)) mask += 128;

                Tile tile = GetTile(tilePrefix + mask, PathFolder);
                if (tile == null) continue;
                layers.ground.SetTile(cell, tile);
                painted++;
            }
        }

        private static bool IsGrass(string tileName) =>
            tileName == "tile_grass" || tileName.StartsWith("tile_grass_f_");

        private static bool IsDirt(string tileName) =>
            tileName == "tile_dirt" || tileName.StartsWith("tile_path_");

        private static string GroundName(Vector3Int cell)
        {
            TileBase tile = layers.ground.GetTile(cell);
            return tile != null ? tile.name : "";
        }

        private static void Lamp(string prefabPath, string objectName, int x, int y, Color color, MapTransition exit = null)
        {
            GameObject go = Place(prefabPath, objectName, x, y, -0.4f);
            if (go == null) return;

            Light2D light = go.GetComponentInChildren<Light2D>(true);
            light.color = color;
            EditorUtility.SetDirty(light);
            if (exit != null) SetReference(go.GetComponent<GuideLight>(), "exit", exit);
            lamps++;
        }

        private static void Item(string objectName, string itemId, int amount, int x, int y)
        {
            ItemData item = UpdatePackBuilder.FindItem(itemId);
            if (item == null)
            {
                Report.Add($"UYARI: '{itemId}' eşyası bulunamadı.");
                return;
            }
            GameObject go = Place(PickupPrefabPath, objectName, x, y, 0f);
            if (go == null) return;

            SerializedObject so = new SerializedObject(go.GetComponent<ItemPickup>());
            so.FindProperty("item").objectReferenceValue = item;
            so.FindProperty("amount").intValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo();
            SpriteRenderer renderer = go.GetComponentInChildren<SpriteRenderer>();
            if (renderer != null && item.Icon != null) SetReference(renderer, "m_Sprite", item.Icon);
            items++;
        }

        /// <summary>Prefab'ı kareye koyar. Aynı adlı nesne varsa ya da kare doluysa null döner.</summary>
        private static GameObject Place(string prefabPath, string objectName, int x, int y, float offsetY)
        {
            if (group.Find(objectName) != null) return null;
            Vector3Int cell = new Vector3Int(x, y, 0);
            if (!layers.IsFree(cell))
            {
                Report.Add($"UYARI: {scene.name} {objectName} konmadı, kare dolu ({x}, {y}).");
                return null;
            }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.name = objectName;
            go.transform.SetParent(group, false);
            go.transform.position = layers.ground.GetCellCenterWorld(cell) + new Vector3(0f, offsetY, 0f);
            return go;
        }

        /// <summary>Eski "GuidePath" nesnesini (lambalar, eşyalar) siler, boş yenisini açar.</summary>
        private static Transform CreateEmptyGroup()
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == GroupName) Object.DestroyImmediate(root);
            }
            GameObject go = new GameObject(GroupName);
            SceneManager.MoveGameObjectToScene(go, scene);
            return go.transform;
        }

        private static MapTransition FindExit(string objectName)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MapTransition exit in root.GetComponentsInChildren<MapTransition>(true))
                {
                    if (exit.name == objectName) return exit;
                }
            }
            Report.Add($"UYARI: {objectName} çıkışı bulunamadı; o yolun lambaları hep yanacak.");
            return null;
        }

        // ---------------- Karo ve prefab oluşturma ----------------

        /// <summary>
        /// 47 kenar karosunu tek resimden (sheet) 32x32 parçalara keser. Parça sırası: geçerli maskeler, küçükten büyüğe.
        /// Parçalar zaten varsa bir şey yapmaz.
        /// </summary>
        private static bool SliceSheet(string prefix)
        {
            if (File.Exists($"{PathFolder}/{prefix}255.png")) return true;
            string sheetPath = $"{PathFolder}/{prefix}sheet.png";
            if (!File.Exists(sheetPath)) return false;

            const int size = 32, columns = 8;
            Texture2D sheet = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            sheet.LoadImage(File.ReadAllBytes(sheetPath));
            int index = 0;
            for (int mask = 0; mask < 256; mask++)
            {
                if (!IsValidMask(mask)) continue;
                int x = index % columns * size;
                int y = sheet.height - (index / columns + 1) * size; // Unity'de resmin altı y = 0'dır.
                Texture2D piece = new Texture2D(size, size, TextureFormat.RGBA32, false);
                piece.SetPixels(sheet.GetPixels(x, y, size, size));
                File.WriteAllBytes($"{PathFolder}/{prefix}{mask}.png", piece.EncodeToPNG());
                Object.DestroyImmediate(piece);
                index++;
            }
            Object.DestroyImmediate(sheet);
            AssetDatabase.Refresh();
            return true;
        }

        /// <summary>Köşe biti ancak iki yanındaki kenar biti de varsa geçerlidir (Blend ile aynı kural).</summary>
        private static bool IsValidMask(int mask)
        {
            bool n = (mask & 1) != 0, e = (mask & 2) != 0, s = (mask & 4) != 0, w = (mask & 8) != 0;
            if ((mask & 16) != 0 && !(n && e)) return false;
            if ((mask & 32) != 0 && !(s && e)) return false;
            if ((mask & 64) != 0 && !(s && w)) return false;
            return (mask & 128) == 0 || (n && w);
        }

        private static Tile GetTile(string tileName, string folder = TileFolder)
        {
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>($"{folder}/{tileName}.asset");
            if (tile != null) return tile;
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{folder}/{tileName}.png");
            if (sprite == null) return null;

            tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.colliderType = Tile.ColliderType.None; // Zemin: üstünde yürünür.
            AssetDatabase.CreateAsset(tile, $"{folder}/{tileName}.asset");
            return tile;
        }

        /// <summary>Lamba prefab'ını kurar; varsa aynı dosyanın üstüne yazar (sahnedeki bağlantı bozulmaz).</summary>
        private static GameObject CreateLampPrefab(string path, string spriteName, float lightHeight, float radius)
        {
            Sprite lit = AssetDatabase.LoadAssetAtPath<Sprite>($"{PropFolder}/{spriteName}_lit.png");
            Sprite unlit = AssetDatabase.LoadAssetAtPath<Sprite>($"{PropFolder}/{spriteName}_unlit.png");
            if (lit == null || unlit == null) return null;

            int obstacle = LayerMask.NameToLayer("Obstacle");
            GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path));
            root.layer = obstacle;
            BoxCollider2D solid = root.AddComponent<BoxCollider2D>(); // Sadece direğin dibi engeldir.
            solid.size = new Vector2(0.3f, 0.25f);
            solid.offset = new Vector2(0f, 0.12f);

            GameObject visual = new GameObject("Visual");
            visual.layer = obstacle;
            visual.transform.SetParent(root.transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = lit;
            renderer.sortingLayerName = "Default";
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;

            GameObject lightObject = new GameObject("LampLight");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, lightHeight, 0f);
            Light2D light = lightObject.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = Warm;
            light.intensity = 0.3f;
            light.pointLightInnerRadius = 0f;
            light.falloffIntensity = 0.7f; // Kenara doğru yumuşak sönme.
            light.shadowsEnabled = false;
            light.pointLightOuterRadius = radius;
            TargetAllSortingLayers(light);

            GuideLight guide = root.AddComponent<GuideLight>();
            SetReference(guide, "lampLight", light);
            SetReference(guide, "lampRenderer", renderer);
            SetReference(guide, "litSprite", lit);
            SetReference(guide, "unlitSprite", unlit);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Işık bütün sıralama katmanlarını aydınlatsın (yoksa zemin ve karakterler ışık almaz).</summary>
        private static void TargetAllSortingLayers(Light2D light)
        {
            SerializedObject so = new SerializedObject(light);
            SerializedProperty targets = so.FindProperty("m_ApplyToSortingLayers");
            if (targets == null) return;
            SortingLayer[] all = SortingLayer.layers;
            targets.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++) targets.GetArrayElementAtIndex(i).intValue = all[i].id;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetReference(Component component, string property, Object value)
        {
            SerializedObject so = new SerializedObject(component);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
