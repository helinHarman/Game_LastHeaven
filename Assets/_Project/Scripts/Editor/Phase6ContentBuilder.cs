using System.Collections.Generic;
using System.IO;
using LastHaven.AI;
using LastHaven.Building;
using LastHaven.Combat;
using LastHaven.Dialogue;
using LastHaven.Enemies;
using LastHaven.Items;
using LastHaven.NPC;
using LastHaven.Quests;
using LastHaven.ResourceManagement;
using LastHaven.Settlement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Phase 6 içeriğini üretir:
    /// - Yapı verileri (ScriptableObjects/Buildings): Ahşap Duvar (5 seviye), Depo, Revir, Cephanelik, Bostan.
    /// - İnşa noktası prefab'ları (Prefabs/Buildings/BuildSlot_*), Malzeme Sandığı ve Erzak Sandığı (Prefabs/Environment).
    /// - Görev 5 "İlk Savunma Hattı" + Tamirci'nin yeni konuşması; Görev 4 bitince Görev 5 başlar.
    /// - _Systems prefab'ına SettlementStorage (kasaba stokları) ve SettlementManager (gün/moral) ekler.
    /// - Açık sahnedeki PathfindingGrid ve EnemySpawner'ların engel katmanına "Building"i ekler.
    /// Var olan dosyalara dokunmaz; tekrar çalıştırmak güvenlidir.
    /// Kullanım: LAST HAVEN > Create Phase 6 Buildings
    /// </summary>
    public static class Phase6ContentBuilder
    {
        private const string Root = "Assets/_Project";
        private const string BuildingFolder = Root + "/ScriptableObjects/Buildings";
        private const string ItemFolder = Root + "/ScriptableObjects/Items";
        private const string QuestFolder = Root + "/ScriptableObjects/Quests";
        private const string DialogueFolder = Root + "/ScriptableObjects/Dialogues";
        private const string BuildingSprites = Root + "/Sprites/Placeholders/Buildings";
        private const string PropFolder = Root + "/Sprites/Placeholders/Props";
        private const string BuildingPrefabFolder = Root + "/Prefabs/Buildings";
        private const string EnvironmentPrefabFolder = Root + "/Prefabs/Environment";
        private const string SystemsPrefabPath = Root + "/Prefabs/Systems/_Systems.prefab";
        private const string MechanicPrefabPath = Root + "/Prefabs/NPC/NPC_Mechanic.prefab";

        private static readonly List<string> Created = new List<string>();

        [MenuItem("LAST HAVEN/Create Phase 6 Buildings")]
        private static void Build()
        {
            if (LayerMask.NameToLayer("Building") < 0 || LayerMask.NameToLayer("Interactable") < 0 || LayerMask.NameToLayer("Obstacle") < 0)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Building, Interactable ve Obstacle katmanları bulunamadı (Tags and Layers).", "Tamam");
                return;
            }
            QuestData q4 = AssetDatabase.LoadAssetAtPath<QuestData>(QuestFolder + "/Quest_04_StrengthenShelter.asset");
            ItemData ammo = AssetDatabase.LoadAssetAtPath<ItemData>(ItemFolder + "/Item_PistolAmmo.asset");
            if (q4 == null || ammo == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Phase 4/5 dosyaları bulunamadı. Önce 'Create Phase 4 Items and Prefabs' ve 'Create Phase 5 Quest Content' çalıştır.", "Tamam");
                return;
            }
            if (Sprite("wall_wood_1", BuildingSprites) == null || Sprite("prop_supply_crate", PropFolder) == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Phase 6 sprite'ları bulunamadı. Sprites/Placeholders/Buildings klasörünü kontrol et.", "Tamam");
                return;
            }

            Created.Clear();
            foreach (string folder in new[] { BuildingFolder, QuestFolder, DialogueFolder, BuildingPrefabFolder, EnvironmentPrefabFolder })
            {
                EnsureFolder(folder);
            }

            // ---- Yapı verileri ----
            BuildingData wall = GetOrCreateBuilding("Building_WoodWall", "wood_wall", "Savunma Duvarı", BuildingCategory.Wall,
                "Sığınağı zombilere karşı koruyan duvar. Seviye arttıkça dayanıklılığı yükselir. Hasar görürse onarılabilir.",
                Lvl("Basit ahşap duvar", "wall_wood_1", 1, 100, 0, Cost(ResourceType.Wood, 4)),
                Lvl("Güçlendirilmiş ahşap duvar", "wall_wood_2", 2, 180, 0, Cost(ResourceType.Wood, 6), Cost(ResourceType.Metal, 1)),
                Lvl("Metal destekli duvar", "wall_wood_3", 3, 280, 0, Cost(ResourceType.Wood, 4), Cost(ResourceType.Metal, 4)),
                Lvl("Güçlendirilmiş metal savunma", "wall_wood_4", 4, 400, 0, Cost(ResourceType.Wood, 2), Cost(ResourceType.Metal, 8)),
                Lvl("Gelişmiş kasaba savunması", "wall_wood_5", 5, 550, 0, Cost(ResourceType.Wood, 4), Cost(ResourceType.Metal, 12)));

            BuildingData storage = GetOrCreateBuilding("Building_Storage", "storage", "Depo", BuildingCategory.Storage,
                "Kasaba stoklarının kapasitesini artırır. İçine çantandaki odun, metal, yiyecek, su ve ilacı bırakabilirsin.",
                Lvl("Küçük depo (+50 kapasite)", "bld_storage", 1, 100, 50, Cost(ResourceType.Wood, 10)),
                Lvl("Büyük depo (+100 kapasite)", "bld_storage", 2, 100, 100, Cost(ResourceType.Wood, 15), Cost(ResourceType.Metal, 5)),
                Lvl("Ambar (+200 kapasite)", "bld_storage", 4, 100, 200, Cost(ResourceType.Wood, 10), Cost(ResourceType.Metal, 15)));

            BuildingData medical = GetOrCreateBuilding("Building_MedicalTent", "medical_tent", "Revir", BuildingCategory.Medical,
                "Doktorun çalıştığı sağlık çadırı. 1 ilaç karşılığında yaralarını sarar.",
                Lvl("Sağlık çadırı (+40 can)", "bld_medical_tent", 2, 100, 40, Cost(ResourceType.Wood, 8), Cost(ResourceType.Metal, 2)),
                Lvl("Sağlık merkezi (+100 can)", "bld_medical_tent", 4, 100, 100, Cost(ResourceType.Wood, 10), Cost(ResourceType.Metal, 8)));

            BuildingData armory = GetOrCreateBuilding("Building_Armory", "armory", "Cephanelik", BuildingCategory.Armory,
                "Silah ve mühimmat deposu. Tamirci hurda metalden tabanca mermisi döker.",
                Lvl("Cephanelik (2 Metal = 6 mermi)", "bld_armory", 3, 100, 6, Cost(ResourceType.Wood, 6), Cost(ResourceType.Metal, 8)),
                Lvl("Gelişmiş cephanelik (2 Metal = 12 mermi)", "bld_armory", 5, 100, 12, Cost(ResourceType.Wood, 8), Cost(ResourceType.Metal, 15)));

            BuildingData garden = GetOrCreateBuilding("Building_Garden", "garden", "Bostan", BuildingCategory.Production,
                "Kaynak üretim alanı. Her gün kasaba stoklarına yiyecek ekler. İçinden geçilebilir.",
                Lvl("Küçük bostan (günde +2 yiyecek)", "bld_garden_1", 1, 100, 2, Cost(ResourceType.Wood, 6)),
                Lvl("Bostan (günde +4 yiyecek)", "bld_garden_2", 2, 100, 4, Cost(ResourceType.Wood, 8), Cost(ResourceType.Metal, 2)),
                Lvl("Büyük bostan (günde +6 yiyecek)", "bld_garden_3", 3, 100, 6, Cost(ResourceType.Wood, 10), Cost(ResourceType.Metal, 5)));

            // ---- Prefab'lar ----
            CreateSlotPrefab("BuildSlot_Wall", wall, new Vector2(1f, 0.5f), new Vector2(1.1f, 1.3f), true, slot =>
            {
                Health health = slot.AddComponent<Health>();
                SerializedObject hso = new SerializedObject(health);
                hso.FindProperty("team").enumValueIndex = (int)Team.Player;
                hso.FindProperty("maxHealth").floatValue = 100f;
                hso.ApplyModifiedPropertiesWithoutUndo();
                slot.AddComponent<Wall>();
            });
            CreateSlotPrefab("BuildSlot_Storage", storage, new Vector2(1.8f, 0.7f), new Vector2(2.2f, 1.8f), true, slot => slot.AddComponent<StorageBuilding>());
            CreateSlotPrefab("BuildSlot_MedicalTent", medical, new Vector2(1.8f, 0.7f), new Vector2(2.2f, 1.8f), true, slot => slot.AddComponent<MedicalStation>());
            CreateSlotPrefab("BuildSlot_Armory", armory, new Vector2(1.8f, 0.7f), new Vector2(2.2f, 1.8f), true, slot =>
            {
                ArmoryWorkbench bench = slot.AddComponent<ArmoryWorkbench>();
                SerializedObject bso = new SerializedObject(bench);
                bso.FindProperty("ammoItem").objectReferenceValue = ammo;
                bso.ApplyModifiedPropertiesWithoutUndo();
            });
            CreateSlotPrefab("BuildSlot_Garden", garden, Vector2.zero, new Vector2(2.2f, 1.6f), false, slot => slot.AddComponent<ProductionBuilding>());

            CreateDepotPrefab("StorageDepot", "Malzeme Sandığı", "prop_supply_crate", ResourceType.Wood, ResourceType.Metal);
            CreateDepotPrefab("FoodCrate", "Erzak Sandığı", "prop_food_crate", ResourceType.Food, ResourceType.Water, ResourceType.Medicine);

            // ---- Görev 5 ve Tamirci ----
            QuestData q5 = GetOrCreate<QuestData>(QuestFolder + "/Quest_05_FirstDefenses.asset", so =>
            {
                Prop(so, "QuestId").stringValue = "first_defenses";
                Prop(so, "Title").stringValue = "İlk Savunma Hattı";
                Prop(so, "Description").stringValue = "Tamirci duvar iskeletlerini işaretledi. Malzemeleri depoya bırak ve sığınağın etrafına duvar çek.";
                Prop(so, "Chapter").intValue = 1;
                Prop(so, "IsMainQuest").boolValue = true;
                Prop(so, "TurnInNpcId").stringValue = "";
                Prop(so, "XpReward").intValue = 120;
                Prop(so, "GoldReward").intValue = 30;
                Prop(so, "NextQuest").objectReferenceValue = null;
                Prop(so, "StartNextAutomatically").boolValue = false;
                SerializedProperty list = Prop(so, "Objectives");
                list.arraySize = 2;
                FillSignalObjective(list.GetArrayElementAtIndex(0), "Malzemeleri depoya bırak", StorageDepot.DepositSignal, 1);
                FillSignalObjective(list.GetArrayElementAtIndex(1), "Savunma duvarı inşa et", "built_wood_wall", 3);
                Prop(so, "ItemRewards").arraySize = 0;
            });
            LinkQuest4(q4, q5);

            DialogueData walls = GetOrCreate<DialogueData>(DialogueFolder + "/DLG_Mechanic_Walls.asset", so =>
            {
                string[,] lines =
                {
                    { "", "O saldırı sadece başlangıçtı. Sığınağın etrafına duvar çekmeliyiz." },
                    { "", "Ateşin çevresine duvar iskeletlerini işaretledim. Önce odununu ve metalini malzeme sandığına bırak." },
                    { "", "Sonra bir iskeletin yanına gidip E'ye bas ve 'İnşa Et' de. En az üç parça duvar lazım." },
                    { "Sen", "Tamam, hemen işe koyuluyorum." }
                };
                SerializedProperty lineList = Prop(so, "Lines");
                lineList.arraySize = lines.GetLength(0);
                for (int i = 0; i < lines.GetLength(0); i++)
                {
                    SerializedProperty e = lineList.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("speaker").stringValue = lines[i, 0];
                    e.FindPropertyRelative("text").stringValue = lines[i, 1];
                }
                Prop(so, "Choices").arraySize = 0;
            });
            AddMechanicRule(q5, walls);

            // ---- _Systems ve sahne ----
            SetupSystemsPrefab();
            SetupOpenScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string message = Created.Count > 0
                ? "Oluşturulanlar / güncellenenler:\n- " + string.Join("\n- ", Created)
                : "Her şey zaten vardı, hiçbir dosya değişmedi.";
            Debug.Log("[Phase6ContentBuilder] " + message.Replace("\n", " "));
            EditorUtility.DisplayDialog("LAST HAVEN", message, "Tamam");
        }

        // ---------------- Yapı verisi ----------------

        private struct LevelDef
        {
            public string name, sprite;
            public int requiredLevel, effect;
            public float health;
            public ResourceCost[] cost;
        }

        private static LevelDef Lvl(string name, string sprite, int requiredLevel, float health, int effect, params ResourceCost[] cost) =>
            new LevelDef { name = name, sprite = sprite, requiredLevel = requiredLevel, health = health, effect = effect, cost = cost };

        private static ResourceCost Cost(ResourceType type, int amount) => new ResourceCost(type, amount);

        private static BuildingData GetOrCreateBuilding(string assetName, string id, string displayName, BuildingCategory category,
                                                        string description, params LevelDef[] levels)
        {
            return GetOrCreate<BuildingData>($"{BuildingFolder}/{assetName}.asset", so =>
            {
                Prop(so, "BuildingId").stringValue = id;
                Prop(so, "DisplayName").stringValue = displayName;
                Prop(so, "Description").stringValue = description;
                Prop(so, "Icon").objectReferenceValue = Sprite(levels[0].sprite, BuildingSprites);
                Prop(so, "Category").enumValueIndex = (int)category;
                SerializedProperty list = Prop(so, "Levels");
                list.arraySize = levels.Length;
                for (int i = 0; i < levels.Length; i++)
                {
                    SerializedProperty e = list.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("levelName").stringValue = levels[i].name;
                    e.FindPropertyRelative("sprite").objectReferenceValue = Sprite(levels[i].sprite, BuildingSprites);
                    e.FindPropertyRelative("requiredPlayerLevel").intValue = levels[i].requiredLevel;
                    e.FindPropertyRelative("maxHealth").floatValue = levels[i].health;
                    e.FindPropertyRelative("effectValue").intValue = levels[i].effect;
                    SerializedProperty costs = e.FindPropertyRelative("cost");
                    costs.arraySize = levels[i].cost.Length;
                    for (int c = 0; c < levels[i].cost.Length; c++)
                    {
                        SerializedProperty ce = costs.GetArrayElementAtIndex(c);
                        ce.FindPropertyRelative("type").enumValueIndex = (int)levels[i].cost[c].type;
                        ce.FindPropertyRelative("amount").intValue = levels[i].cost[c].amount;
                    }
                }
            });
        }

        // ---------------- Prefab'lar ----------------

        private static void CreateSlotPrefab(string prefabName, BuildingData data, Vector2 solidSize, Vector2 triggerSize,
                                             bool rebuildPathfinding, System.Action<GameObject> addComponents)
        {
            string path = $"{BuildingPrefabFolder}/{prefabName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

            int buildingLayer = LayerMask.NameToLayer("Building");
            GameObject root = new GameObject(prefabName);
            root.layer = buildingLayer;

            List<Collider2D> solids = new List<Collider2D>();
            if (solidSize != Vector2.zero)
            {
                BoxCollider2D solid = root.AddComponent<BoxCollider2D>();
                solid.size = solidSize;
                solid.offset = new Vector2(0f, solidSize.y * 0.5f);
                solid.enabled = false; // İnşa edilince BuildSlot açar.
                solids.Add(solid);
            }

            GameObject visual = new GameObject("Visual");
            visual.layer = buildingLayer;
            visual.transform.SetParent(root.transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            BuildingLevel first = data.GetLevel(1);
            renderer.sprite = first != null ? first.sprite : null;
            renderer.color = new Color(1f, 1f, 1f, 0.35f);
            renderer.sortingLayerName = "Default";
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;

            GameObject area = new GameObject("InteractArea");
            area.layer = LayerMask.NameToLayer("Interactable");
            area.transform.SetParent(root.transform, false);
            BoxCollider2D trigger = area.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = triggerSize;
            trigger.offset = new Vector2(0f, triggerSize.y * 0.45f);

            BuildSlot slot = root.AddComponent<BuildSlot>();
            SerializedObject so = new SerializedObject(slot);
            so.FindProperty("building").objectReferenceValue = data;
            so.FindProperty("spriteRenderer").objectReferenceValue = renderer;
            so.FindProperty("rebuildPathfinding").boolValue = rebuildPathfinding;
            SerializedProperty solidList = so.FindProperty("solidColliders");
            solidList.arraySize = solids.Count;
            for (int i = 0; i < solids.Count; i++) solidList.GetArrayElementAtIndex(i).objectReferenceValue = solids[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            addComponents?.Invoke(root);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            Created.Add($"Prefabs/Buildings/{prefabName}");
        }

        private static void CreateDepotPrefab(string prefabName, string displayName, string sprite, params ResourceType[] accepted)
        {
            string path = $"{EnvironmentPrefabFolder}/{prefabName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

            GameObject root = new GameObject(prefabName);
            root.layer = LayerMask.NameToLayer("Obstacle");
            BoxCollider2D solid = root.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(0.9f, 0.4f);
            solid.offset = new Vector2(0f, 0.2f);

            GameObject visual = new GameObject("Visual");
            visual.layer = root.layer;
            visual.transform.SetParent(root.transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = Sprite(sprite, PropFolder);
            renderer.sortingLayerName = "Default";
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;

            GameObject area = new GameObject("InteractArea");
            area.layer = LayerMask.NameToLayer("Interactable");
            area.transform.SetParent(root.transform, false);
            BoxCollider2D trigger = area.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1.3f, 1.1f);
            trigger.offset = new Vector2(0f, 0.4f);

            StorageDepot depot = root.AddComponent<StorageDepot>();
            SerializedObject so = new SerializedObject(depot);
            so.FindProperty("displayName").stringValue = displayName;
            SerializedProperty list = so.FindProperty("acceptedTypes");
            list.arraySize = accepted.Length;
            for (int i = 0; i < accepted.Length; i++) list.GetArrayElementAtIndex(i).enumValueIndex = (int)accepted[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            Created.Add($"Prefabs/Environment/{prefabName}");
        }

        // ---------------- Görev ----------------

        private static void FillSignalObjective(SerializedProperty e, string description, string signal, int amount)
        {
            e.FindPropertyRelative("type").enumValueIndex = (int)QuestObjectiveType.Signal;
            e.FindPropertyRelative("description").stringValue = description;
            e.FindPropertyRelative("item").objectReferenceValue = null;
            e.FindPropertyRelative("enemy").objectReferenceValue = null;
            e.FindPropertyRelative("targetId").stringValue = signal;
            e.FindPropertyRelative("requiredAmount").intValue = amount;
            e.FindPropertyRelative("consumeOnTurnIn").boolValue = false;
        }

        private static void LinkQuest4(QuestData q4, QuestData q5)
        {
            SerializedObject so = new SerializedObject(q4);
            SerializedProperty next = Prop(so, "NextQuest");
            if (next.objectReferenceValue != null) return;
            next.objectReferenceValue = q5;
            Prop(so, "StartNextAutomatically").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(q4);
            Created.Add("Quest_04 > Next Quest = Quest_05 (otomatik başlar)");
        }

        private static void AddMechanicRule(QuestData q5, DialogueData dialogue)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(MechanicPrefabPath) == null)
            {
                Debug.LogWarning("[Phase6ContentBuilder] NPC_Mechanic prefab'ı bulunamadı; Görev 5 konuşmasını elle ekle.");
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(MechanicPrefabPath);
            try
            {
                NPCController npc = contents.GetComponent<NPCController>();
                if (npc == null) return;
                SerializedObject so = new SerializedObject(npc);
                SerializedProperty rules = so.FindProperty("dialogueRules");
                for (int i = 0; i < rules.arraySize; i++)
                {
                    if (rules.GetArrayElementAtIndex(i).FindPropertyRelative("quest").objectReferenceValue == q5) return;
                }
                rules.InsertArrayElementAtIndex(0);
                SerializedProperty e = rules.GetArrayElementAtIndex(0);
                e.FindPropertyRelative("quest").objectReferenceValue = q5;
                e.FindPropertyRelative("state").enumValueIndex = (int)QuestState.Active;
                e.FindPropertyRelative("dialogue").objectReferenceValue = dialogue;
                e.FindPropertyRelative("showMarker").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, MechanicPrefabPath);
                Created.Add("NPC_Mechanic: Görev 5 konuşması eklendi");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ---------------- _Systems ve sahne ----------------

        private static void SetupSystemsPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SystemsPrefabPath) == null)
            {
                Debug.LogWarning("[Phase6ContentBuilder] _Systems prefab'ı bulunamadı; SettlementStorage ve SettlementManager'ı elle ekle.");
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(SystemsPrefabPath);
            try
            {
                bool changed = false;
                if (contents.GetComponent<SettlementStorage>() == null)
                {
                    SettlementStorage storage = contents.AddComponent<SettlementStorage>();
                    SerializedObject so = new SerializedObject(storage);
                    SerializedProperty stock = so.FindProperty("startingStock");
                    stock.arraySize = 2;
                    stock.GetArrayElementAtIndex(0).FindPropertyRelative("type").enumValueIndex = (int)ResourceType.Food;
                    stock.GetArrayElementAtIndex(0).FindPropertyRelative("amount").intValue = 8;
                    stock.GetArrayElementAtIndex(1).FindPropertyRelative("type").enumValueIndex = (int)ResourceType.Water;
                    stock.GetArrayElementAtIndex(1).FindPropertyRelative("amount").intValue = 4;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    Created.Add("_Systems: SettlementStorage eklendi (8 Yiyecek, 4 Su)");
                    changed = true;
                }
                if (contents.GetComponent<SettlementManager>() == null)
                {
                    contents.AddComponent<SettlementManager>();
                    Created.Add("_Systems: SettlementManager eklendi (gün 3 dakika)");
                    changed = true;
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(contents, SystemsPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void SetupOpenScene()
        {
            int buildingBit = 1 << LayerMask.NameToLayer("Building");
            bool dirty = false;

            PathfindingGrid grid = Object.FindFirstObjectByType<PathfindingGrid>();
            if (grid != null) dirty |= AddLayerToMask(grid, "blockingMask", buildingBit, "PathfindingGrid");

            foreach (EnemySpawner spawner in Object.FindObjectsByType<EnemySpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                dirty |= AddLayerToMask(spawner, "blockingMask", buildingBit, $"EnemySpawner ({spawner.name})");
            }

            if (dirty && grid != null) EditorSceneManager.MarkSceneDirty(grid.gameObject.scene);
        }

        private static bool AddLayerToMask(Object target, string property, int bit, string label)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty mask = so.FindProperty(property);
            if (mask == null || (mask.intValue & bit) != 0) return false;
            mask.intValue |= bit;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
            Created.Add($"Sahne: {label} engel katmanına Building eklendi");
            return true;
        }

        // ---------------- Genel yardımcılar ----------------

        private static T GetOrCreate<T>(string path, System.Action<SerializedObject> fill) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            if (fill != null)
            {
                SerializedObject so = new SerializedObject(asset);
                fill(so);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(asset);
            Created.Add(Path.GetFileNameWithoutExtension(path));
            return asset;
        }

        private static SerializedProperty Prop(SerializedObject so, string propertyName)
        {
            SerializedProperty property = so.FindProperty($"<{propertyName}>k__BackingField");
            if (property == null) Debug.LogError($"[Phase6ContentBuilder] Alan bulunamadı: {propertyName}", so.targetObject);
            return property;
        }

        private static Sprite Sprite(string fileName, string folder)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{folder}/{fileName}.png");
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
