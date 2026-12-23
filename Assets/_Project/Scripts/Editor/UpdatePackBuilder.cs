using System;
using System.Collections.Generic;
using System.IO;
using LastHaven.Building;
using LastHaven.Dialogue;
using LastHaven.Items;
using LastHaven.NPC;
using LastHaven.Quests;
using LastHaven.Weapons;
using LastHaven.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using Object = UnityEngine.Object;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// Güncelleme paketi (Aralık 2026) için tek tıklık araç:
    /// LAST HAVEN > Güncelleme Paketini Uygula
    ///
    /// - Pixelify Sans yazı tipinden TextMeshPro font dosyaları (Fonts/Resources/LH_Font_Regular, LH_Font_Bold)
    /// - Yeni eşyalar/silahlar: Sağlık Kiti (medkit), Yumruk (fists); Patates Çuvalı -> Kalas
    /// - Silahların açılış seviyeleri (Yumruk 1, Kalas 1, Demir Boru 2, Tabanca 3, Balta 3, Av Tüfeği 4)
    /// - Oyuncu prefab'ı: başlangıç silahları [Yumruk, Demir Boru]
    /// - Atölye'ye Sağlık Kiti ve Su
    /// - Dikey (yan) çit: Building_WoodWall dikey sprite'ları + Prefabs/Buildings/BuildSlot_WallSide
    /// - Ölü Şehir: market rafları su/konserve, eczane rafları bandaj/sağlık kiti + yerde eşyalar
    /// - Hikâye: görev, konuşma ve NPC metinleri yeniden yazıldı (isimli karakterler)
    /// - Kayıt veritabanı yenilenir
    ///
    /// Tekrar çalıştırmak güvenlidir: her şey "varsa güncelle, yoksa oluştur" mantığıyla çalışır.
    /// </summary>
    public static class UpdatePackBuilder
    {
        private const string Root = "Assets/_Project";
        private const string FontFolder = Root + "/Fonts";
        private const string FontResourceFolder = FontFolder + "/Resources";
        private const string ItemFolder = Root + "/ScriptableObjects/Items";
        private const string WeaponFolder = Root + "/ScriptableObjects/Weapons";
        private const string IconFolder = Root + "/Sprites/Placeholders/Items";
        private const string BuildingSpriteFolder = Root + "/Sprites/Placeholders/Buildings";
        private const string WallDataPath = Root + "/ScriptableObjects/Buildings/Building_WoodWall.asset";
        private const string WallSlotPath = Root + "/Prefabs/Buildings/BuildSlot_Wall.prefab";
        private const string WallSideSlotPath = Root + "/Prefabs/Buildings/BuildSlot_WallSide.prefab";
        private const string PlayerPrefabPath = Root + "/Prefabs/Characters/Player.prefab";
        private const string WorkshopPrefabPath = Root + "/Prefabs/Environment/Workshop.prefab";
        private const string PickupPrefabPath = Root + "/Prefabs/Items/ItemPickup.prefab";
        private const string CityScenePath = Root + "/Scenes/DeadCity.unity";

        private static readonly List<string> Report = new List<string>();
        private static readonly List<string> Warnings = new List<string>();

        [MenuItem("LAST HAVEN/Güncelleme Paketini Uygula", false, 200)]
        public static void Apply()
        {
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play modundan çık.", "Tamam");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Report.Clear();
            Warnings.Clear();
            string[] openScenes = RememberOpenScenes();

            try
            {
                AssetDatabase.StartAssetEditing();
                ImportSprites();
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.Refresh();

            Step("Yazı tipleri", CreateFonts);
            Step("Eşyalar ve silahlar", UpdateItemsAndWeapons);
            Step("Oyuncu başlangıç silahları", UpdatePlayerPrefab);
            Step("Atölye", UpdateWorkshop);
            Step("Yan çit", CreateSideWall);
            Step("Hikâye metinleri", StoryTexts.Apply);
            Step("Kayıt veritabanı", () =>
            {
                Phase9ContentBuilder.RefreshDatabase(true);
                Report.Add("GameDatabase yenilendi");
            });
            Step("Ölü Şehir", PatchCityScene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            RestoreOpenScenes(openScenes);

            string message = "Güncelleme paketi uygulandı.\n\n- " + string.Join("\n- ", Report);
            if (Warnings.Count > 0) message += "\n\nUyarılar:\n- " + string.Join("\n- ", Warnings);
            Debug.Log("[UpdatePackBuilder] " + message.Replace("\n", " "));
            EditorUtility.DisplayDialog("LAST HAVEN", message, "Tamam");
        }

        private static void Step(string label, Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Warnings.Add($"{label}: {e.Message}");
                Debug.LogException(e);
            }
        }

        internal static void Done(string text) => Report.Add(text);
        internal static void Warn(string text) => Warnings.Add(text);

        // =====================================================================
        // Sprite'lar
        // =====================================================================

        private static void ImportSprites()
        {
            // PNG'ler zaten klasörde; LastHavenSpriteImporter ayarları (PPU 32, Point, pivot) kendisi yapar.
            foreach (string path in new[]
                     {
                         IconFolder + "/icon_medkit.png", IconFolder + "/icon_plank.png", IconFolder + "/icon_fists.png",
                         BuildingSpriteFolder + "/wall_wood_v_1.png", BuildingSpriteFolder + "/wall_wood_v_2.png",
                         BuildingSpriteFolder + "/wall_wood_v_3.png", BuildingSpriteFolder + "/wall_wood_v_4.png",
                         BuildingSpriteFolder + "/wall_wood_v_5.png"
                     })
            {
                if (File.Exists(path)) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                else Warn($"{path} bulunamadı (dosyalar kopyalandı mı?)");
            }
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) return sprite;
            foreach (Object o in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (o is Sprite s) return s;
            }
            return null;
        }

        // =====================================================================
        // Yazı tipleri
        // =====================================================================

        private const string TurkishAndAscii =
            " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~" +
            "ÇçĞğİıÖöŞşÜüÂâÎîÛû€£°±×÷•…–—‘’“”«»";

        private static void CreateFonts()
        {
            Phase7ContentBuilder.EnsureFolder(FontResourceFolder);
            MakeFont(FontFolder + "/PixelifySans-Regular.ttf", FontResourceFolder + "/LH_Font_Regular.asset");
            MakeFont(FontFolder + "/PixelifySans-Bold.ttf", FontResourceFolder + "/LH_Font_Bold.asset");
        }

        private static void MakeFont(string ttfPath, string assetPath)
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath) != null)
            {
                Done($"{Path.GetFileName(assetPath)} zaten var");
                return;
            }
            Font font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (font == null)
            {
                Warn($"{ttfPath} bulunamadı; oyun varsayılan yazı tipiyle çalışır.");
                return;
            }

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(font, 36, 5, GlyphRenderMode.SDFAA, 1024, 1024,
                AtlasPopulationMode.Dynamic, true);
            if (fontAsset == null)
            {
                Warn($"{ttfPath} için font dosyası oluşturulamadı.");
                return;
            }
            string baseName = Path.GetFileNameWithoutExtension(assetPath);
            fontAsset.name = baseName;
            AssetDatabase.CreateAsset(fontAsset, assetPath);

            if (fontAsset.atlasTextures != null)
            {
                for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
                {
                    Texture2D tex = fontAsset.atlasTextures[i];
                    if (tex == null) continue;
                    tex.name = baseName + " Atlas" + (i > 0 ? " " + i : "");
                    AssetDatabase.AddObjectToAsset(tex, fontAsset);
                }
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = baseName + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            fontAsset.TryAddCharacters(TurkishAndAscii, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log($"[UpdatePackBuilder] {baseName}: yazı tipinde olmayan karakterler: {missing}");

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            Done($"Yazı tipi oluşturuldu: {baseName}");
        }

        // =====================================================================
        // Eşyalar ve silahlar
        // =====================================================================

        internal static SerializedProperty P(SerializedObject so, string name)
        {
            return so.FindProperty(name) ?? so.FindProperty($"<{name}>k__BackingField");
        }

        internal static T FindAsset<T>(Func<T, bool> match) where T : Object
        {
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null && match(asset)) return asset;
            }
            return null;
        }

        internal static ItemData FindItem(string id) => FindAsset<ItemData>(i => i.ItemId == id);
        internal static WeaponData FindWeapon(string id) => FindAsset<WeaponData>(w => w.WeaponId == id);

        private static T GetOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            Phase7ContentBuilder.EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void UpdateItemsAndWeapons()
        {
            WeaponData pipe = FindWeapon("pipe");

            // ---- Yumruk ----
            WeaponData fists = FindWeapon("fists") ?? GetOrCreate<WeaponData>(WeaponFolder + "/Weapon_Fists.asset");
            {
                SerializedObject so = new SerializedObject(fists);
                P(so, "WeaponId").stringValue = "fists";
                P(so, "DisplayName").stringValue = "Yumruk";
                P(so, "Icon").objectReferenceValue = LoadSprite(IconFolder + "/icon_fists.png");
                P(so, "Type").enumValueIndex = (int)WeaponType.Melee;
                P(so, "Damage").floatValue = 10f;
                P(so, "AttackCooldown").floatValue = 0.45f;
                P(so, "KnockbackForce").floatValue = 2f;
                P(so, "MeleeRange").floatValue = 0.9f;
                P(so, "MeleeWindup").floatValue = 0.08f;
                P(so, "Range").floatValue = 0.5f;
                P(so, "MagazineSize").intValue = 1;
                P(so, "SpreadAngle").floatValue = 0f;
                if (pipe != null) P(so, "AttackSound").objectReferenceValue = pipe.AttackSound;
                P(so, "RequiredLevel").intValue = 1;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(fists);
                Done("Silah: Yumruk (seviye 1)");
            }

            // ---- Patates çuvalı -> Kalas ----
            Sprite plankIcon = LoadSprite(IconFolder + "/icon_plank.png");
            WeaponData plank = FindWeapon("potato_sack");
            if (plank != null)
            {
                SerializedObject so = new SerializedObject(plank);
                P(so, "DisplayName").stringValue = "Kalas";
                if (plankIcon != null) P(so, "Icon").objectReferenceValue = plankIcon;
                P(so, "Damage").floatValue = Mathf.Max(P(so, "Damage").floatValue, 18f);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(plank);
            }
            ItemData plankItem = FindItem("potato_sack");
            if (plankItem != null)
            {
                SerializedObject so = new SerializedObject(plankItem);
                P(so, "DisplayName").stringValue = "Kalas";
                P(so, "Description").stringValue = "Çivili, ağır bir tahta kalas. Gerçek bir silah değil ama bir enfekteyi yere sermeye yeter.";
                if (plankIcon != null) P(so, "Icon").objectReferenceValue = plankIcon;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(plankItem);
                Done("Patates Çuvalı artık Kalas");
            }

            // ---- Açılış seviyeleri ----
            SetRequiredLevel("potato_sack", 1);
            SetRequiredLevel("pipe", 2);
            SetRequiredLevel("pistol", 3);
            SetRequiredLevel("axe", 3);
            SetRequiredLevel("hunting_rifle", 4);
            Done("Silah seviyeleri: Yumruk/Kalas 1, Demir Boru 2, Tabanca ve Balta 3, Av Tüfeği 4");

            // ---- Sağlık Kiti ----
            ItemData medicine = FindItem("medicine");
            ItemData medkit = FindItem("medkit") ?? GetOrCreate<ItemData>(ItemFolder + "/Item_Medkit.asset");
            {
                SerializedObject so = new SerializedObject(medkit);
                P(so, "ItemId").stringValue = "medkit";
                P(so, "DisplayName").stringValue = "Sağlık Kiti";
                P(so, "Description").stringValue = "Eczaneden kalma ilk yardım çantası: sargı, antiseptik, ağrı kesici. Canının büyük kısmını geri getirir.";
                P(so, "Icon").objectReferenceValue = LoadSprite(IconFolder + "/icon_medkit.png");
                P(so, "Category").enumValueIndex = (int)ItemCategory.Medical;
                P(so, "MaxStack").intValue = 3;
                P(so, "HealthRestore").floatValue = 75f;
                P(so, "HungerRestore").floatValue = 0f;
                P(so, "StaminaRestore").floatValue = 0f;
                P(so, "Weapon").objectReferenceValue = null;
                if (medicine != null) P(so, "ResourceType").intValue = P(new SerializedObject(medicine), "ResourceType").intValue;
                P(so, "ResourceValue").intValue = 3;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(medkit);
                Done("Eşya: Sağlık Kiti (75 can)");
            }

            // ---- Su ve konserve açıklamaları ----
            SetDescription("water_bottle", "Temiz içme suyu. Dayanıklılığını doldurur, açlığı da biraz bastırır.");
            SetDescription("canned_food", "Salgından önce raflara dizilmiş konserve. Tarihi geçmiş ama karın doyurur.");
            SetDescription("bandage", "Temiz bir sargı bezi. Küçük yaraları kapatır, kanamayı durdurur.");
        }

        private static void SetRequiredLevel(string weaponId, int level)
        {
            WeaponData weapon = FindWeapon(weaponId);
            if (weapon == null) return;
            SerializedObject so = new SerializedObject(weapon);
            P(so, "RequiredLevel").intValue = level;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(weapon);
        }

        private static void SetDescription(string itemId, string text)
        {
            ItemData item = FindItem(itemId);
            if (item == null) return;
            SerializedObject so = new SerializedObject(item);
            P(so, "Description").stringValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
        }

        // =====================================================================
        // Oyuncu ve Atölye
        // =====================================================================

        private static void UpdatePlayerPrefab()
        {
            WeaponData fists = FindWeapon("fists");
            WeaponData pipe = FindWeapon("pipe");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                Warn("Player prefab'ı bulunamadı.");
                return;
            }
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                WeaponController controller = root.GetComponentInChildren<WeaponController>(true);
                if (controller == null)
                {
                    Warn("Player prefab'ında WeaponController yok.");
                    return;
                }
                SerializedObject so = new SerializedObject(controller);
                SerializedProperty list = so.FindProperty("startingWeapons");
                List<WeaponData> weapons = new List<WeaponData>();
                if (fists != null) weapons.Add(fists);
                if (pipe != null) weapons.Add(pipe);
                for (int i = 0; i < list.arraySize; i++)
                {
                    WeaponData w = list.GetArrayElementAtIndex(i).objectReferenceValue as WeaponData;
                    if (w != null && !weapons.Contains(w)) weapons.Add(w);
                }
                list.arraySize = weapons.Count;
                for (int i = 0; i < weapons.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = weapons[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                Done("Oyuncu: Yumruk + Demir Boru (boru 2. seviyede açılır)");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void UpdateWorkshop()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(WorkshopPrefabPath) == null)
            {
                Warn("Workshop prefab'ı yok (Phase 8 içeriği oluşturulmamış).");
                return;
            }
            ItemData medkit = FindItem("medkit");
            ItemData water = FindItem("water_bottle");
            GameObject root = PrefabUtility.LoadPrefabContents(WorkshopPrefabPath);
            try
            {
                UpgradeStation station = root.GetComponentInChildren<UpgradeStation>(true);
                if (station == null) return;
                SerializedObject so = new SerializedObject(station);
                SerializedProperty offers = so.FindProperty("offers");
                AddOffer(offers, water, 2, 15, 1);
                AddOffer(offers, medkit, 1, 60, 2);
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, WorkshopPrefabPath);
                Done("Atölye: Su (2 adet, 15 altın) ve Sağlık Kiti (60 altın, seviye 2)");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void AddOffer(SerializedProperty offers, ItemData item, int amount, int price, int level)
        {
            if (item == null) return;
            for (int i = 0; i < offers.arraySize; i++)
            {
                if (offers.GetArrayElementAtIndex(i).FindPropertyRelative("item").objectReferenceValue == item) return;
            }
            offers.arraySize++;
            SerializedProperty e = offers.GetArrayElementAtIndex(offers.arraySize - 1);
            e.FindPropertyRelative("item").objectReferenceValue = item;
            e.FindPropertyRelative("amount").intValue = amount;
            e.FindPropertyRelative("price").intValue = price;
            e.FindPropertyRelative("requiredPlayerLevel").intValue = level;
        }

        // =====================================================================
        // Yan çit
        // =====================================================================

        private static void CreateSideWall()
        {
            BuildingData wall = AssetDatabase.LoadAssetAtPath<BuildingData>(WallDataPath);
            if (wall == null)
            {
                Warn("Building_WoodWall bulunamadı.");
                return;
            }
            SerializedObject so = new SerializedObject(wall);
            SerializedProperty levels = P(so, "Levels");
            Sprite first = null;
            for (int i = 0; i < levels.arraySize; i++)
            {
                Sprite s = LoadSprite($"{BuildingSpriteFolder}/wall_wood_v_{Mathf.Min(i + 1, 5)}.png");
                if (i == 0) first = s;
                levels.GetArrayElementAtIndex(i).FindPropertyRelative("spriteVertical").objectReferenceValue = s;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(wall);

            if (AssetDatabase.LoadAssetAtPath<GameObject>(WallSlotPath) == null)
            {
                Warn("BuildSlot_Wall prefab'ı bulunamadı.");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(WallSideSlotPath) == null)
            {
                AssetDatabase.CopyAsset(WallSlotPath, WallSideSlotPath);
                AssetDatabase.ImportAsset(WallSideSlotPath);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(WallSideSlotPath);
            try
            {
                root.name = "BuildSlot_WallSide";
                BuildSlot slot = root.GetComponent<BuildSlot>();
                if (slot == null) return;
                SerializedObject sso = new SerializedObject(slot);
                sso.FindProperty("vertical").boolValue = true;
                Vector2 size = sso.FindProperty("verticalColliderSize").vector2Value;
                SerializedProperty solids = sso.FindProperty("solidColliders");
                for (int i = 0; i < solids.arraySize; i++)
                {
                    if (solids.GetArrayElementAtIndex(i).objectReferenceValue is BoxCollider2D box)
                    {
                        box.size = size;
                        box.offset = Vector2.zero;
                    }
                }
                foreach (BoxCollider2D box in root.GetComponentsInChildren<BoxCollider2D>(true))
                {
                    if (!box.isTrigger) continue;
                    box.size = new Vector2(1f, 1.5f);
                    box.offset = new Vector2(0f, 0.1f);
                }
                SpriteRenderer renderer = sso.FindProperty("spriteRenderer").objectReferenceValue as SpriteRenderer;
                if (renderer != null)
                {
                    if (first != null) renderer.sprite = first;
                    if (renderer.transform != root.transform) renderer.transform.localPosition = new Vector3(0f, -size.y * 0.5f, 0f);
                }
                sso.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, WallSideSlotPath);
                Done("Yan çit: Prefabs/Buildings/BuildSlot_WallSide (dikey duvar)");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // =====================================================================
        // Ölü Şehir: market ve eczane
        // =====================================================================

        private struct LootRow
        {
            public string item;
            public int min, max;
            public float chance;
            public LootRow(string item, int min, int max, float chance) { this.item = item; this.min = min; this.max = max; this.chance = chance; }
        }

        private static readonly LootRow[] MarketShelf =
        {
            new LootRow("canned_food", 1, 3, 1f), new LootRow("water_bottle", 1, 2, 1f), new LootRow("potato", 1, 2, 0.4f)
        };
        private static readonly LootRow[] MarketCrate =
        {
            new LootRow("water_bottle", 2, 3, 1f), new LootRow("canned_food", 1, 2, 1f), new LootRow("wood", 1, 3, 0.5f)
        };
        private static readonly LootRow[] PharmacyShelf =
        {
            new LootRow("bandage", 2, 3, 1f), new LootRow("medkit", 1, 1, 0.7f), new LootRow("medicine", 1, 1, 0.4f)
        };
        private static readonly LootRow[] PharmacyShelfBack =
        {
            new LootRow("medkit", 1, 1, 1f), new LootRow("bandage", 2, 3, 1f), new LootRow("medicine", 1, 1, 0.6f)
        };

        private static void PatchCityScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(CityScenePath) == null)
            {
                Warn("DeadCity sahnesi yok; market/eczane güncellenmedi.");
                return;
            }
            Scene scene = EditorSceneManager.OpenScene(CityScenePath, OpenSceneMode.Single);

            int patched = 0;
            foreach (LootContainer container in Object.FindObjectsByType<LootContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (container.gameObject.scene != scene) continue;
                string n = container.gameObject.name;
                LootRow[] rows = null;
                if (n.StartsWith("Market_Shelf")) rows = MarketShelf;
                else if (n == "Market_Crate") rows = MarketCrate;
                else if (n == "Pharmacy_Shelf_3") rows = PharmacyShelfBack;
                else if (n.StartsWith("Pharmacy_Shelf")) rows = PharmacyShelf;
                if (rows == null) continue;
                SetLoot(container, rows);
                patched++;
            }

            Transform lootGroup = null;
            GameObject group = GameObject.Find("Loot");
            if (group != null && group.scene == scene) lootGroup = group.transform;
            if (lootGroup == null)
            {
                group = new GameObject("Loot");
                SceneManager.MoveGameObjectToScene(group, scene);
                lootGroup = group.transform;
            }

            MapLayers layers = MapLayers.Find(scene);
            Func<float, float, Vector3> cell = (x, y) =>
            {
                if (layers.ground == null) return new Vector3(x + 0.5f, y + 0.5f, 0f);
                Vector3 origin = layers.ground.GetCellCenterWorld(Vector3Int.zero);
                Vector3 size = layers.ground.layoutGrid != null ? layers.ground.layoutGrid.cellSize : Vector3.one;
                return new Vector3(origin.x + x * size.x, origin.y + y * size.y, 0f);
            };
            int pickups = PlaceCityPickups(lootGroup, cell);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Done($"Ölü Şehir: {patched} raf güncellendi (market: su + konserve, eczane: bandaj + sağlık kiti), yere {pickups} eşya kondu");
        }

        private static void SetLoot(LootContainer container, LootRow[] rows)
        {
            SerializedObject so = new SerializedObject(container);
            SerializedProperty list = so.FindProperty("loot");
            list.arraySize = 0;
            foreach (LootRow row in rows)
            {
                ItemData item = FindItem(row.item);
                if (item == null) continue;
                list.arraySize++;
                SerializedProperty e = list.GetArrayElementAtIndex(list.arraySize - 1);
                e.FindPropertyRelative("item").objectReferenceValue = item;
                e.FindPropertyRelative("minAmount").intValue = row.min;
                e.FindPropertyRelative("maxAmount").intValue = row.max;
                e.FindPropertyRelative("chance").floatValue = row.chance;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(container);
        }

        /// <summary>
        /// Market ve eczanenin içine yerde duran eşyalar koyar (bir kez alınır, kayıtta hatırlanır).
        /// Phase7MapGenerator de şehri yeniden üretirken bunu çağırır. Aynı isimde nesne varsa tekrar koymaz.
        /// </summary>
        public static int PlaceCityPickups(Transform parent, Func<float, float, Vector3> cell)
        {
            ItemPickup prefab = AssetDatabase.LoadAssetAtPath<ItemPickup>(PickupPrefabPath);
            if (prefab == null || parent == null) return 0;

            int placed = 0;
            placed += Pickup(prefab, parent, "Market_Floor_Water_1", "water_bottle", 1, cell(-21, 11));
            placed += Pickup(prefab, parent, "Market_Floor_Water_2", "water_bottle", 2, cell(-13, 12));
            placed += Pickup(prefab, parent, "Market_Floor_Canned_1", "canned_food", 1, cell(-19, 12));
            placed += Pickup(prefab, parent, "Market_Floor_Canned_2", "canned_food", 2, cell(-15, 10));
            placed += Pickup(prefab, parent, "Pharmacy_Floor_Bandage_1", "bandage", 2, cell(11, 11));
            placed += Pickup(prefab, parent, "Pharmacy_Floor_Bandage_2", "bandage", 1, cell(16, 10));
            placed += Pickup(prefab, parent, "Pharmacy_Floor_Medkit", "medkit", 1, cell(14, 11));
            return placed;
        }

        private static int Pickup(ItemPickup prefab, Transform parent, string objectName, string itemId, int amount, Vector3 position)
        {
            ItemData item = FindItem(itemId);
            if (item == null) return 0;
            foreach (Transform child in parent)
            {
                if (child.name == objectName) return 0;
            }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, parent.gameObject.scene);
            go.name = objectName;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            ItemPickup pickup = go.GetComponent<ItemPickup>();
            SerializedObject so = new SerializedObject(pickup);
            so.FindProperty("item").objectReferenceValue = item;
            so.FindProperty("amount").intValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo();
            SpriteRenderer renderer = go.GetComponentInChildren<SpriteRenderer>();
            if (renderer != null && item.Icon != null)
            {
                renderer.sprite = item.Icon;
                EditorUtility.SetDirty(renderer);
            }
            return 1;
        }

        // =====================================================================
        // Sahneleri geri aç
        // =====================================================================

        private static string[] RememberOpenScenes()
        {
            List<string> paths = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!string.IsNullOrEmpty(s.path)) paths.Add(s.path);
            }
            return paths.ToArray();
        }

        private static void RestoreOpenScenes(string[] paths)
        {
            if (paths.Length == 0) return;
            if (SceneManager.GetActiveScene().path == paths[0] && SceneManager.sceneCount == paths.Length) return;
            EditorSceneManager.OpenScene(paths[0], OpenSceneMode.Single);
            for (int i = 1; i < paths.Length; i++) EditorSceneManager.OpenScene(paths[i], OpenSceneMode.Additive);
        }
    }
}
