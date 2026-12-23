using System.Collections.Generic;
using System.IO;
using LastHaven.Items;
using LastHaven.ResourceManagement;
using LastHaven.Weapons;
using LastHaven.World;
using UnityEditor;
using UnityEngine;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Phase 4 için hazır eşya dosyalarını (ItemData) ve iki prefab'ı üretir:
    /// - ScriptableObjects/Items: Konserve, Patates, Su, Bandaj, İlaç, Odun, Metal, Tabanca Mermisi, Tabanca.
    /// - Prefabs/Items/ItemPickup: yerdeki eşya.
    /// - Prefabs/Environment/LootCrate: aranabilir sandık.
    /// - Weapon_Pistol'ün "Ammo Item" alanı boşsa Tabanca Mermisi'ni atar.
    /// Var olan dosyalara dokunmaz; tekrar çalıştırmak güvenlidir (eksik olanları tamamlar).
    /// Kullanım: LAST HAVEN > Create Phase 4 Items and Prefabs
    /// </summary>
    public static class Phase4AssetsBuilder
    {
        private const string ItemFolder = "Assets/_Project/ScriptableObjects/Items";
        private const string IconFolder = "Assets/_Project/Sprites/Placeholders/Items";
        private const string PropFolder = "Assets/_Project/Sprites/Placeholders/Props";
        private const string PickupPrefabPath = "Assets/_Project/Prefabs/Items/ItemPickup.prefab";
        private const string CratePrefabPath = "Assets/_Project/Prefabs/Environment/LootCrate.prefab";

        private struct ItemDef
        {
            public string asset, id, name, description, icon;
            public ItemCategory category;
            public int maxStack;
            public float health, hunger, stamina;
            public ResourceType resource;
            public int resourceValue;
            public bool isPistol;
        }

        private static readonly ItemDef[] Items =
        {
            new ItemDef { asset = "Item_CannedFood", id = "canned_food", name = "Konserve", icon = "icon_canned_food",
                description = "Uzun süre bozulmayan konserve yemek. Açlığı iyi doyurur.",
                category = ItemCategory.Food, maxStack = 10, hunger = 35f, resource = ResourceType.Food, resourceValue = 1 },
            new ItemDef { asset = "Item_Potato", id = "potato", name = "Patates", icon = "icon_potato",
                description = "Marketten toplanmış patates. Az doyurur ama kasabanın stoklarında çok işe yarar.",
                category = ItemCategory.Food, maxStack = 20, hunger = 15f, resource = ResourceType.Food, resourceValue = 1 },
            new ItemDef { asset = "Item_Water", id = "water_bottle", name = "Su Şişesi", icon = "icon_water",
                description = "Temiz içme suyu. Staminayı doldurur, açlığı biraz bastırır.",
                category = ItemCategory.Water, maxStack = 10, hunger = 5f, stamina = 50f, resource = ResourceType.Water, resourceValue = 1 },
            new ItemDef { asset = "Item_Bandage", id = "bandage", name = "Bandaj", icon = "icon_bandage",
                description = "Kanamayı durdurur ve biraz can verir.",
                category = ItemCategory.Medical, maxStack = 10, health = 20f, resource = ResourceType.Medicine, resourceValue = 1 },
            new ItemDef { asset = "Item_Medicine", id = "medicine", name = "İlaç", icon = "icon_medicine",
                description = "İlk yardım ilacı. Çok can verir. Doktor kasabadaki yaralılar için de bunu ister.",
                category = ItemCategory.Medical, maxStack = 5, health = 50f, resource = ResourceType.Medicine, resourceValue = 2 },
            new ItemDef { asset = "Item_Wood", id = "wood", name = "Odun", icon = "icon_wood",
                description = "Duvar ve yapı inşası için temel malzeme.",
                category = ItemCategory.Material, maxStack = 50, resource = ResourceType.Wood, resourceValue = 1 },
            new ItemDef { asset = "Item_Metal", id = "metal", name = "Metal Hurda", icon = "icon_metal",
                description = "Savunma ve onarım için metal parçaları.",
                category = ItemCategory.Material, maxStack = 50, resource = ResourceType.Metal, resourceValue = 1 },
            new ItemDef { asset = "Item_PistolAmmo", id = "pistol_ammo", name = "Tabanca Mermisi", icon = "icon_pistol_ammo",
                description = "9 mm mermi. Tabanca şarjör değiştirirken (R) buradan alır.",
                category = ItemCategory.Ammo, maxStack = 120, resource = ResourceType.Ammunition, resourceValue = 1 },
            new ItemDef { asset = "Item_Pistol", id = "pistol", name = "Tabanca", icon = "icon_pistol",
                description = "Yarı otomatik tabanca. Envanterdeyken Q ile seçilebilir.",
                category = ItemCategory.Weapon, maxStack = 1, resource = ResourceType.None, resourceValue = 0, isPistol = true },
        };

        [MenuItem("LAST HAVEN/Create Phase 4 Items and Prefabs")]
        private static void Build()
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            int obstacleLayer = LayerMask.NameToLayer("Obstacle");
            if (interactableLayer < 0 || obstacleLayer < 0)
            {
                EditorUtility.DisplayDialog("LAST HAVEN",
                    "'Interactable' ve 'Obstacle' katmanları bulunamadı.\nProject Settings > Tags and Layers'da 10 = Interactable, 9 = Obstacle olmalı.",
                    "Tamam");
                return;
            }

            if (LoadIcon("icon_canned_food") == null || AssetDatabase.LoadAssetAtPath<Sprite>(PropFolder + "/prop_crate_closed.png") == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN",
                    "Phase 4 sprite'ları bulunamadı.\nZip'teki Sprites/Placeholders/Items ve Sprites/Placeholders/Props klasörlerini kopyaladığından emin ol.",
                    "Tamam");
                return;
            }

            EnsureFolder(ItemFolder);
            EnsureFolder("Assets/_Project/Prefabs/Items");
            EnsureFolder("Assets/_Project/Prefabs/Environment");

            List<string> created = new List<string>();
            Dictionary<string, ItemData> items = new Dictionary<string, ItemData>();
            WeaponData pistol = FindPistol();

            foreach (ItemDef def in Items)
            {
                string path = $"{ItemFolder}/{def.asset}.asset";
                ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<ItemData>();
                    AssetDatabase.CreateAsset(item, path);
                    FillItem(item, def, def.isPistol ? pistol : null);
                    created.Add(def.asset);
                }
                items[def.asset] = item;
            }

            // Tabancanın mermisi envanterden gelsin.
            if (pistol != null)
            {
                SerializedObject so = new SerializedObject(pistol);
                SerializedProperty ammo = Prop(so, "AmmoItem");
                if (ammo != null && ammo.objectReferenceValue == null)
                {
                    ammo.objectReferenceValue = items["Item_PistolAmmo"];
                    so.ApplyModifiedPropertiesWithoutUndo();
                    created.Add($"{pistol.name} > Ammo Item = Item_PistolAmmo");
                }
            }

            ItemPickup pickupPrefab = AssetDatabase.LoadAssetAtPath<ItemPickup>(PickupPrefabPath);
            if (pickupPrefab == null)
            {
                pickupPrefab = CreatePickupPrefab(items["Item_CannedFood"], interactableLayer);
                created.Add("Prefabs/Items/ItemPickup");
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(CratePrefabPath) == null)
            {
                CreateCratePrefab(items, pickupPrefab, interactableLayer, obstacleLayer);
                created.Add("Prefabs/Environment/LootCrate");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string pistolNote = pistol == null
                ? "\n\nUYARI: Weapon_Pistol bulunamadı. Item_Pistol'ün 'Weapon' alanını ve tabancanın 'Ammo Item' alanını elle doldur."
                : "";
            string message = created.Count > 0
                ? "Oluşturulanlar:\n- " + string.Join("\n- ", created) + pistolNote
                : "Her şey zaten vardı, hiçbir dosya değişmedi." + pistolNote;
            Debug.Log("[Phase4AssetsBuilder] " + message.Replace("\n", " "));
            EditorUtility.DisplayDialog("LAST HAVEN", message, "Tamam");
        }

        // ---------------- Eşyalar ----------------

        private static void FillItem(ItemData item, ItemDef def, WeaponData weapon)
        {
            SerializedObject so = new SerializedObject(item);
            Prop(so, "ItemId").stringValue = def.id;
            Prop(so, "DisplayName").stringValue = def.name;
            Prop(so, "Description").stringValue = def.description;
            Prop(so, "Icon").objectReferenceValue = LoadIcon(def.icon);
            Prop(so, "Category").enumValueIndex = (int)def.category;
            Prop(so, "MaxStack").intValue = def.maxStack;
            Prop(so, "HealthRestore").floatValue = def.health;
            Prop(so, "HungerRestore").floatValue = def.hunger;
            Prop(so, "StaminaRestore").floatValue = def.stamina;
            Prop(so, "Weapon").objectReferenceValue = weapon;
            Prop(so, "ResourceType").enumValueIndex = (int)def.resource;
            Prop(so, "ResourceValue").intValue = def.resourceValue;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
        }

        private static WeaponData FindPistol()
        {
            WeaponData fallback = null;
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponData"))
            {
                WeaponData weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(guid));
                if (weapon == null) continue;
                if (weapon.name == "Weapon_Pistol") return weapon;
                if (fallback == null && weapon.IsRanged) fallback = weapon;
            }
            return fallback;
        }

        // ---------------- Prefab'lar ----------------

        private static ItemPickup CreatePickupPrefab(ItemData defaultItem, int interactableLayer)
        {
            GameObject root = new GameObject("ItemPickup");
            root.layer = interactableLayer;
            CircleCollider2D trigger = root.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 0.35f;
            trigger.offset = new Vector2(0f, 0.25f);

            GameObject visual = new GameObject("Visual");
            visual.layer = interactableLayer;
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            visual.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = defaultItem != null ? defaultItem.Icon : null;
            renderer.sortingLayerName = "Default";
            renderer.sortingOrder = 0;
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;

            ItemPickup pickup = root.AddComponent<ItemPickup>();
            SerializedObject so = new SerializedObject(pickup);
            so.FindProperty("item").objectReferenceValue = defaultItem;
            so.FindProperty("amount").intValue = 1;
            so.FindProperty("iconRenderer").objectReferenceValue = renderer;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PickupPrefabPath);
            Object.DestroyImmediate(root);
            return saved != null ? saved.GetComponent<ItemPickup>() : null;
        }

        private static void CreateCratePrefab(Dictionary<string, ItemData> items, ItemPickup pickupPrefab, int interactableLayer, int obstacleLayer)
        {
            Sprite closed = AssetDatabase.LoadAssetAtPath<Sprite>(PropFolder + "/prop_crate_closed.png");
            Sprite opened = AssetDatabase.LoadAssetAtPath<Sprite>(PropFolder + "/prop_crate_open.png");

            GameObject root = new GameObject("LootCrate");
            root.layer = obstacleLayer;
            BoxCollider2D solid = root.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(0.9f, 0.45f);
            solid.offset = new Vector2(0f, 0.22f);

            GameObject visual = new GameObject("Visual");
            visual.layer = obstacleLayer;
            visual.transform.SetParent(root.transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = closed;
            renderer.sortingLayerName = "Default";
            renderer.sortingOrder = 0;
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;

            GameObject area = new GameObject("InteractArea");
            area.layer = interactableLayer;
            area.transform.SetParent(root.transform, false);
            BoxCollider2D trigger = area.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1.1f, 1f);
            trigger.offset = new Vector2(0f, 0.4f);

            LootContainer container = root.AddComponent<LootContainer>();
            SerializedObject so = new SerializedObject(container);
            so.FindProperty("containerName").stringValue = "Sandık";
            so.FindProperty("spriteRenderer").objectReferenceValue = renderer;
            so.FindProperty("closedSprite").objectReferenceValue = closed;
            so.FindProperty("openedSprite").objectReferenceValue = opened;
            so.FindProperty("pickupPrefab").objectReferenceValue = pickupPrefab;

            SerializedProperty loot = so.FindProperty("loot");
            AddLoot(loot, items["Item_CannedFood"], 1, 2, 0.6f);
            AddLoot(loot, items["Item_Water"], 1, 1, 0.5f);
            AddLoot(loot, items["Item_Bandage"], 1, 1, 0.3f);
            AddLoot(loot, items["Item_Wood"], 2, 4, 0.7f);
            AddLoot(loot, items["Item_Metal"], 1, 3, 0.5f);
            AddLoot(loot, items["Item_PistolAmmo"], 6, 12, 0.4f);
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, CratePrefabPath);
            Object.DestroyImmediate(root);
        }

        private static void AddLoot(SerializedProperty list, ItemData item, int min, int max, float chance)
        {
            int index = list.arraySize;
            list.InsertArrayElementAtIndex(index);
            SerializedProperty entry = list.GetArrayElementAtIndex(index);
            entry.FindPropertyRelative("item").objectReferenceValue = item;
            entry.FindPropertyRelative("minAmount").intValue = min;
            entry.FindPropertyRelative("maxAmount").intValue = max;
            entry.FindPropertyRelative("chance").floatValue = chance;
        }

        // ---------------- Yardımcılar ----------------

        /// <summary>[field: SerializeField] özelliklerinin Unity'deki gizli alan adı.</summary>
        private static SerializedProperty Prop(SerializedObject so, string propertyName)
        {
            SerializedProperty property = so.FindProperty($"<{propertyName}>k__BackingField");
            if (property == null) Debug.LogError($"[Phase4AssetsBuilder] Alan bulunamadı: {propertyName}", so.targetObject);
            return property;
        }

        private static Sprite LoadIcon(string iconName)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/{iconName}.png");
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
