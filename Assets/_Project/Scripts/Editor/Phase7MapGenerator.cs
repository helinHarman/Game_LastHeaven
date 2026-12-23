using System.Collections.Generic;
using LastHaven.AI;
using LastHaven.Core;
using LastHaven.Enemies;
using LastHaven.Items;
using LastHaven.Quests;
using LastHaven.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Ölü Şehir (DeadCity) ve Orman (Forest) haritalarını otomatik üretir.
    /// Nasıl: SandBox sahnesini kopyalar (oyuncu, kamera, HUD, _Systems, ışık ve Grid aynen kalır),
    /// sığınağa ait her şeyi siler, zemini/duvarları yeniden boyar, sandık, zombi, görev alanı ve tabela koyar.
    /// UYARI: Hedef sahnenin eski içeriği silinir (şu an boş sahneler). SandBox'a dokunulmaz.
    /// Kullanım: LAST HAVEN > Generate Dead City Scene / Generate Forest Scene
    /// </summary>
    public static class Phase7MapGenerator
    {
        private const string Root = Phase7ContentBuilder.Root;
        private const string LootCratePath = Root + "/Prefabs/Environment/LootCrate.prefab";
        private const string ZombieNormalPath = Root + "/Prefabs/Enemies/Zombie_Normal.prefab";
        private const string ZombieFastPath = Root + "/Prefabs/Enemies/Zombie_Fast.prefab";

        private struct LootDef
        {
            public ItemData item;
            public int min, max;
            public float chance;
        }

        private static LootDef Loot(string itemAsset, int min, int max, float chance) =>
            new LootDef { item = Phase7ContentBuilder.Item(itemAsset), min = min, max = max, chance = chance };

        // Üretim sırasında kullanılan sahne bilgileri.
        private static Scene scene;
        private static MapLayers layers;
        private static readonly Dictionary<string, Transform> groups = new Dictionary<string, Transform>();

        // =====================================================================
        // ÖLÜ ŞEHİR
        // =====================================================================

        [MenuItem("LAST HAVEN/Generate Dead City Scene")]
        private static void GenerateCity()
        {
            if (!Prepare(Phase7ContentBuilder.CityScenePath, "Ölü Şehir (DeadCity)")) return;

            Tile asphalt = T("tile_asphalt"), sidewalk = T("tile_sidewalk"), floor = T("tile_floor");
            Tile wall = T("tile_concrete_wall"), car = T("tile_car"), barrier = T("tile_barrier");
            Tile crate = T("tile_crate");

            // ---- Zemin: kaldırım + iki ana cadde ----
            Fill(layers.ground, sidewalk, -32, -22, 31, 21);
            Fill(layers.ground, asphalt, -3, -22, 2, 21);   // Kuzey-güney caddesi
            Fill(layers.ground, asphalt, -32, -3, 31, 2);   // Doğu-batı caddesi

            // ---- Şehrin dış duvarı ----
            Ring(layers.obstacles, wall, -32, -22, 31, 21);

            // ---- Binalar (dış duvar, döşeme, kapı boşluğu) ----
            Building(wall, floor, -26, 6, -8, 17, -18, true);   // Market (kapı altta)
            Building(wall, floor, 7, 6, 19, 15, 12, true);      // Eczane
            Building(wall, floor, -27, -18, -8, -7, -18, false); // Depo (kapı üstte)
            Building(wall, floor, 7, -18, 24, -7, 14, false);   // Polis merkezi
            Fill(layers.obstacles, wall, 16, -17, 16, -12);     // Polis: nezarethane bölmesi

            // Depo rafları
            Fill(layers.obstacles, crate, -25, -11, -21, -11);
            Fill(layers.obstacles, crate, -14, -11, -10, -11);
            Fill(layers.obstacles, crate, -25, -15, -21, -15);
            Fill(layers.obstacles, crate, -14, -15, -10, -15);

            // Sokak enkazı
            foreach (Vector2Int c in new[] { new Vector2Int(-1, 10), new Vector2Int(1, -13), new Vector2Int(10, 1), new Vector2Int(-20, -2), new Vector2Int(22, -1), new Vector2Int(-2, 17) })
            {
                layers.obstacles.SetTile(new Vector3Int(c.x, c.y, 0), car);
            }
            foreach (Vector2Int c in new[] { new Vector2Int(-6, 2), new Vector2Int(-5, 2), new Vector2Int(5, -3), new Vector2Int(6, -3), new Vector2Int(-29, 0), new Vector2Int(28, 0) })
            {
                layers.obstacles.SetTile(new Vector3Int(c.x, c.y, 0), barrier);
            }

            // ---- Tabelalar ----
            Sign("Sign_Market", "MARKET", -17.5f, 4.8f);
            Sign("Sign_Pharmacy", "ECZANE", 12.5f, 4.8f);
            Sign("Sign_Warehouse", "DEPO", -17.5f, -5.8f);
            Sign("Sign_Police", "POLİS MERKEZİ", 14.5f, -5.8f);

            // ---- Ganimet (3 günde bir yenilenir) ----
            Sprite shelfFull = Phase7ContentBuilder.Prop("prop_shelf_full"), shelfEmpty = Phase7ContentBuilder.Prop("prop_shelf_empty");
            LootDef[] market = { Loot("Item_CannedFood", 1, 3, 1f), Loot("Item_Water", 1, 2, 1f), Loot("Item_Potato", 1, 2, 0.4f) };
            PlaceLoot("Market_Shelf_1", -23, 14, "Market Rafı", 3, shelfFull, shelfEmpty, market);
            PlaceLoot("Market_Shelf_2", -17, 14, "Market Rafı", 3, shelfFull, shelfEmpty, market);
            PlaceLoot("Market_Shelf_3", -11, 14, "Market Rafı", 3, shelfFull, shelfEmpty, market);
            PlaceLoot("Market_Crate", -24, 9, "Market Deposu", 3, null, null, Loot("Item_Water", 2, 3, 1f), Loot("Item_CannedFood", 1, 2, 1f), Loot("Item_Wood", 1, 3, 0.5f));

            LootDef[] pharmacy = { Loot("Item_Bandage", 2, 3, 1f), Loot("Item_Medkit", 1, 1, 0.7f), Loot("Item_Medicine", 1, 1, 0.4f) };
            PlaceLoot("Pharmacy_Shelf_1", 9, 13, "İlaç Rafı", 3, shelfFull, shelfEmpty, pharmacy);
            PlaceLoot("Pharmacy_Shelf_2", 13, 13, "İlaç Rafı", 3, shelfFull, shelfEmpty, pharmacy);
            PlaceLoot("Pharmacy_Shelf_3", 17, 13, "İlaç Rafı", 3, shelfFull, shelfEmpty, Loot("Item_Medkit", 1, 1, 1f), Loot("Item_Bandage", 2, 3, 1f), Loot("Item_Medicine", 1, 1, 0.6f));

            LootDef[] warehouse = { Loot("Item_Wood", 3, 6, 1f), Loot("Item_Metal", 2, 4, 1f), Loot("Item_Water", 1, 1, 0.3f) };
            PlaceLoot("Warehouse_Crate_1", -23, -9, "Depo Sandığı", 3, null, null, warehouse);
            PlaceLoot("Warehouse_Crate_2", -12, -13, "Depo Sandığı", 3, null, null, warehouse);
            PlaceLoot("Warehouse_Crate_3", -19, -17, "Depo Sandığı", 3, null, null, warehouse);

            PlaceLoot("Police_Armory", 20, -15, "Silah Dolabı", 3, null, null, Loot("Item_PistolAmmo", 6, 10, 1f), Loot("Item_Metal", 1, 2, 0.5f));
            PlaceLoot("Police_Evidence", 10, -15, "Kanıt Dolabı", 3, null, null, Loot("Item_PistolAmmo", 2, 4, 0.7f), Loot("Item_Bandage", 1, 1, 0.5f), Loot("Item_Medicine", 1, 1, 0.3f));
            PlaceLoot("Police_Desk", 11, -9, "Masa", 3, null, null, Loot("Item_CannedFood", 1, 1, 0.5f), Loot("Item_Water", 1, 1, 0.5f));

            LootDef[] trash = { Loot("Item_CannedFood", 1, 1, 0.4f), Loot("Item_Wood", 1, 2, 0.5f), Loot("Item_Metal", 1, 2, 0.5f) };
            PlaceLoot("Street_Bin_1", 4, 4, "Çöp Konteyneri", 3, null, null, trash);
            PlaceLoot("Street_Bin_2", -5, -5, "Çöp Konteyneri", 3, null, null, trash);
            PlaceLoot("Street_Bin_3", 20, 4, "Çöp Konteyneri", 3, null, null, trash);

            // Güncelleme paketi: market ve eczanede yerde duran su/konserve/bandaj/sağlık kiti.
            UpdatePackBuilder.PlaceCityPickups(Group("Loot"), (x, y) => W(x, y));

            // ---- Görev alanları (binanın içi) ----
            QuestZone("Zone_Market", "visited_market", -25, 7, -9, 16);
            QuestZone("Zone_Pharmacy", "visited_pharmacy", 8, 7, 18, 14);
            QuestZone("Zone_Warehouse", "visited_warehouse", -26, -17, -9, -8);
            QuestZone("Zone_Police", "visited_police", 8, -17, 23, -8);

            // ---- Zombiler ----
            Spawner("Spawner_Market", -13, 10, 3f, 3, 0);
            Spawner("Spawner_Pharmacy", 15, 9, 2.5f, 1, 1);
            Spawner("Spawner_Warehouse", -17, -13, 3f, 3, 1);
            Spawner("Spawner_Police", 19, -11, 2.5f, 2, 2);
            Spawner("Spawner_Street_West", -14, 0, 3f, 2, 0);
            Spawner("Spawner_Street_East", 16, 0, 3f, 2, 0);
            Spawner("Spawner_Street_North", 0, 12, 3f, 1, 1);

            // ---- Giriş / çıkış ----
            Vector3 spawn = W(0, -19);
            Phase7ContentBuilder.PlaceSpawnPoint(scene, Group("MapExits"), "from_settlement", spawn);
            Phase7ContentBuilder.PlaceTransition(scene, Group("MapExits"), "ToSettlement", W(-2, -20),
                Phase7ContentBuilder.SettlementSceneName, "from_deadcity", "Sığınak", null, QuestState.NotStarted, null);

            Finish(spawn, new Color(0.82f, 0.86f, 1f), "Ölü Şehir");
        }

        // =====================================================================
        // ORMAN
        // =====================================================================

        [MenuItem("LAST HAVEN/Generate Forest Scene")]
        private static void GenerateForest()
        {
            if (!Prepare(Phase7ContentBuilder.ForestScenePath, "Orman (Forest)")) return;

            Tile forest = T("tile_forest_floor"), grass = T("tile_grass"), dirt = T("tile_dirt");
            Tile tree = T("tile_tree"), woodWall = T("tile_wood_wall"), floor = T("tile_floor");

            const int xMin = -30, yMin = -20, xMax = 29, yMax = 19;
            Fill(layers.ground, forest, xMin, yMin, xMax, yMax);

            System.Random rnd = new System.Random(7);
            for (int i = 0; i < 14; i++) // Çimen öbekleri
            {
                int cx = rnd.Next(xMin, xMax), cy = rnd.Next(yMin, yMax), r = rnd.Next(2, 5);
                for (int x = cx - r; x <= cx + r; x++)
                    for (int y = cy - r; y <= cy + r; y++)
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r && x >= xMin && x <= xMax && y >= yMin && y <= yMax)
                            layers.ground.SetTile(new Vector3Int(x, y, 0), grass);
            }

            // Patika: doğudaki girişten kulübeye.
            RectInt[] path = { new RectInt(-5, -1, 33, 3), new RectInt(-6, -1, 3, 8), new RectInt(-19, 4, 16, 3) };
            foreach (RectInt p in path) Fill(layers.ground, dirt, p.xMin, p.yMin, p.xMax - 1, p.yMax - 1);

            // Avcı kulübesi
            Building(woodWall, floor, -22, 7, -13, 13, -18, true);
            Sign("Sign_Cabin", "AVCI KULÜBESİ", -17.5f, 5.8f);

            // Önemli noktalar (ağaç dikilmeyecek yerler)
            Vector2Int[] woodpiles = { new Vector2Int(8, 6), new Vector2Int(14, -8), new Vector2Int(-4, -9), new Vector2Int(20, 9), new Vector2Int(-24, -6), new Vector2Int(2, 12) };
            Vector2Int[] herbs = { new Vector2Int(-10, -14), new Vector2Int(12, 14), new Vector2Int(-26, 14), new Vector2Int(24, -14) };
            Vector2Int[] spawners = { new Vector2Int(6, 4), new Vector2Int(-8, 10), new Vector2Int(10, -12), new Vector2Int(-12, 1) };
            List<Vector2Int> keepClear = new List<Vector2Int>();
            keepClear.AddRange(woodpiles);
            keepClear.AddRange(herbs);
            keepClear.AddRange(spawners);

            // Ağaçlar: kenarda iki sıra + rastgele
            for (int x = xMin; x <= xMax; x++)
            {
                for (int y = yMin; y <= yMax; y++)
                {
                    bool border = x <= xMin + 1 || x >= xMax - 1 || y <= yMin + 1 || y >= yMax - 1;
                    bool scatter = rnd.NextDouble() < 0.09;
                    if (!border && !scatter) continue;
                    if (!border && IsReserved(x, y, path, keepClear)) continue;
                    if (x >= -23 && x <= -12 && y >= 4 && y <= 14) continue; // Kulübe ve önü
                    if (x >= 22 && y >= -3 && y <= 3) continue;               // Giriş açıklığı (kenar ağaçları dahil değil)
                    layers.obstacles.SetTile(new Vector3Int(x, y, 0), tree);
                }
            }
            // Giriş açıklığının arkası yine kapalı kalsın (harita dışına çıkılmasın).
            Fill(layers.obstacles, tree, xMax - 1, -3, xMax, 3);

            // ---- Ganimet ----
            Sprite pile = Phase7ContentBuilder.Prop("prop_woodpile"), pileEmpty = Phase7ContentBuilder.Prop("prop_woodpile_empty");
            Sprite herb = Phase7ContentBuilder.Prop("prop_herb_bush"), herbPicked = Phase7ContentBuilder.Prop("prop_herb_bush_picked");
            for (int i = 0; i < woodpiles.Length; i++)
            {
                PlaceLoot($"WoodPile_{i + 1}", woodpiles[i].x, woodpiles[i].y, "Odun Yığını", 2, pile, pileEmpty, Loot("Item_Wood", 3, 5, 1f));
            }
            for (int i = 0; i < herbs.Length; i++)
            {
                PlaceLoot($"HerbBush_{i + 1}", herbs[i].x, herbs[i].y, "Şifalı Ot", 3, herb, herbPicked, Loot("Item_Medicine", 1, 1, 0.5f), Loot("Item_Bandage", 1, 1, 0.6f));
            }
            PlaceLoot("Cabin_Chest", -20, 11, "Avcı Sandığı", 5, null, null, Loot("Item_CannedFood", 1, 2, 1f), Loot("Item_PistolAmmo", 3, 6, 0.8f), Loot("Item_Bandage", 1, 1, 0.5f));
            PlaceLoot("Cabin_Cupboard", -15, 11, "Dolap", 5, null, null, Loot("Item_Water", 1, 2, 0.8f), Loot("Item_Matches", 1, 1, 0.3f));

            QuestZone("Zone_Cabin", "visited_cabin", -21, 8, -14, 12);

            // ---- Zombiler ----
            Spawner("Spawner_Path", spawners[0].x, spawners[0].y, 3f, 2, 0);
            Spawner("Spawner_North", spawners[1].x, spawners[1].y, 3f, 2, 0);
            Spawner("Spawner_South", spawners[2].x, spawners[2].y, 3f, 1, 1);
            Spawner("Spawner_Cabin", spawners[3].x, spawners[3].y, 3f, 2, 1);

            // ---- Giriş / çıkış ----
            Vector3 spawn = W(25, 0);
            Phase7ContentBuilder.PlaceSpawnPoint(scene, Group("MapExits"), "from_settlement", spawn);
            Phase7ContentBuilder.PlaceTransition(scene, Group("MapExits"), "ToSettlement", W(26, -2),
                Phase7ContentBuilder.SettlementSceneName, "from_forest", "Sığınak", null, QuestState.NotStarted, null);

            Finish(spawn, new Color(0.8f, 0.95f, 0.8f), "Orman");
        }

        private static bool IsReserved(int x, int y, RectInt[] path, List<Vector2Int> points)
        {
            foreach (RectInt p in path)
            {
                if (x >= p.xMin - 1 && x <= p.xMax && y >= p.yMin - 1 && y <= p.yMax) return true;
            }
            foreach (Vector2Int c in points)
            {
                if (Mathf.Abs(c.x - x) <= 2 && Mathf.Abs(c.y - y) <= 2) return true;
            }
            return false;
        }

        // =====================================================================
        // Ortak adımlar
        // =====================================================================

        private static bool Prepare(string targetPath, string label)
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play modundan çık.", "Tamam");
                return false;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Phase7ContentBuilder.TransitionPrefabPath) == null || T("tile_asphalt") == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce 'LAST HAVEN > Create Phase 7 Content' aracını çalıştır.", "Tamam");
                return false;
            }
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Phase7ContentBuilder.SettlementScenePath) == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", $"{Phase7ContentBuilder.SettlementScenePath} bulunamadı.", "Tamam");
                return false;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LootCratePath) == null || AssetDatabase.LoadAssetAtPath<GameObject>(ZombieNormalPath) == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "LootCrate veya Zombie_Normal prefab'ı bulunamadı.", "Tamam");
                return false;
            }
            if (!EditorUtility.DisplayDialog("LAST HAVEN",
                    $"{label} haritası SandBox'ın kopyasından yeniden üretilecek.\n\nBu sahnenin ŞU ANKİ içeriği silinir. SandBox'a dokunulmaz.\n\nDevam edilsin mi?",
                    "Evet, üret", "Vazgeç"))
            {
                return false;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

            bool copied;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(targetPath) != null)
            {
                // Var olan sahnenin içeriğini değiştir; .meta (GUID) aynı kalsın ki Build listesi bozulmasın.
                System.IO.File.Copy(Phase7ContentBuilder.SettlementScenePath, targetPath, true);
                AssetDatabase.ImportAsset(targetPath, ImportAssetOptions.ForceUpdate);
                copied = true;
            }
            else
            {
                copied = AssetDatabase.CopyAsset(Phase7ContentBuilder.SettlementScenePath, targetPath);
            }
            if (!copied)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", $"Sahne kopyalanamadı: {targetPath}", "Tamam");
                return false;
            }

            scene = EditorSceneManager.OpenScene(targetPath, OpenSceneMode.Single);
            groups.Clear();
            StripSettlement();

            layers = MapLayers.Find(scene);
            if (layers.ground == null || layers.obstacles == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Zemin veya engel Tilemap'i bulunamadı (Grid > Ground / Obstacles).", "Tamam");
                return false;
            }
            layers.ground.ClearAllTiles();
            layers.obstacles.ClearAllTiles();
            foreach (Tilemap other in layers.others) other.ClearAllTiles();
            return true;
        }

        /// <summary>Oyuncu, kamera, arayüz, sistemler, ışık ve Grid dışındaki her kök nesneyi siler.</summary>
        private static void StripSettlement()
        {
            List<string> removed = new List<string>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (ShouldKeep(root)) continue;
                removed.Add(root.name);
                Object.DestroyImmediate(root);
            }
            Debug.Log("[Phase7MapGenerator] Sığınağa ait silinen nesneler: " + string.Join(", ", removed));
        }

        private static bool ShouldKeep(GameObject root)
        {
            if (root.CompareTag("Player")) return true;
            if (root.GetComponent<Grid>() != null || root.GetComponent<MapBounds>() != null) return true;
            if (root.GetComponent<PathfindingGrid>() != null || root.GetComponent<PersistentSystems>() != null) return true;
            if (root.GetComponent<Canvas>() != null || root.GetComponent<EventSystem>() != null) return true;
            if (root.GetComponentInChildren<Camera>(true) != null) return true;
            foreach (Component component in root.GetComponents<Component>())
            {
                if (component != null && component.GetType().Name == "Light2D") return true;
            }
            return false;
        }

        private static void Finish(Vector3 spawn, Color lightTint, string label)
        {
            // Oyuncu ve kamera giriş noktasında başlasın.
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.CompareTag("Player"))
                {
                    root.transform.position = spawn;
                }
                else if (root.GetComponentInChildren<Camera>(true) != null)
                {
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.GetComponent<Camera>() == null && t.GetComponent("CinemachineCamera") == null) continue;
                        t.position = new Vector3(spawn.x, spawn.y, t.position.z);
                    }
                }
                foreach (Component component in root.GetComponents<Component>())
                {
                    if (component == null || component.GetType().Name != "Light2D") continue;
                    SerializedObject so = new SerializedObject(component);
                    SerializedProperty color = so.FindProperty("m_Color");
                    if (color != null) color.colorValue = lightTint;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            foreach (MapBounds bounds in Object.FindObjectsByType<MapBounds>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (bounds.gameObject.scene == scene) bounds.FitToTilemap();
            }

            RebuildTilemapColliders(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Phase7MapGenerator] {label} haritası üretildi ve kaydedildi: {scene.path}");
            EditorUtility.DisplayDialog("LAST HAVEN",
                $"{label} haritası hazır ve kaydedildi.\n\nSığınağa dönmek için Project penceresinden Scenes/Dev/SandBox sahnesini aç.", "Tamam");
        }

        /// <summary>
        /// Engel Tilemap'inin çarpışma şeklini yeni boyanan karelere göre yeniden hesaplar.
        /// (Yapılmazsa kopyalanan SandBox'ın eski duvar çizgileri görünmez duvar olarak kalır.)
        /// </summary>
        private static void RebuildTilemapColliders(Scene target)
        {
            foreach (TilemapCollider2D tileCollider in Object.FindObjectsByType<TilemapCollider2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tileCollider.gameObject.scene != target) continue;
                tileCollider.ProcessTilemapChanges();
                EditorUtility.SetDirty(tileCollider);
            }
            foreach (CompositeCollider2D composite in Object.FindObjectsByType<CompositeCollider2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (composite.gameObject.scene != target) continue;
                composite.GenerateGeometry();
                EditorUtility.SetDirty(composite);
            }
        }

        [MenuItem("LAST HAVEN/Dev/Açık Sahnenin Çarpışmalarını Yenile")]
        private static void RebuildOpenSceneColliders()
        {
            Scene open = SceneManager.GetActiveScene();
            RebuildTilemapColliders(open);
            EditorSceneManager.MarkSceneDirty(open);
            EditorSceneManager.SaveScene(open);
            Debug.Log($"[Phase7MapGenerator] {open.name}: Tilemap çarpışmaları yenilendi ve sahne kaydedildi.");
            EditorUtility.DisplayDialog("LAST HAVEN", $"{open.name} sahnesinin duvar çarpışmaları yenilendi ve kaydedildi.", "Tamam");
        }

        // ---------------- Boyama ----------------

        private static Tile T(string tileName) => Phase7ContentBuilder.LoadTile(tileName);

        private static Vector3 W(float x, float y)
        {
            Vector3 origin = layers.ground.GetCellCenterWorld(Vector3Int.zero);
            Vector3 cell = layers.ground.layoutGrid != null ? layers.ground.layoutGrid.cellSize : Vector3.one;
            return new Vector3(origin.x + x * cell.x, origin.y + y * cell.y, 0f);
        }

        private static void Fill(Tilemap map, Tile tile, int x0, int y0, int x1, int y1)
        {
            if (map == null || tile == null) return;
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    map.SetTile(new Vector3Int(x, y, 0), tile);
        }

        private static void Ring(Tilemap map, Tile tile, int x0, int y0, int x1, int y1)
        {
            Fill(map, tile, x0, y0, x1, y0);
            Fill(map, tile, x0, y1, x1, y1);
            Fill(map, tile, x0, y0, x0, y1);
            Fill(map, tile, x1, y0, x1, y1);
        }

        /// <summary>Duvarlı bina: içi döşeme, kapı 2 hücre (doorX ve doorX+1), alt ya da üst duvarda.</summary>
        private static void Building(Tile wall, Tile floor, int x0, int y0, int x1, int y1, int doorX, bool doorAtBottom)
        {
            Fill(layers.ground, floor, x0, y0, x1, y1);
            Ring(layers.obstacles, wall, x0, y0, x1, y1);
            int doorY = doorAtBottom ? y0 : y1;
            layers.obstacles.SetTile(new Vector3Int(doorX, doorY, 0), null);
            layers.obstacles.SetTile(new Vector3Int(doorX + 1, doorY, 0), null);
        }

        // ---------------- Nesneler ----------------

        private static Transform Group(string groupName)
        {
            if (groups.TryGetValue(groupName, out Transform t) && t != null) return t;
            GameObject go = new GameObject(groupName);
            SceneManager.MoveGameObjectToScene(go, scene);
            groups[groupName] = go.transform;
            return go.transform;
        }

        private static void Sign(string objectName, string text, float x, float y)
        {
            GameObject go = new GameObject(objectName);
            go.transform.SetParent(Group("Signs"), false);
            go.transform.position = W(x, y);
            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = 4f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1f, 0.85f, 0.5f);
            tmp.rectTransform.sizeDelta = new Vector2(8f, 1.2f);
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null) renderer.sortingLayerName = "Overhead";
        }

        private static void PlaceLoot(string objectName, int x, int y, string displayName, int refillDays,
                                      Sprite closed, Sprite opened, params LootDef[] loot)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LootCratePath);
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.name = objectName;
            go.transform.SetParent(Group("Loot"), false);
            go.transform.position = W(x, y) + new Vector3(0f, -0.4f, 0f); // Ayak noktası hücrenin altında.

            LootContainer container = go.GetComponent<LootContainer>();
            SerializedObject so = new SerializedObject(container);
            so.FindProperty("containerName").stringValue = displayName;
            so.FindProperty("refillAfterDays").intValue = refillDays;
            if (closed != null) so.FindProperty("closedSprite").objectReferenceValue = closed;
            if (opened != null) so.FindProperty("openedSprite").objectReferenceValue = opened;
            SerializedProperty list = so.FindProperty("loot");
            list.arraySize = 0;
            foreach (LootDef def in loot)
            {
                if (def.item == null) continue;
                list.arraySize++;
                SerializedProperty e = list.GetArrayElementAtIndex(list.arraySize - 1);
                e.FindPropertyRelative("item").objectReferenceValue = def.item;
                e.FindPropertyRelative("minAmount").intValue = def.min;
                e.FindPropertyRelative("maxAmount").intValue = def.max;
                e.FindPropertyRelative("chance").floatValue = def.chance;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            if (closed != null)
            {
                SpriteRenderer renderer = go.GetComponentInChildren<SpriteRenderer>();
                if (renderer != null)
                {
                    renderer.sprite = closed;
                    EditorUtility.SetDirty(renderer);
                }
            }
        }

        private static void QuestZone(string objectName, string signal, int x0, int y0, int x1, int y1)
        {
            GameObject go = new GameObject(objectName);
            go.layer = 2; // Ignore Raycast: kimseyi engellemez, etkileşimde görünmez.
            go.transform.SetParent(Group("QuestZones"), false);
            Vector3 a = W(x0, y0), b = W(x1, y1);
            go.transform.position = (a + b) * 0.5f;
            BoxCollider2D box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(Mathf.Abs(b.x - a.x) + 1f, Mathf.Abs(b.y - a.y) + 1f);
            QuestTriggerZone zone = go.AddComponent<QuestTriggerZone>();
            SerializedObject so = new SerializedObject(zone);
            so.FindProperty("signalId").stringValue = signal;
            so.FindProperty("triggerOnce").boolValue = false; // Görev sonradan başlarsa tekrar girince yine sayılsın.
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Spawner(string objectName, int x, int y, float radius, int normal, int fast)
        {
            ZombieController normalPrefab = AssetDatabase.LoadAssetAtPath<ZombieController>(ZombieNormalPath);
            ZombieController fastPrefab = AssetDatabase.LoadAssetAtPath<ZombieController>(ZombieFastPath);

            GameObject go = new GameObject(objectName);
            go.transform.SetParent(Group("Enemies"), false);
            go.transform.position = W(x, y);
            EnemySpawner spawner = go.AddComponent<EnemySpawner>();
            SerializedObject so = new SerializedObject(spawner);
            SerializedProperty entries = so.FindProperty("entries");
            entries.arraySize = 0;
            if (normal > 0 && normalPrefab != null) AddEntry(entries, normalPrefab, normal);
            if (fast > 0 && fastPrefab != null) AddEntry(entries, fastPrefab, fast);
            so.FindProperty("spawnRadius").floatValue = radius;
            so.FindProperty("spawnOnStart").boolValue = true;
            so.FindProperty("respawnWhenCleared").boolValue = false;
            so.FindProperty("blockingMask").intValue = (1 << LayerMask.NameToLayer("Obstacle")) | (1 << LayerMask.NameToLayer("Building"));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddEntry(SerializedProperty entries, ZombieController prefab, int count)
        {
            entries.arraySize++;
            SerializedProperty e = entries.GetArrayElementAtIndex(entries.arraySize - 1);
            e.FindPropertyRelative("prefab").objectReferenceValue = prefab;
            e.FindPropertyRelative("count").intValue = count;
        }
    }
}
