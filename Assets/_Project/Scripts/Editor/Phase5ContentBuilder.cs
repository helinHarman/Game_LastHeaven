using System.Collections.Generic;
using System.IO;
using LastHaven.Characters;
using LastHaven.Dialogue;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.NPC;
using LastHaven.Quests;
using LastHaven.ResourceManagement;
using LastHaven.Weapons;
using LastHaven.World;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Phase 5 içeriğini üretir:
    /// - Eşyalar: Kibrit, Patates Çuvalı (+ Weapon_PotatoSack silahı).
    /// - Görevler: Quest_01..04 (Ateşi Yak, Hayatta Kalanlarla Tanış, İlk Saldırı, Sığınağı Güçlendir).
    /// - Konuşmalar (DLG_*), NPC verileri (NPC_*), NPC animatörleri.
    /// - Prefab'lar: NPC_OldResident, NPC_Doctor, NPC_Mechanic, NPC_YoungSurvivor, Campfire.
    /// - _Systems prefab'ına QuestManager ekler (ilk görev: Quest_01).
    /// - Player prefab'ında Pickup Prefab boşsa ItemPickup'ı atar.
    /// Var olan dosyalara dokunmaz; tekrar çalıştırmak güvenlidir.
    /// Kullanım: LAST HAVEN > Create Phase 5 Quest Content
    /// </summary>
    public static class Phase5ContentBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ItemFolder = Root + "/ScriptableObjects/Items";
        private const string WeaponFolder = Root + "/ScriptableObjects/Weapons";
        private const string QuestFolder = Root + "/ScriptableObjects/Quests";
        private const string DialogueFolder = Root + "/ScriptableObjects/Dialogues";
        private const string NpcDataFolder = Root + "/ScriptableObjects/NPC";
        private const string CharacterSprites = Root + "/Sprites/Placeholders/Characters";
        private const string IconFolder = Root + "/Sprites/Placeholders/Items";
        private const string PropFolder = Root + "/Sprites/Placeholders/Props";
        private const string FxFolder = Root + "/Sprites/Placeholders/FX";
        private const string NpcPrefabFolder = Root + "/Prefabs/NPC";
        private const string CampfirePrefabPath = Root + "/Prefabs/Environment/Campfire.prefab";
        private const string SystemsPrefabPath = Root + "/Prefabs/Systems/_Systems.prefab";
        private const string PlayerPrefabPath = Root + "/Prefabs/Characters/Player.prefab";
        private const string PickupPrefabPath = Root + "/Prefabs/Items/ItemPickup.prefab";

        private static readonly List<string> Created = new List<string>();

        [MenuItem("LAST HAVEN/Create Phase 5 Quest Content")]
        private static void Build()
        {
            if (LayerMask.NameToLayer("NPC") < 0 || LayerMask.NameToLayer("Interactable") < 0 || LayerMask.NameToLayer("Obstacle") < 0)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "NPC, Interactable ve Obstacle katmanları bulunamadı (Tags and Layers).", "Tamam");
                return;
            }
            ItemData wood = AssetDatabase.LoadAssetAtPath<ItemData>(ItemFolder + "/Item_Wood.asset");
            ItemData metal = AssetDatabase.LoadAssetAtPath<ItemData>(ItemFolder + "/Item_Metal.asset");
            ItemData bandage = AssetDatabase.LoadAssetAtPath<ItemData>(ItemFolder + "/Item_Bandage.asset");
            if (wood == null || metal == null || bandage == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Phase 4 eşyaları bulunamadı. Önce 'LAST HAVEN > Create Phase 4 Items and Prefabs' çalıştır.", "Tamam");
                return;
            }
            if (Sprite("icon_matches", IconFolder) == null || Sprite("old_resident_idle_down_0", CharacterSprites + "/OldResident") == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Phase 5 sprite'ları bulunamadı. Sprites/Placeholders klasörünü kontrol et.", "Tamam");
                return;
            }

            Created.Clear();
            foreach (string folder in new[] { ItemFolder, WeaponFolder, QuestFolder, DialogueFolder, NpcDataFolder, NpcPrefabFolder, Root + "/Prefabs/Environment" })
            {
                EnsureFolder(folder);
            }

            // ---- Eşyalar ----
            WeaponData sackWeapon = GetOrCreate<WeaponData>(WeaponFolder + "/Weapon_PotatoSack.asset", so =>
            {
                Prop(so, "WeaponId").stringValue = "potato_sack";
                Prop(so, "DisplayName").stringValue = "Patates Çuvalı";
                Prop(so, "Icon").objectReferenceValue = Sprite("icon_potato_sack", IconFolder);
                Prop(so, "Type").enumValueIndex = (int)WeaponType.Melee;
                Prop(so, "Damage").floatValue = 20f;
                Prop(so, "AttackCooldown").floatValue = 0.8f;
                Prop(so, "KnockbackForce").floatValue = 9f;
                Prop(so, "MeleeRange").floatValue = 1.2f;
                Prop(so, "MeleeWindup").floatValue = 0.15f;
            });
            ItemData matches = GetOrCreate<ItemData>(ItemFolder + "/Item_Matches.asset", so =>
                FillItem(so, "matches", "Kibrit", "Islanmamış bir kutu kibrit. Ateş yakmak için şart.", "icon_matches", ItemCategory.Misc, 10, null));
            ItemData sack = GetOrCreate<ItemData>(ItemFolder + "/Item_PotatoSack.asset", so =>
                FillItem(so, "potato_sack", "Patates Çuvalı", "Ağır bir patates çuvalı. İyi bir silah değil ama zombiyi geri itecek kadar ağır.", "icon_potato_sack", ItemCategory.Weapon, 1, sackWeapon));

            // ---- Görevler (önce boş oluşturulur, sonra birbirine bağlanır) ----
            QuestData q1 = GetOrCreate<QuestData>(QuestFolder + "/Quest_01_LightTheFire.asset", null);
            QuestData q2 = GetOrCreate<QuestData>(QuestFolder + "/Quest_02_MeetSurvivors.asset", null);
            QuestData q3 = GetOrCreate<QuestData>(QuestFolder + "/Quest_03_FirstZombieAttack.asset", null);
            QuestData q4 = GetOrCreate<QuestData>(QuestFolder + "/Quest_04_StrengthenShelter.asset", null);

            if (Created.Contains("Quest_01_LightTheFire"))
            {
                FillQuest(q1, "light_the_fire", "Ateşi Yak", "Sığınak karanlık ve soğuk. Büyük ateşi yakmak için odun ve kibrit bul.",
                    "", 50, 10, null, q2, true,
                    Collect("Odun topla", wood, 5), Collect("Kibrit bul", matches, 1), Signal("Büyük ateşi yak", "campfire_lit"));
            }
            if (Created.Contains("Quest_02_MeetSurvivors"))
            {
                FillQuest(q2, "meet_survivors", "Hayatta Kalanlarla Tanış", "Ateşin ışığı saklanan insanları ortaya çıkardı. Yaşlı Sakin ile konuş.",
                    "", 25, 0, null, q3, true,
                    Talk("Yaşlı Sakin ile konuş", "old_resident"));
            }
            if (Created.Contains("Quest_03_FirstZombieAttack"))
            {
                FillQuest(q3, "first_zombie_attack", "İlk Saldırı", "Bir zombi sığınağa yaklaşıyor. Güçlü bir silahın yok; ateşin yanındaki patates çuvalını kullan.",
                    "", 60, 20, new ItemStack(bandage, 2), q4, false,
                    Collect("Patates çuvalını al", sack, 1), Kill("Zombiyi durdur", 1));
            }
            if (Created.Contains("Quest_04_StrengthenShelter"))
            {
                FillQuest(q4, "strengthen_shelter", "Sığınağı Güçlendir", "Tamirci sığınağın etrafına duvar yapmak istiyor. 10 odun ve 5 metal getir. Sandıklara bak; şehir merkezindeki depo da iyi bir yer olabilir.",
                    "mechanic", 100, 40, null, null, false,
                    Collect("Odun getir", wood, 10), Collect("Metal getir", metal, 5));
            }

            // ---- Konuşmalar ----
            DialogueData oldMeet = Dlg("DLG_OldResident_Meet", null,
                L("", "Ateşi sen mi yaktın? Aylardır böyle bir ışık görmemiştik."),
                L("", "Ben buranın en yaşlısıyım. Doktor, Tamirci ve genç bir çocukla birlikte yıkık evlerde saklanıyorduk."),
                L("Sen", "Burası hepimiz için bir sığınak olabilir."),
                L("", "Belki... Dur! Duydun mu? Işık onları da çekti. Bir zombi geliyor!"),
                L("", "Silahımız yok. Ateşin yanındaki patates çuvalını kap ve onu uzaklaştır!"));
            DialogueData oldAttack = Dlg("DLG_OldResident_Attack", null,
                L("", "Çabuk! Patates çuvalı ateşin yanında. Zombiyi uzaklaştır!"));
            DialogueData oldAfter = Dlg("DLG_OldResident_AfterAttack", null,
                L("", "İyi iş çıkardın. Ama bu sonuncusu olmayacak."),
                L("", "Tamirci ile konuş. Duvar olmadan burada uzun süre dayanamayız."));
            DialogueData oldDefault = Dlg("DLG_OldResident_Default", null,
                L("", "Ateş sönmesin. Işık bize umut veriyor."));

            DialogueData mechThanks = Dlg("DLG_Mechanic_Thanks", null,
                L("", "Harika! Bu malzemelerle ilk duvarı kurabiliriz."),
                L("", "Nereye yapacağımızı birlikte seçeriz. Biraz zaman ver."));
            DialogueData mechOffer = Dlg("DLG_Mechanic_Offer", new[]
                {
                    C("Tamam, getireceğim.", DialogueChoiceAction.StartQuest, q4, null),
                    C("Sonra konuşalım.", DialogueChoiceAction.None, null, null)
                },
                L("", "O zombi son olmayacak. Sığınağın etrafına bir duvar lazım."),
                L("", "Bana 10 odun ve 5 metal getir, gerisini ben hallederim."));
            DialogueData mechWaiting = Dlg("DLG_Mechanic_Waiting", null,
                L("", "10 odun ve 5 metal. Sandıklara bak. Şehir merkezindeki depo da dolu olabilir."));
            DialogueData mechTurnIn = Dlg("DLG_Mechanic_TurnIn", new[]
                {
                    C("Al, hepsi burada.", DialogueChoiceAction.TurnInQuest, q4, mechThanks),
                    C("Henüz değil.", DialogueChoiceAction.None, null, null)
                },
                L("", "Malzemeleri getirdin mi?"));
            DialogueData mechDefault = Dlg("DLG_Mechanic_Default", null,
                L("", "Ben tamirciyim. Kırık ne varsa onarırım ama malzeme olmadan elim kolum bağlı."));

            DialogueData doctorDefault = Dlg("DLG_Doctor_Default", null,
                L("", "Ben doktorum. İlaç stoklarımız neredeyse bitti."),
                L("", "Bandaj ya da ilaç bulursan kendine sakla, ama yaralılar için de bir kenara ayır."));
            DialogueData youngDefault = Dlg("DLG_YoungSurvivor_Default", null,
                L("", "Şehir merkezini iyi bilirim. Market ve depo hâlâ dolu olabilir."),
                L("", "Ama oralar zombi kaynıyor. Hızlı olanlarından sakın, koşarak bile zor kaçılır."));

            // ---- NPC verileri ----
            NPCData oldData = Npc("NPC_OldResident", "old_resident", "Yaşlı Sakin", "Kasabanın geçmişini bilir, ilk görevleri verir.", "OldResident", "old_resident");
            NPCData doctorData = Npc("NPC_Doctor", "doctor", "Doktor", "Yaralıları tedavi eder, ilaç ister.", "Doctor", "doctor");
            NPCData mechData = Npc("NPC_Mechanic", "mechanic", "Tamirci", "Duvarları ve yapıları onarır.", "Mechanic", "mechanic");
            NPCData youngData = Npc("NPC_YoungSurvivor", "young_survivor", "Genç Hayatta Kalan", "Keşif ve kaynak toplamada yardım eder.", "YoungSurvivor", "young_survivor");

            // ---- NPC prefab'ları ----
            Sprite marker = Sprite("fx_quest_marker", FxFolder);
            CreateNpcPrefab("NPC_OldResident", "OldResident", "old_resident", oldData, oldDefault, marker,
                Rule(q2, QuestState.Active, oldMeet, true),
                Rule(q3, QuestState.Active, oldAttack, false),
                Rule(q3, QuestState.Completed, oldAfter, false));
            CreateNpcPrefab("NPC_Mechanic", "Mechanic", "mechanic", mechData, mechDefault, marker,
                Rule(q4, QuestState.Completed, mechThanks, false),
                Rule(q4, QuestState.ReadyToTurnIn, mechTurnIn, true),
                Rule(q4, QuestState.Active, mechWaiting, false),
                Rule(q3, QuestState.Completed, mechOffer, true));
            CreateNpcPrefab("NPC_Doctor", "Doctor", "doctor", doctorData, doctorDefault, marker);
            CreateNpcPrefab("NPC_YoungSurvivor", "YoungSurvivor", "young_survivor", youngData, youngDefault, marker);

            // ---- Kamp ateşi ----
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CampfirePrefabPath) == null)
            {
                CreateCampfirePrefab(wood, matches);
                Created.Add("Prefabs/Environment/Campfire");
            }

            // ---- _Systems ve Player ----
            SetupSystemsPrefab(q1);
            SetupPlayerPrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string message = Created.Count > 0
                ? "Oluşturulanlar / güncellenenler:\n- " + string.Join("\n- ", Created)
                : "Her şey zaten vardı, hiçbir dosya değişmedi.";
            Debug.Log("[Phase5ContentBuilder] " + message.Replace("\n", " "));
            EditorUtility.DisplayDialog("LAST HAVEN", message, "Tamam");
        }

        // ---------------- Veri yardımcıları ----------------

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

        private static void FillItem(SerializedObject so, string id, string displayName, string description, string icon,
                                     ItemCategory category, int maxStack, WeaponData weapon)
        {
            Prop(so, "ItemId").stringValue = id;
            Prop(so, "DisplayName").stringValue = displayName;
            Prop(so, "Description").stringValue = description;
            Prop(so, "Icon").objectReferenceValue = Sprite(icon, IconFolder);
            Prop(so, "Category").enumValueIndex = (int)category;
            Prop(so, "MaxStack").intValue = maxStack;
            Prop(so, "Weapon").objectReferenceValue = weapon;
            Prop(so, "ResourceType").enumValueIndex = (int)ResourceType.None;
            Prop(so, "ResourceValue").intValue = 0;
        }

        private struct ObjectiveDef
        {
            public QuestObjectiveType type;
            public string description, targetId;
            public ItemData item;
            public int amount;
        }

        private static ObjectiveDef Collect(string text, ItemData item, int amount) =>
            new ObjectiveDef { type = QuestObjectiveType.CollectItem, description = text, item = item, amount = amount };
        private static ObjectiveDef Kill(string text, int amount) =>
            new ObjectiveDef { type = QuestObjectiveType.KillEnemy, description = text, amount = amount };
        private static ObjectiveDef Talk(string text, string npcId) =>
            new ObjectiveDef { type = QuestObjectiveType.TalkToNpc, description = text, targetId = npcId, amount = 1 };
        private static ObjectiveDef Signal(string text, string signalId) =>
            new ObjectiveDef { type = QuestObjectiveType.Signal, description = text, targetId = signalId, amount = 1 };

        private static void FillQuest(QuestData quest, string id, string title, string description, string turnInNpc,
                                      int xp, int gold, ItemStack itemReward, QuestData next, bool autoNext,
                                      params ObjectiveDef[] objectives)
        {
            SerializedObject so = new SerializedObject(quest);
            Prop(so, "QuestId").stringValue = id;
            Prop(so, "Title").stringValue = title;
            Prop(so, "Description").stringValue = description;
            Prop(so, "Chapter").intValue = 1;
            Prop(so, "IsMainQuest").boolValue = true;
            Prop(so, "TurnInNpcId").stringValue = turnInNpc;
            Prop(so, "XpReward").intValue = xp;
            Prop(so, "GoldReward").intValue = gold;
            Prop(so, "NextQuest").objectReferenceValue = next;
            Prop(so, "StartNextAutomatically").boolValue = autoNext;

            SerializedProperty list = Prop(so, "Objectives");
            list.arraySize = objectives.Length;
            for (int i = 0; i < objectives.Length; i++)
            {
                SerializedProperty e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("type").enumValueIndex = (int)objectives[i].type;
                e.FindPropertyRelative("description").stringValue = objectives[i].description;
                e.FindPropertyRelative("item").objectReferenceValue = objectives[i].item;
                e.FindPropertyRelative("enemy").objectReferenceValue = null;
                e.FindPropertyRelative("targetId").stringValue = objectives[i].targetId ?? "";
                e.FindPropertyRelative("requiredAmount").intValue = Mathf.Max(1, objectives[i].amount);
                e.FindPropertyRelative("consumeOnTurnIn").boolValue = true;
            }

            SerializedProperty rewards = Prop(so, "ItemRewards");
            rewards.arraySize = itemReward != null ? 1 : 0;
            if (itemReward != null)
            {
                SerializedProperty r = rewards.GetArrayElementAtIndex(0);
                r.FindPropertyRelative("item").objectReferenceValue = itemReward.item;
                r.FindPropertyRelative("amount").intValue = itemReward.amount;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(quest);
        }

        private struct LineDef { public string speaker, text; }
        private struct ChoiceDef { public string text; public DialogueChoiceAction action; public QuestData quest; public DialogueData next; }

        private static LineDef L(string speaker, string text) => new LineDef { speaker = speaker, text = text };
        private static ChoiceDef C(string text, DialogueChoiceAction action, QuestData quest, DialogueData next) =>
            new ChoiceDef { text = text, action = action, quest = quest, next = next };

        private static DialogueData Dlg(string assetName, ChoiceDef[] choices, params LineDef[] lines)
        {
            return GetOrCreate<DialogueData>($"{DialogueFolder}/{assetName}.asset", so =>
            {
                SerializedProperty lineList = Prop(so, "Lines");
                lineList.arraySize = lines.Length;
                for (int i = 0; i < lines.Length; i++)
                {
                    SerializedProperty e = lineList.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("speaker").stringValue = lines[i].speaker;
                    e.FindPropertyRelative("text").stringValue = lines[i].text;
                }

                SerializedProperty choiceList = Prop(so, "Choices");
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

        private static NPCData Npc(string assetName, string id, string displayName, string role, string spriteFolder, string spritePrefix)
        {
            return GetOrCreate<NPCData>($"{NpcDataFolder}/{assetName}.asset", so =>
            {
                Prop(so, "NpcId").stringValue = id;
                Prop(so, "DisplayName").stringValue = displayName;
                Prop(so, "Role").stringValue = role;
                Prop(so, "Portrait").objectReferenceValue = Sprite($"{spritePrefix}_idle_down_0", $"{CharacterSprites}/{spriteFolder}");
            });
        }

        private struct RuleDef { public QuestData quest; public QuestState state; public DialogueData dialogue; public bool marker; }

        private static RuleDef Rule(QuestData quest, QuestState state, DialogueData dialogue, bool marker) =>
            new RuleDef { quest = quest, state = state, dialogue = dialogue, marker = marker };

        // ---------------- Prefab'lar ----------------

        private static void CreateNpcPrefab(string prefabName, string spriteFolder, string spritePrefix, NPCData data,
                                            DialogueData defaultDialogue, Sprite markerSprite, params RuleDef[] rules)
        {
            string path = $"{NpcPrefabFolder}/{prefabName}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

            // Animator controller (Animations/<Klasör>/<Klasör>.controller)
            string folderPath = $"{CharacterSprites}/{spriteFolder}";
            string controllerPath = $"{Root}/Animations/{spriteFolder}/{spriteFolder}.controller";
            if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath) == null)
            {
                CharacterAnimatorBuilder.Build(folderPath);
            }
            RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(controllerPath);

            int npcLayer = LayerMask.NameToLayer("NPC");
            GameObject root = new GameObject(prefabName);
            root.layer = npcLayer;
            if (System.Array.IndexOf(InternalEditorUtility.tags, "NPC") >= 0) root.tag = "NPC";
            BoxCollider2D feet = root.AddComponent<BoxCollider2D>();
            feet.size = new Vector2(0.5f, 0.3f);
            feet.offset = new Vector2(0f, 0.15f);

            GameObject visual = new GameObject("Visual");
            visual.layer = npcLayer;
            visual.transform.SetParent(root.transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = Sprite($"{spritePrefix}_idle_down_0", folderPath);
            renderer.sortingLayerName = "Default";
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;
            Animator animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;

            GameObject area = new GameObject("InteractArea");
            area.layer = LayerMask.NameToLayer("Interactable");
            area.transform.SetParent(root.transform, false);
            BoxCollider2D trigger = area.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1f, 1.2f);
            trigger.offset = new Vector2(0f, 0.5f);

            GameObject markerObject = new GameObject("QuestMarker");
            markerObject.layer = npcLayer;
            markerObject.transform.SetParent(root.transform, false);
            markerObject.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            SpriteRenderer markerRenderer = markerObject.AddComponent<SpriteRenderer>();
            markerRenderer.sprite = markerSprite;
            markerRenderer.sortingLayerName = SortingLayerExists("Overhead") ? "Overhead" : "Default";
            markerRenderer.sortingOrder = 10;

            NPCController npc = root.AddComponent<NPCController>();
            CharacterAnimator characterAnimator = root.AddComponent<CharacterAnimator>();

            SerializedObject npcSo = new SerializedObject(npc);
            npcSo.FindProperty("data").objectReferenceValue = data;
            npcSo.FindProperty("defaultDialogue").objectReferenceValue = defaultDialogue;
            npcSo.FindProperty("questMarker").objectReferenceValue = markerObject;
            SerializedProperty ruleList = npcSo.FindProperty("dialogueRules");
            ruleList.arraySize = rules.Length;
            for (int i = 0; i < rules.Length; i++)
            {
                SerializedProperty e = ruleList.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("quest").objectReferenceValue = rules[i].quest;
                e.FindPropertyRelative("state").enumValueIndex = (int)rules[i].state;
                e.FindPropertyRelative("dialogue").objectReferenceValue = rules[i].dialogue;
                e.FindPropertyRelative("showMarker").boolValue = rules[i].marker;
            }
            npcSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject animSo = new SerializedObject(characterAnimator);
            animSo.FindProperty("animator").objectReferenceValue = animator;
            animSo.FindProperty("spriteRenderer").objectReferenceValue = renderer;
            animSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            Created.Add($"Prefabs/NPC/{prefabName}");
        }

        private static void CreateCampfirePrefab(ItemData wood, ItemData matches)
        {
            GameObject root = new GameObject("Campfire");
            root.layer = LayerMask.NameToLayer("Obstacle");
            BoxCollider2D solid = root.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(0.9f, 0.4f);
            solid.offset = new Vector2(0f, 0.2f);

            GameObject visual = new GameObject("Visual");
            visual.layer = root.layer;
            visual.transform.SetParent(root.transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = Sprite("prop_campfire_unlit", PropFolder);
            renderer.sortingLayerName = "Default";
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;

            GameObject area = new GameObject("InteractArea");
            area.layer = LayerMask.NameToLayer("Interactable");
            area.transform.SetParent(root.transform, false);
            BoxCollider2D trigger = area.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1.4f, 1.2f);
            trigger.offset = new Vector2(0f, 0.4f);

            Campfire campfire = root.AddComponent<Campfire>();
            SerializedObject so = new SerializedObject(campfire);
            so.FindProperty("spriteRenderer").objectReferenceValue = renderer;
            so.FindProperty("unlitSprite").objectReferenceValue = renderer.sprite;
            SerializedProperty frames = so.FindProperty("litFrames");
            frames.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                frames.GetArrayElementAtIndex(i).objectReferenceValue = Sprite($"prop_campfire_lit_{i}", PropFolder);
            }
            SerializedProperty required = so.FindProperty("requiredItems");
            required.arraySize = 2;
            required.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = wood;
            required.GetArrayElementAtIndex(0).FindPropertyRelative("amount").intValue = 5;
            required.GetArrayElementAtIndex(1).FindPropertyRelative("item").objectReferenceValue = matches;
            required.GetArrayElementAtIndex(1).FindPropertyRelative("amount").intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, CampfirePrefabPath);
            Object.DestroyImmediate(root);
        }

        private static void SetupSystemsPrefab(QuestData firstQuest)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SystemsPrefabPath) == null)
            {
                Debug.LogWarning("[Phase5ContentBuilder] _Systems prefab'ı bulunamadı; QuestManager'ı elle ekle.");
                return;
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(SystemsPrefabPath);
            try
            {
                if (contents.GetComponent<QuestManager>() != null) return;
                QuestManager manager = contents.AddComponent<QuestManager>();
                SerializedObject so = new SerializedObject(manager);
                so.FindProperty("startingQuest").objectReferenceValue = firstQuest;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, SystemsPrefabPath);
                Created.Add("_Systems prefab'ına QuestManager eklendi (ilk görev: Ateşi Yak)");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void SetupPlayerPrefab()
        {
            ItemPickup pickup = AssetDatabase.LoadAssetAtPath<ItemPickup>(PickupPrefabPath);
            if (pickup == null || AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null) return;

            GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                PlayerInventory inventory = contents.GetComponent<PlayerInventory>();
                if (inventory == null) return;
                SerializedObject so = new SerializedObject(inventory);
                SerializedProperty prop = so.FindProperty("pickupPrefab");
                if (prop.objectReferenceValue != null) return;
                prop.objectReferenceValue = pickup;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
                Created.Add("Player > Player Inventory > Pickup Prefab = ItemPickup");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ---------------- Genel yardımcılar ----------------

        private static SerializedProperty Prop(SerializedObject so, string propertyName)
        {
            SerializedProperty property = so.FindProperty($"<{propertyName}>k__BackingField");
            if (property == null) Debug.LogError($"[Phase5ContentBuilder] Alan bulunamadı: {propertyName}", so.targetObject);
            return property;
        }

        private static Sprite Sprite(string fileName, string folder)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{folder}/{fileName}.png");
        }

        private static bool SortingLayerExists(string layerName)
        {
            foreach (SortingLayer layer in SortingLayer.layers)
            {
                if (layer.name == layerName) return true;
            }
            return false;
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
