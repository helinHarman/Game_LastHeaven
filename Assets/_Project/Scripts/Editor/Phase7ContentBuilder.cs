using System.Collections.Generic;
using System.IO;
using LastHaven.Core;
using LastHaven.Dialogue;
using LastHaven.Enemies;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.NPC;
using LastHaven.Quests;
using LastHaven.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Phase 7 içeriğini üretir:
    /// - Yeni Tile'lar (asfalt, kaldırım, döşeme, beton duvar, ahşap duvar, orman zemini, ağaç, araba, bariyer).
    /// - Prefabs/Environment/MapTransition (yol tabelası).
    /// - Görev 6 "Ölü Şehir", Görev 7 "Şehrin Kalbi", Görev 8 "Ormandaki Kulübe" + Tamirci ve Yaşlı Sakin konuşmaları.
    /// - _Systems prefab'ına GameSession ekler.
    /// - AÇIK sahneye (sığınak = SandBox) "Ölü Şehir" ve "Orman" çıkışlarını ve giriş noktalarını koyar.
    /// - SandBox, DeadCity ve Forest sahnelerini Build Profiles sahne listesine ekler.
    /// Var olan dosyalara dokunmaz; tekrar çalıştırmak güvenlidir.
    /// Kullanım: LAST HAVEN > Create Phase 7 Content (SandBox sahnesi açıkken)
    /// </summary>
    public static class Phase7ContentBuilder
    {
        public const string Root = "Assets/_Project";
        public const string TileFolder = Root + "/Sprites/Placeholders/Tiles";
        public const string PropFolder = Root + "/Sprites/Placeholders/Props";
        public const string ItemFolder = Root + "/ScriptableObjects/Items";
        public const string QuestFolder = Root + "/ScriptableObjects/Quests";
        public const string DialogueFolder = Root + "/ScriptableObjects/Dialogues";
        public const string TransitionPrefabPath = Root + "/Prefabs/Environment/MapTransition.prefab";
        public const string SystemsPrefabPath = Root + "/Prefabs/Systems/_Systems.prefab";
        public const string SettlementScenePath = Root + "/Scenes/Dev/SandBox.unity";
        public const string CityScenePath = Root + "/Scenes/DeadCity.unity";
        public const string ForestScenePath = Root + "/Scenes/Forest.unity";
        public const string SettlementSceneName = "SandBox";

        private const string MechanicPrefabPath = Root + "/Prefabs/NPC/NPC_Mechanic.prefab";
        private const string OldResidentPrefabPath = Root + "/Prefabs/NPC/NPC_OldResident.prefab";

        public static readonly string[] TileNames =
        {
            "tile_asphalt", "tile_sidewalk", "tile_floor", "tile_concrete_wall", "tile_wood_wall",
            "tile_forest_floor", "tile_tree", "tile_car", "tile_barrier"
        };

        private static readonly List<string> Created = new List<string>();

        [MenuItem("LAST HAVEN/Create Phase 7 Content")]
        private static void Build()
        {
            QuestData q5 = AssetDatabase.LoadAssetAtPath<QuestData>(QuestFolder + "/Quest_05_FirstDefenses.asset");
            if (q5 == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Quest_05 bulunamadı. Önce 'Create Phase 6 Buildings' çalıştır.", "Tamam");
                return;
            }
            if (Prop("prop_signpost") == null || AssetDatabase.LoadAssetAtPath<Sprite>($"{TileFolder}/tile_asphalt.png") == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Phase 7 sprite'ları bulunamadı (Sprites/Placeholders/Tiles ve Props).", "Tamam");
                return;
            }

            Created.Clear();
            EnsureFolder(Root + "/Prefabs/Environment");

            CreateTiles();
            CreateTransitionPrefab();

            ItemData ammo = Item("Item_PistolAmmo");
            ItemData medicine = Item("Item_Medicine");
            ItemData wood = Item("Item_Wood");

            // ---- Görevler ----
            QuestData q6 = GetOrCreate<QuestData>(QuestFolder + "/Quest_06_DeadCity.asset", so =>
                FillQuest(so, "dead_city", "Ölü Şehir", 2,
                    "Duvarlar yükseldi ama erzak azalıyor. Tamirci kuzeydeki yolu açtı: Ölü Şehir'e git, market ve eczaneyi araştır.",
                    "", 120, 30, null,
                    Obj(QuestObjectiveType.Signal, "Ölü Şehir'e git (kuzey yolu)", "arrived_DeadCity", 1),
                    Obj(QuestObjectiveType.Signal, "Marketi araştır", "visited_market", 1),
                    Obj(QuestObjectiveType.Signal, "Eczaneyi araştır", "visited_pharmacy", 1)));

            QuestData q7 = GetOrCreate<QuestData>(QuestFolder + "/Quest_07_HeartOfTheCity.asset", so =>
                FillQuest(so, "heart_of_the_city", "Şehrin Kalbi", 2,
                    "Şehrin güneyinde eski bir depo ve polis merkezi var. İkisini de araştır, yolu zombilerden temizle ve Tamirci'ye anlat.",
                    "mechanic", 200, 60, new ItemStack(ammo, 12),
                    Obj(QuestObjectiveType.Signal, "Depoyu araştır", "visited_warehouse", 1),
                    Obj(QuestObjectiveType.Signal, "Polis merkezini araştır", "visited_police", 1),
                    Obj(QuestObjectiveType.KillEnemy, "Şehirde zombi temizle", "", 8)));

            QuestData q8 = GetOrCreate<QuestData>(QuestFolder + "/Quest_08_ForestCabin.asset", so =>
                FillQuest(so, "forest_cabin", "Ormandaki Kulübe", 2,
                    "Batıdaki ormanda bir avcı kulübesi olduğu söyleniyor. Kulübeyi bul ve kasaba için odun topla.",
                    "", 150, 40, new ItemStack(medicine, 1),
                    Obj(QuestObjectiveType.Signal, "Ormana git (batı yolu)", "arrived_Forest", 1),
                    Obj(QuestObjectiveType.Signal, "Avcı kulübesini bul", "visited_cabin", 1),
                    Obj(QuestObjectiveType.CollectItem, "Odun topla", "", 15, wood)));

            LinkQuest(q5, q6, true);
            LinkQuest(q6, q7, true);
            LinkQuest(q7, q8, true);

            // ---- Konuşmalar ----
            DialogueData mechCity = Dlg("DLG_Mechanic_City", null,
                L("", "Duvarlar sağlam. Ama yiyecek ve ilaç olmadan uzun dayanamayız."),
                L("", "Kuzeydeki yolun önündeki enkazı kaldırdım. Yol seni Ölü Şehir'e götürür."),
                L("", "Market ve eczane hâlâ ayakta. Tabelaya gidip E'ye bas, yeter. Dikkatli ol, sokaklar zombi kaynıyor."),
                L("Sen", "Elimden geleni getireceğim."));
            DialogueData mechCityWaiting = Dlg("DLG_Mechanic_CityWaiting", null,
                L("", "Şehrin güneyinde depo ve polis merkezi var. Orada işimize yarayacak çok şey olmalı."),
                L("", "Sokakları biraz temizle, sonra gel bana anlat."));
            DialogueData mechCityThanks = Dlg("DLG_Mechanic_CityThanks", null,
                L("", "Polis merkezinde mermi mi buldun? Al, bunları da ben biriktirmiştim."),
                L("", "Bir şey daha: Yaşlı Sakin batıdaki ormandan söz ediyordu. Odun stoklarımız orada."));
            DialogueData mechCityReport = Dlg("DLG_Mechanic_CityReport", new[]
                {
                    C("Hepsini gördüm.", DialogueChoiceAction.TurnInQuest, q7, mechCityThanks),
                    C("Henüz değil.", DialogueChoiceAction.None, null, null)
                },
                L("", "Döndün! Şehir nasıldı? Depoya ve polis merkezine girebildin mi?"));
            DialogueData mechForest = Dlg("DLG_Mechanic_Forest", null,
                L("", "Batı yolu ormana çıkar. Odun bulursan Malzeme Sandığı'na bırak."));

            DialogueData oldForest = Dlg("DLG_OldResident_Forest", null,
                L("", "Ormanda eski bir avcı kulübesi vardı. Avcı gideli çok oldu ama kulübede bir şeyler kalmış olabilir."),
                L("", "Şifalı otları da topla. Doktorun ilaç yapmasına yarar."));

            AddRules(MechanicPrefabPath, "NPC_Mechanic",
                Rule(q8, QuestState.Active, mechForest, false),
                Rule(q7, QuestState.ReadyToTurnIn, mechCityReport, true),
                Rule(q7, QuestState.Active, mechCityWaiting, false),
                Rule(q6, QuestState.Active, mechCity, true));
            AddRules(OldResidentPrefabPath, "NPC_OldResident",
                Rule(q8, QuestState.Active, oldForest, true));

            // ---- _Systems, sahne, build listesi ----
            SetupSystemsPrefab();
            SetupSettlementScene(q5, q7);
            AddScenesToBuild();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string message = Created.Count > 0
                ? "Oluşturulanlar / güncellenenler:\n- " + string.Join("\n- ", Created)
                : "Her şey zaten vardı, hiçbir dosya değişmedi.";
            Debug.Log("[Phase7ContentBuilder] " + message.Replace("\n", " "));
            EditorUtility.DisplayDialog("LAST HAVEN", message, "Tamam");
        }

        // ---------------- Test kısayolu ----------------

        [MenuItem("LAST HAVEN/Dev/Görev 1-5'i Atla (Play Mode)")]
        private static void SkipToPhase7()
        {
            if (!Application.isPlaying || QuestManager.Instance == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play'e bas (SandBox sahnesinde). Bu kısayol sadece oyun çalışırken işe yarar.", "Tamam");
                return;
            }
            string[] names =
            {
                "Quest_01_LightTheFire", "Quest_02_MeetSurvivors", "Quest_03_FirstZombieAttack",
                "Quest_04_StrengthenShelter", "Quest_05_FirstDefenses"
            };
            foreach (string questName in names)
            {
                QuestData quest = AssetDatabase.LoadAssetAtPath<QuestData>($"{QuestFolder}/{questName}.asset");
                if (quest != null) QuestManager.Instance.DebugForceComplete(quest);
            }
            Debug.Log("[Phase7ContentBuilder] TEST: Görev 1-5 tamamlandı sayıldı. Görev 6 'Ölü Şehir' başlamış olmalı.");
        }

        // ---------------- Tile'lar ve tabela ----------------

        private static void CreateTiles()
        {
            foreach (string tileName in TileNames)
            {
                string path = $"{TileFolder}/{tileName}.asset";
                if (AssetDatabase.LoadAssetAtPath<Tile>(path) != null) continue;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{TileFolder}/{tileName}.png");
                if (sprite == null)
                {
                    Debug.LogWarning($"[Phase7ContentBuilder] {tileName}.png bulunamadı.");
                    continue;
                }
                Tile tile = ScriptableObject.CreateInstance<Tile>();
                tile.sprite = sprite;
                tile.colliderType = Tile.ColliderType.Grid; // Engel katmanında tam kare çarpışma.
                AssetDatabase.CreateAsset(tile, path);
                Created.Add("Tile: " + tileName);
            }
        }

        public static Tile LoadTile(string tileName)
        {
            return AssetDatabase.LoadAssetAtPath<Tile>($"{TileFolder}/{tileName}.asset");
        }

        private static void CreateTransitionPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(TransitionPrefabPath) != null) return;

            int obstacle = LayerMask.NameToLayer("Obstacle");
            GameObject root = new GameObject("MapTransition");
            root.layer = obstacle;
            BoxCollider2D solid = root.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(0.3f, 0.25f);
            solid.offset = new Vector2(0f, 0.12f);

            GameObject visual = new GameObject("Visual");
            visual.layer = obstacle;
            visual.transform.SetParent(root.transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = Prop("prop_signpost");
            renderer.sortingLayerName = "Default";
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;

            GameObject area = new GameObject("InteractArea");
            area.layer = LayerMask.NameToLayer("Interactable");
            area.transform.SetParent(root.transform, false);
            CircleCollider2D trigger = area.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 1.1f;
            trigger.offset = new Vector2(0f, 0.4f);

            GameObject label = new GameObject("Label");
            label.transform.SetParent(root.transform, false);
            label.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            TextMeshPro text = label.AddComponent<TextMeshPro>();
            text.text = "Ölü Şehir";
            text.fontSize = 3f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(1f, 0.9f, 0.65f);
            text.rectTransform.sizeDelta = new Vector2(6f, 1f);
            Renderer textRenderer = label.GetComponent<Renderer>();
            if (textRenderer != null) textRenderer.sortingLayerName = "Overhead";

            MapTransition transition = root.AddComponent<MapTransition>();
            SerializedObject so = new SerializedObject(transition);
            so.FindProperty("label").objectReferenceValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, TransitionPrefabPath);
            Object.DestroyImmediate(root);
            Created.Add("Prefabs/Environment/MapTransition");
        }

        /// <summary>Sahneye bir harita çıkışı koyar ve ayarlarını yapar.</summary>
        public static MapTransition PlaceTransition(Scene scene, Transform parent, string objectName, Vector3 position,
                                                    string targetScene, string targetSpawnId, string destinationName,
                                                    QuestData requiredQuest, QuestState requiredState, string lockedMessage)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TransitionPrefabPath);
            if (prefab == null) return null;
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.name = objectName;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;

            MapTransition transition = go.GetComponent<MapTransition>();
            SerializedObject so = new SerializedObject(transition);
            so.FindProperty("targetScene").stringValue = targetScene;
            so.FindProperty("targetSpawnId").stringValue = targetSpawnId;
            so.FindProperty("destinationName").stringValue = destinationName;
            so.FindProperty("requiredQuest").objectReferenceValue = requiredQuest;
            so.FindProperty("requiredState").enumValueIndex = (int)requiredState;
            if (!string.IsNullOrEmpty(lockedMessage)) so.FindProperty("lockedMessage").stringValue = lockedMessage;
            so.ApplyModifiedPropertiesWithoutUndo();

            TMP_Text label = go.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.text = destinationName;
                EditorUtility.SetDirty(label);
            }
            return transition;
        }

        public static SpawnPoint PlaceSpawnPoint(Scene scene, Transform parent, string spawnId, Vector3 position)
        {
            GameObject go = new GameObject("Spawn_" + spawnId);
            SceneManager.MoveGameObjectToScene(go, scene);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;
            SpawnPoint point = go.AddComponent<SpawnPoint>();
            SerializedObject so = new SerializedObject(point);
            so.FindProperty("spawnId").stringValue = spawnId;
            so.ApplyModifiedPropertiesWithoutUndo();
            return point;
        }

        // ---------------- Sığınak sahnesi ----------------

        private static void SetupSettlementScene(QuestData q5, QuestData q7)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != SettlementSceneName)
            {
                Debug.LogWarning($"[Phase7ContentBuilder] Açık sahne '{scene.name}', SandBox değil. Çıkış tabelaları eklenmedi; SandBox'ı açıp aracı tekrar çalıştır.");
                Created.Add("UYARI: Çıkışlar eklenmedi (SandBox sahnesi açık değildi)");
                return;
            }
            foreach (MapTransition existing in Object.FindObjectsByType<MapTransition>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (existing.gameObject.scene == scene) return; // Zaten eklenmiş.
            }

            MapLayers layers = MapLayers.Find(scene);
            if (layers.ground == null)
            {
                Debug.LogWarning("[Phase7ContentBuilder] Zemin Tilemap'i bulunamadı; çıkışları elle yerleştir.");
                return;
            }
            layers.ground.CompressBounds();
            BoundsInt b = layers.ground.cellBounds;
            int cx = (b.xMin + b.xMax) / 2;
            int cy = (b.yMin + b.yMax) / 2;

            GameObject exits = new GameObject("MapExits");
            SceneManager.MoveGameObjectToScene(exits, scene);

            Vector3Int north = layers.FindFreeCell(new Vector3Int(cx, b.yMax - 3, 0));
            Vector3Int northSpawn = layers.FindFreeCell(new Vector3Int(north.x, north.y - 2, 0));
            Vector3Int west = layers.FindFreeCell(new Vector3Int(b.xMin + 2, cy, 0));
            Vector3Int westSpawn = layers.FindFreeCell(new Vector3Int(west.x + 2, west.y, 0));

            PlaceTransition(scene, exits.transform, "ToDeadCity", layers.ground.GetCellCenterWorld(north),
                "DeadCity", "from_settlement", "Ölü Şehir", q5, QuestState.Completed,
                "Yol enkazla kapalı. Önce sığınağı güçlendir (Görev 5).");
            PlaceSpawnPoint(scene, exits.transform, "from_deadcity", layers.ground.GetCellCenterWorld(northSpawn));

            PlaceTransition(scene, exits.transform, "ToForest", layers.ground.GetCellCenterWorld(west),
                "Forest", "from_settlement", "Orman", q7, QuestState.Completed,
                "Orman yolu tehlikeli. Önce şehirdeki işi bitir (Görev 7).");
            PlaceSpawnPoint(scene, exits.transform, "from_forest", layers.ground.GetCellCenterWorld(westSpawn));

            EditorSceneManager.MarkSceneDirty(scene);
            Created.Add("Sahne: MapExits (ToDeadCity kuzeyde, ToForest batıda + giriş noktaları). Sahneyi kaydet (Ctrl+S).");
        }

        private static void AddScenesToBuild()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool changed = false;
            foreach (string path in new[] { SettlementScenePath, CityScenePath, ForestScenePath })
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                {
                    Debug.LogWarning($"[Phase7ContentBuilder] Sahne bulunamadı: {path}");
                    continue;
                }
                bool found = false;
                foreach (EditorBuildSettingsScene s in scenes)
                {
                    if (s.path != path) continue;
                    found = true;
                    if (!s.enabled)
                    {
                        s.enabled = true;
                        changed = true;
                    }
                }
                if (found) continue;
                scenes.Add(new EditorBuildSettingsScene(path, true));
                changed = true;
                Created.Add("Build listesi: " + Path.GetFileNameWithoutExtension(path));
            }
            if (changed) EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void SetupSystemsPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SystemsPrefabPath) == null)
            {
                Debug.LogWarning("[Phase7ContentBuilder] _Systems prefab'ı bulunamadı; GameSession'ı elle ekle.");
                return;
            }
            GameObject contents = PrefabUtility.LoadPrefabContents(SystemsPrefabPath);
            try
            {
                if (contents.GetComponent<GameSession>() != null) return;
                contents.AddComponent<GameSession>();
                PrefabUtility.SaveAsPrefabAsset(contents, SystemsPrefabPath);
                Created.Add("_Systems: GameSession eklendi");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ---------------- Görev yardımcıları ----------------

        private struct ObjDef
        {
            public QuestObjectiveType type;
            public string description, target;
            public int amount;
            public ItemData item;
        }

        private static ObjDef Obj(QuestObjectiveType type, string description, string target, int amount, ItemData item = null) =>
            new ObjDef { type = type, description = description, target = target, amount = amount, item = item };

        private static void FillQuest(SerializedObject so, string id, string title, int chapter, string description, string turnInNpc,
                                      int xp, int gold, ItemStack reward, params ObjDef[] objectives)
        {
            P(so, "QuestId").stringValue = id;
            P(so, "Title").stringValue = title;
            P(so, "Description").stringValue = description;
            P(so, "Chapter").intValue = chapter;
            P(so, "IsMainQuest").boolValue = true;
            P(so, "TurnInNpcId").stringValue = turnInNpc;
            P(so, "XpReward").intValue = xp;
            P(so, "GoldReward").intValue = gold;
            P(so, "NextQuest").objectReferenceValue = null;
            P(so, "StartNextAutomatically").boolValue = true;

            SerializedProperty list = P(so, "Objectives");
            list.arraySize = objectives.Length;
            for (int i = 0; i < objectives.Length; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("type").enumValueIndex = (int)objectives[i].type;
                e.FindPropertyRelative("description").stringValue = objectives[i].description;
                e.FindPropertyRelative("item").objectReferenceValue = objectives[i].item;
                e.FindPropertyRelative("enemy").objectReferenceValue = null;
                e.FindPropertyRelative("targetId").stringValue = objectives[i].target;
                e.FindPropertyRelative("requiredAmount").intValue = objectives[i].amount;
                e.FindPropertyRelative("consumeOnTurnIn").boolValue = false;
            }

            SerializedProperty rewards = P(so, "ItemRewards");
            rewards.arraySize = reward != null && reward.item != null ? 1 : 0;
            if (rewards.arraySize == 1)
            {
                SerializedProperty r = rewards.GetArrayElementAtIndex(0);
                r.FindPropertyRelative("item").objectReferenceValue = reward.item;
                r.FindPropertyRelative("amount").intValue = reward.amount;
            }
        }

        private static void LinkQuest(QuestData from, QuestData to, bool automatic)
        {
            if (from == null || to == null) return;
            SerializedObject so = new SerializedObject(from);
            SerializedProperty next = P(so, "NextQuest");
            if (next.objectReferenceValue != null) return;
            next.objectReferenceValue = to;
            P(so, "StartNextAutomatically").boolValue = automatic;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(from);
            Created.Add($"{from.name} > Next Quest = {to.name}");
        }

        private struct LineDef { public string speaker, text; }
        private struct ChoiceDef { public string text; public DialogueChoiceAction action; public QuestData quest; public DialogueData next; }
        private struct RuleDef { public QuestData quest; public QuestState state; public DialogueData dialogue; public bool marker; }

        private static LineDef L(string speaker, string text) => new LineDef { speaker = speaker, text = text };
        private static ChoiceDef C(string text, DialogueChoiceAction action, QuestData quest, DialogueData next) =>
            new ChoiceDef { text = text, action = action, quest = quest, next = next };
        private static RuleDef Rule(QuestData quest, QuestState state, DialogueData dialogue, bool marker) =>
            new RuleDef { quest = quest, state = state, dialogue = dialogue, marker = marker };

        private static DialogueData Dlg(string assetName, ChoiceDef[] choices, params LineDef[] lines)
        {
            return GetOrCreate<DialogueData>($"{DialogueFolder}/{assetName}.asset", so =>
            {
                SerializedProperty lineList = P(so, "Lines");
                lineList.arraySize = lines.Length;
                for (int i = 0; i < lines.Length; i++)
                {
                    SerializedProperty e = lineList.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("speaker").stringValue = lines[i].speaker;
                    e.FindPropertyRelative("text").stringValue = lines[i].text;
                }
                SerializedProperty choiceList = P(so, "Choices");
                choiceList.arraySize = choices != null ? choices.Length : 0;
                for (int i = 0; choices != null && i < choices.Length; i++)
                {
                    SerializedProperty e = choiceList.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("text").stringValue = choices[i].text;
                    e.FindPropertyRelative("action").enumValueIndex = (int)choices[i].action;
                    e.FindPropertyRelative("quest").objectReferenceValue = choices[i].quest;
                    e.FindPropertyRelative("nextDialogue").objectReferenceValue = choices[i].next;
                }
            });
        }

        /// <summary>Kuralları NPC prefab'ının listesinin BAŞINA, verilen sırayla ekler (ilk eşleşen kural konuşur).</summary>
        private static void AddRules(string prefabPath, string label, params RuleDef[] newRules)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                Debug.LogWarning($"[Phase7ContentBuilder] {label} prefab'ı bulunamadı; konuşma kurallarını elle ekle.");
                return;
            }
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                NPCController npc = contents.GetComponent<NPCController>();
                if (npc == null) return;
                SerializedObject so = new SerializedObject(npc);
                SerializedProperty rules = so.FindProperty("dialogueRules");
                int added = 0;
                for (int r = newRules.Length - 1; r >= 0; r--)
                {
                    RuleDef def = newRules[r];
                    bool exists = false;
                    for (int i = 0; i < rules.arraySize; i++)
                    {
                        SerializedProperty e = rules.GetArrayElementAtIndex(i);
                        if (e.FindPropertyRelative("quest").objectReferenceValue == def.quest &&
                            e.FindPropertyRelative("state").enumValueIndex == (int)def.state) exists = true;
                    }
                    if (exists) continue;
                    rules.InsertArrayElementAtIndex(0);
                    SerializedProperty n = rules.GetArrayElementAtIndex(0);
                    n.FindPropertyRelative("quest").objectReferenceValue = def.quest;
                    n.FindPropertyRelative("state").enumValueIndex = (int)def.state;
                    n.FindPropertyRelative("dialogue").objectReferenceValue = def.dialogue;
                    n.FindPropertyRelative("showMarker").boolValue = def.marker;
                    added++;
                }
                if (added == 0) return;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                Created.Add($"{label}: {added} yeni konuşma kuralı");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ---------------- Genel yardımcılar ----------------

        public static ItemData Item(string assetName) => AssetDatabase.LoadAssetAtPath<ItemData>($"{ItemFolder}/{assetName}.asset");

        public static Sprite Prop(string fileName) => AssetDatabase.LoadAssetAtPath<Sprite>($"{PropFolder}/{fileName}.png");

        private static T GetOrCreate<T>(string path, System.Action<SerializedObject> fill) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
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

        private static SerializedProperty P(SerializedObject so, string propertyName)
        {
            SerializedProperty property = so.FindProperty($"<{propertyName}>k__BackingField");
            if (property == null) Debug.LogError($"[Phase7ContentBuilder] Alan bulunamadı: {propertyName}", so.targetObject);
            return property;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }

    /// <summary>Bir sahnedeki zemin ve engel Tilemap'lerini bulur, boş hücre arar.</summary>
    public class MapLayers
    {
        public Tilemap ground;
        public Tilemap obstacles;
        public readonly List<Tilemap> others = new List<Tilemap>();

        public static MapLayers Find(Scene scene)
        {
            MapLayers result = new MapLayers();
            int obstacleLayer = LayerMask.NameToLayer("Obstacle");

            // Önce MapBounds'un kullandığı zemin.
            foreach (MapBounds bounds in Object.FindObjectsByType<MapBounds>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (bounds.gameObject.scene != scene) continue;
                SerializedObject so = new SerializedObject(bounds);
                result.ground = so.FindProperty("sourceTilemap").objectReferenceValue as Tilemap;
            }

            foreach (Tilemap map in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (map.gameObject.scene != scene || map == result.ground) continue;
                if (result.obstacles == null && (map.gameObject.layer == obstacleLayer || map.GetComponent<TilemapCollider2D>() != null))
                {
                    result.obstacles = map;
                }
                else if (result.ground == null && map.name.ToLower().Contains("ground"))
                {
                    result.ground = map;
                }
                else
                {
                    result.others.Add(map);
                }
            }
            return result;
        }

        public bool IsFree(Vector3Int cell)
        {
            if (ground != null && !ground.HasTile(cell)) return false;
            return obstacles == null || !obstacles.HasTile(cell);
        }

        /// <summary>Verilen hücreye en yakın, zemini olan ve engel olmayan hücre.</summary>
        public Vector3Int FindFreeCell(Vector3Int start)
        {
            for (int r = 0; r < 12; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        Vector3Int cell = new Vector3Int(start.x + dx, start.y + dy, 0);
                        if (IsFree(cell)) return cell;
                    }
                }
            }
            return start;
        }
    }
}
