using System.Collections.Generic;
using System.IO;
using LastHaven.Defense;
using LastHaven.Dialogue;
using LastHaven.Enemies;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.NPC;
using LastHaven.Progression;
using LastHaven.Quests;
using LastHaven.ResourceManagement;
using LastHaven.Settlement;
using LastHaven.UI;
using LastHaven.Weapons;
using LastHaven.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Phase 8 içeriğini üretir:
    /// - Yeni eşya/silahlar: Balta, Av Tüfeği, Tüfek Fişeği.
    /// - Karakter geliştirmeleri (ScriptableObjects/Upgrades): Can, Dayanıklılık, Hız, Saldırı Gücü.
    /// - Player prefab'ına PlayerUpgrades; zombi prefab'larının görüşüne Building katmanı (duvar arkasını görmesinler).
    /// - Prefabs/Environment/Workshop (Atölye) + Görev 9 "Kasabaya Saldırı" + Tamirci konuşması.
    /// - AÇIK sahneye (SandBox): WaveDefense (WaveDirector + 3 giriş noktası), Atölye, gün/gece ışığı, Atölye penceresi.
    /// Var olan dosyalara dokunmaz; tekrar çalıştırmak güvenlidir.
    /// Kullanım: LAST HAVEN > Create Phase 8 Content (SandBox sahnesi açıkken)
    /// </summary>
    public static class Phase8ContentBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ItemFolder = Root + "/ScriptableObjects/Items";
        private const string WeaponFolder = Root + "/ScriptableObjects/Weapons";
        private const string UpgradeFolder = Root + "/ScriptableObjects/Upgrades";
        private const string QuestFolder = Root + "/ScriptableObjects/Quests";
        private const string DialogueFolder = Root + "/ScriptableObjects/Dialogues";
        private const string IconFolder = Root + "/Sprites/Placeholders/Items";
        private const string PropFolder = Root + "/Sprites/Placeholders/Props";
        private const string WorkshopPrefabPath = Root + "/Prefabs/Environment/Workshop.prefab";
        private const string PlayerPrefabPath = Root + "/Prefabs/Characters/Player.prefab";
        private const string MechanicPrefabPath = Root + "/Prefabs/NPC/NPC_Mechanic.prefab";
        private const string ZombieNormalPath = Root + "/Prefabs/Enemies/Zombie_Normal.prefab";
        private const string ZombieFastPath = Root + "/Prefabs/Enemies/Zombie_Fast.prefab";

        private static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.09f, 0.95f);
        private static readonly Color RowColor = new Color(0.14f, 0.15f, 0.16f, 0.95f);
        private static readonly Color ButtonColor = new Color(0.45f, 0.32f, 0.14f, 1f);
        private static readonly Color CloseColor = new Color(0.24f, 0.25f, 0.26f, 0.97f);
        private static readonly Color TextColor = new Color(0.92f, 0.9f, 0.85f, 1f);
        private static readonly Color TitleColor = new Color(1f, 0.8f, 0.4f, 1f);
        private static readonly Color MutedText = new Color(0.7f, 0.68f, 0.62f, 1f);

        private static readonly List<string> Created = new List<string>();

        [MenuItem("LAST HAVEN/Create Phase 8 Content")]
        private static void Build()
        {
            QuestData q8 = AssetDatabase.LoadAssetAtPath<QuestData>(QuestFolder + "/Quest_08_ForestCabin.asset");
            ItemData pistolItem = Item("Item_Pistol");
            if (q8 == null || pistolItem == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Quest_08 veya Item_Pistol bulunamadı. Önce 'Create Phase 7 Content' çalıştır.", "Tamam");
                return;
            }
            if (Icon("icon_axe") == null || AssetDatabase.LoadAssetAtPath<Sprite>(PropFolder + "/prop_workbench.png") == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Phase 8 sprite'ları bulunamadı (Sprites/Placeholders/Items ve Props).", "Tamam");
                return;
            }
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "TextMeshPro dosyaları eksik: Window > TextMeshPro > Import TMP Essential Resources", "Tamam");
                return;
            }

            Created.Clear();
            foreach (string folder in new[] { ItemFolder, WeaponFolder, UpgradeFolder, QuestFolder, DialogueFolder, Root + "/Prefabs/Environment" })
            {
                EnsureFolder(folder);
            }

            // ---- Silahlar ve eşyalar ----
            WeaponData pistol = pistolItem.Weapon;
            WeaponData axe = GetOrCreate<WeaponData>(WeaponFolder + "/Weapon_Axe.asset", so =>
            {
                P(so, "WeaponId").stringValue = "axe";
                P(so, "DisplayName").stringValue = "Balta";
                P(so, "Icon").objectReferenceValue = Icon("icon_axe");
                P(so, "Type").enumValueIndex = (int)WeaponType.Melee;
                P(so, "Damage").floatValue = 40f;
                P(so, "AttackCooldown").floatValue = 0.6f;
                P(so, "KnockbackForce").floatValue = 5f;
                P(so, "MeleeRange").floatValue = 1.3f;
                P(so, "MeleeWindup").floatValue = 0.12f;
            });
            ItemData rifleAmmo = GetOrCreate<ItemData>(ItemFolder + "/Item_RifleAmmo.asset", so =>
                FillItem(so, "rifle_ammo", "Tüfek Fişeği", "Av tüfeği fişeği. Şarjör değiştirirken (R) buradan alınır.",
                         "icon_rifle_ammo", ItemCategory.Ammo, 60, null, ResourceType.Ammunition, 1));
            WeaponData rifle = GetOrCreate<WeaponData>(WeaponFolder + "/Weapon_HuntingRifle.asset", so =>
            {
                P(so, "WeaponId").stringValue = "hunting_rifle";
                P(so, "DisplayName").stringValue = "Av Tüfeği";
                P(so, "Icon").objectReferenceValue = Icon("icon_hunting_rifle");
                P(so, "Type").enumValueIndex = (int)WeaponType.Ranged;
                P(so, "Damage").floatValue = 70f;
                P(so, "AttackCooldown").floatValue = 1f;
                P(so, "KnockbackForce").floatValue = 7f;
                P(so, "ProjectilePrefab").objectReferenceValue = pistol != null ? pistol.ProjectilePrefab : null;
                P(so, "ProjectileSpeed").floatValue = 22f;
                P(so, "Range").floatValue = 14f;
                P(so, "AmmoItem").objectReferenceValue = rifleAmmo;
                P(so, "MagazineSize").intValue = 2;
                P(so, "ReloadTime").floatValue = 1.8f;
                P(so, "SpreadAngle").floatValue = 1f;
                P(so, "Automatic").boolValue = false;
                if (pistol != null)
                {
                    P(so, "AttackSound").objectReferenceValue = pistol.AttackSound;
                    P(so, "ReloadSound").objectReferenceValue = pistol.ReloadSound;
                    P(so, "EmptySound").objectReferenceValue = pistol.EmptySound;
                }
            });
            ItemData axeItem = GetOrCreate<ItemData>(ItemFolder + "/Item_Axe.asset", so =>
                FillItem(so, "axe", "Balta", "Ağır yakın dövüş silahı. Demir borudan daha sert vurur. Q ile seçilir.",
                         "icon_axe", ItemCategory.Weapon, 1, axe, ResourceType.None, 0));
            ItemData rifleItem = GetOrCreate<ItemData>(ItemFolder + "/Item_HuntingRifle.asset", so =>
                FillItem(so, "hunting_rifle", "Av Tüfeği", "Çok güçlü ama yavaş, 2 fişeklik tüfek. Tüfek Fişeği kullanır. Q ile seçilir.",
                         "icon_hunting_rifle", ItemCategory.Weapon, 1, rifle, ResourceType.None, 0));
            if (pistol == null) Created.Add("UYARI: Item_Pistol'ün silahı yok; Av Tüfeği'nin Projectile Prefab alanını elle doldur.");

            // ---- Geliştirmeler ----
            List<UpgradeData> upgrades = new List<UpgradeData>
            {
                Upgrade("Upgrade_Health", "max_health", "Sağlık", "Azami canı artırır.", UpgradeStat.MaxHealth,
                    Lvl(40, 1, 20f), Lvl(80, 2, 45f), Lvl(140, 3, 75f), Lvl(220, 5, 110f)),
                Upgrade("Upgrade_Stamina", "max_stamina", "Dayanıklılık", "Daha uzun koşabilirsin.", UpgradeStat.MaxStamina,
                    Lvl(30, 1, 20f), Lvl(70, 3, 45f), Lvl(130, 5, 75f)),
                Upgrade("Upgrade_Speed", "move_speed", "Hız", "Yürüme ve koşma hızı.", UpgradeStat.MoveSpeed,
                    Lvl(50, 2, 0.05f), Lvl(110, 4, 0.1f), Lvl(200, 6, 0.15f)),
                Upgrade("Upgrade_Damage", "attack_damage", "Saldırı Gücü", "Bütün silahların hasarı.", UpgradeStat.AttackDamage,
                    Lvl(60, 2, 0.1f), Lvl(120, 3, 0.2f), Lvl(200, 5, 0.3f), Lvl(300, 7, 0.45f))
            };

            // ---- Atölye ----
            CreateWorkshopPrefab(new[]
            {
                Offer(Item("Item_PistolAmmo"), 12, 30, 1),
                Offer(Item("Item_Bandage"), 2, 25, 1),
                Offer(Item("Item_CannedFood"), 2, 20, 1),
                Offer(axeItem, 1, 120, 3),
                Offer(rifleItem, 1, 260, 4),
                Offer(rifleAmmo, 6, 40, 4)
            });

            // ---- Görev 9 ----
            QuestData q9 = GetOrCreate<QuestData>(QuestFolder + "/Quest_09_TownUnderAttack.asset", so =>
            {
                P(so, "QuestId").stringValue = "town_under_attack";
                P(so, "Title").stringValue = "Kasabaya Saldırı";
                P(so, "Description").stringValue = "Kasaba büyüdükçe zombiler geceleri saldırıyor. Bir gece dalgasını püskürt ve Atölye'den bir geliştirme al.";
                P(so, "Chapter").intValue = 3;
                P(so, "IsMainQuest").boolValue = true;
                P(so, "TurnInNpcId").stringValue = "";
                P(so, "XpReward").intValue = 250;
                P(so, "GoldReward").intValue = 80;
                P(so, "NextQuest").objectReferenceValue = null;
                P(so, "StartNextAutomatically").boolValue = true;
                SerializedProperty list = P(so, "Objectives");
                list.arraySize = 2;
                FillSignal(list.GetArrayElementAtIndex(0), "Gece dalgasını püskürt", WaveDirector.DefendedSignal);
                FillSignal(list.GetArrayElementAtIndex(1), "Atölye'den bir şey satın al", PlayerUpgrades.PurchaseSignal);
                SerializedProperty rewards = P(so, "ItemRewards");
                ItemData medicine = Item("Item_Medicine");
                rewards.arraySize = medicine != null ? 1 : 0;
                if (medicine != null)
                {
                    rewards.GetArrayElementAtIndex(0).FindPropertyRelative("item").objectReferenceValue = medicine;
                    rewards.GetArrayElementAtIndex(0).FindPropertyRelative("amount").intValue = 2;
                }
            });
            LinkQuest(q8, q9);

            DialogueData mechDefense = GetOrCreate<DialogueData>(DialogueFolder + "/DLG_Mechanic_Defense.asset", so =>
            {
                string[,] lines =
                {
                    { "", "Kasaba büyüdükçe dikkat çekiyoruz. Geceleri zombiler sürüyle geliyor." },
                    { "", "Duvarları sağlam tut. Kapalı bir duvar halkası onları yavaşlatır ama duvarı kırmaya çalışırlar." },
                    { "", "Ateşin yanına bir Atölye kurdum. Kazandığın altınla kendini ve silahlarını geliştirebilirsin." },
                    { "Sen", "Bu gece hazır olacağım." }
                };
                SerializedProperty lineList = P(so, "Lines");
                lineList.arraySize = lines.GetLength(0);
                for (int i = 0; i < lines.GetLength(0); i++)
                {
                    lineList.GetArrayElementAtIndex(i).FindPropertyRelative("speaker").stringValue = lines[i, 0];
                    lineList.GetArrayElementAtIndex(i).FindPropertyRelative("text").stringValue = lines[i, 1];
                }
                P(so, "Choices").arraySize = 0;
            });
            AddMechanicRule(q9, mechDefense);

            // ---- Prefab'lar ----
            SetupPlayerPrefab(upgrades);
            AddBuildingToZombieVision(ZombieNormalPath);
            AddBuildingToZombieVision(ZombieFastPath);

            // ---- Açık sahne ----
            SetupSettlementScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string message = Created.Count > 0
                ? "Oluşturulanlar / güncellenenler:\n- " + string.Join("\n- ", Created)
                : "Her şey zaten vardı, hiçbir dosya değişmedi.";
            Debug.Log("[Phase8ContentBuilder] " + message.Replace("\n", " "));
            EditorUtility.DisplayDialog("LAST HAVEN", message, "Tamam");
        }

        // ---------------- Test kısayolları ----------------

        [MenuItem("LAST HAVEN/Dev/Geceyi Şimdi Başlat (Play Mode)")]
        private static void DevNight()
        {
            if (!Application.isPlaying || SettlementManager.Instance == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play'e bas (SandBox sahnesinde).", "Tamam");
                return;
            }
            SettlementManager.Instance.SkipToNight();
            Debug.Log("[Phase8ContentBuilder] TEST: Gece başlatıldı.");
        }

        [MenuItem("LAST HAVEN/Dev/+300 Altın ve +1 Seviye (Play Mode)")]
        private static void DevGold()
        {
            GameObject player = Application.isPlaying ? GameObject.FindWithTag("Player") : null;
            PlayerProgression progression = player != null ? player.GetComponent<PlayerProgression>() : null;
            if (progression == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play'e bas.", "Tamam");
                return;
            }
            progression.AddGold(300);
            progression.AddXp(progression.XpToNextLevel);
            Debug.Log($"[Phase8ContentBuilder] TEST: Altın {progression.Gold}, seviye {progression.Level}.");
        }

        // ---------------- Eşya / geliştirme yardımcıları ----------------

        private static void FillItem(SerializedObject so, string id, string name, string description, string icon,
                                     ItemCategory category, int maxStack, WeaponData weapon, ResourceType resource, int resourceValue)
        {
            P(so, "ItemId").stringValue = id;
            P(so, "DisplayName").stringValue = name;
            P(so, "Description").stringValue = description;
            P(so, "Icon").objectReferenceValue = Icon(icon);
            P(so, "Category").enumValueIndex = (int)category;
            P(so, "MaxStack").intValue = maxStack;
            P(so, "Weapon").objectReferenceValue = weapon;
            P(so, "ResourceType").enumValueIndex = (int)resource;
            P(so, "ResourceValue").intValue = resourceValue;
        }

        private struct LevelDef { public int cost, level; public float bonus; }

        private static LevelDef Lvl(int cost, int level, float bonus) => new LevelDef { cost = cost, level = level, bonus = bonus };

        private static UpgradeData Upgrade(string asset, string id, string name, string description, UpgradeStat stat, params LevelDef[] levels)
        {
            return GetOrCreate<UpgradeData>($"{UpgradeFolder}/{asset}.asset", so =>
            {
                P(so, "UpgradeId").stringValue = id;
                P(so, "DisplayName").stringValue = name;
                P(so, "Description").stringValue = description;
                P(so, "Stat").enumValueIndex = (int)stat;
                SerializedProperty list = P(so, "Levels");
                list.arraySize = levels.Length;
                for (int i = 0; i < levels.Length; i++)
                {
                    SerializedProperty e = list.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("goldCost").intValue = levels[i].cost;
                    e.FindPropertyRelative("requiredPlayerLevel").intValue = levels[i].level;
                    e.FindPropertyRelative("totalBonus").floatValue = levels[i].bonus;
                }
            });
        }

        private struct OfferDef { public ItemData item; public int amount, price, level; }

        private static OfferDef Offer(ItemData item, int amount, int price, int level) =>
            new OfferDef { item = item, amount = amount, price = price, level = level };

        private static void CreateWorkshopPrefab(OfferDef[] offers)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(WorkshopPrefabPath) != null) return;

            int obstacle = LayerMask.NameToLayer("Obstacle");
            GameObject root = new GameObject("Workshop");
            root.layer = obstacle;
            BoxCollider2D solid = root.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(1.3f, 0.4f);
            solid.offset = new Vector2(0f, 0.2f);

            GameObject visual = new GameObject("Visual");
            visual.layer = obstacle;
            visual.transform.SetParent(root.transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PropFolder + "/prop_workbench.png");
            renderer.sortingLayerName = "Default";
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;

            GameObject area = new GameObject("InteractArea");
            area.layer = LayerMask.NameToLayer("Interactable");
            area.transform.SetParent(root.transform, false);
            BoxCollider2D trigger = area.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1.8f, 1.3f);
            trigger.offset = new Vector2(0f, 0.45f);

            UpgradeStation station = root.AddComponent<UpgradeStation>();
            SerializedObject so = new SerializedObject(station);
            SerializedProperty list = so.FindProperty("offers");
            list.arraySize = 0;
            foreach (OfferDef offer in offers)
            {
                if (offer.item == null) continue;
                list.arraySize++;
                SerializedProperty e = list.GetArrayElementAtIndex(list.arraySize - 1);
                e.FindPropertyRelative("item").objectReferenceValue = offer.item;
                e.FindPropertyRelative("amount").intValue = offer.amount;
                e.FindPropertyRelative("price").intValue = offer.price;
                e.FindPropertyRelative("requiredPlayerLevel").intValue = offer.level;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, WorkshopPrefabPath);
            Object.DestroyImmediate(root);
            Created.Add("Prefabs/Environment/Workshop (Atölye)");
        }

        // ---------------- Görev yardımcıları ----------------

        private static void FillSignal(SerializedProperty e, string description, string signal)
        {
            e.FindPropertyRelative("type").enumValueIndex = (int)QuestObjectiveType.Signal;
            e.FindPropertyRelative("description").stringValue = description;
            e.FindPropertyRelative("item").objectReferenceValue = null;
            e.FindPropertyRelative("enemy").objectReferenceValue = null;
            e.FindPropertyRelative("targetId").stringValue = signal;
            e.FindPropertyRelative("requiredAmount").intValue = 1;
            e.FindPropertyRelative("consumeOnTurnIn").boolValue = false;
        }

        private static void LinkQuest(QuestData from, QuestData to)
        {
            SerializedObject so = new SerializedObject(from);
            SerializedProperty next = P(so, "NextQuest");
            if (next.objectReferenceValue != null) return;
            next.objectReferenceValue = to;
            P(so, "StartNextAutomatically").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(from);
            Created.Add($"{from.name} > Next Quest = {to.name}");
        }

        private static void AddMechanicRule(QuestData quest, DialogueData dialogue)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(MechanicPrefabPath) == null) return;
            GameObject contents = PrefabUtility.LoadPrefabContents(MechanicPrefabPath);
            try
            {
                NPCController npc = contents.GetComponent<NPCController>();
                if (npc == null) return;
                SerializedObject so = new SerializedObject(npc);
                SerializedProperty rules = so.FindProperty("dialogueRules");
                for (int i = 0; i < rules.arraySize; i++)
                {
                    if (rules.GetArrayElementAtIndex(i).FindPropertyRelative("quest").objectReferenceValue == quest) return;
                }
                rules.InsertArrayElementAtIndex(0);
                SerializedProperty e = rules.GetArrayElementAtIndex(0);
                e.FindPropertyRelative("quest").objectReferenceValue = quest;
                e.FindPropertyRelative("state").enumValueIndex = (int)QuestState.Active;
                e.FindPropertyRelative("dialogue").objectReferenceValue = dialogue;
                e.FindPropertyRelative("showMarker").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, MechanicPrefabPath);
                Created.Add("NPC_Mechanic: Görev 9 konuşması eklendi");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ---------------- Prefab ayarları ----------------

        private static void SetupPlayerPrefab(List<UpgradeData> upgrades)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                Created.Add("UYARI: Player prefab'ı bulunamadı; PlayerUpgrades'i oyuncuya elle ekle.");
                return;
            }
            GameObject contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                if (contents.GetComponent<PlayerUpgrades>() != null) return;
                PlayerUpgrades component = contents.AddComponent<PlayerUpgrades>();
                SerializedObject so = new SerializedObject(component);
                SerializedProperty list = so.FindProperty("upgrades");
                list.arraySize = upgrades.Count;
                for (int i = 0; i < upgrades.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = upgrades[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
                Created.Add("Player prefab: PlayerUpgrades eklendi (4 geliştirme)");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void AddBuildingToZombieVision(string prefabPath)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return;
            int bit = 1 << LayerMask.NameToLayer("Building");
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                EnemyVision vision = contents.GetComponent<EnemyVision>();
                if (vision == null) return;
                SerializedObject so = new SerializedObject(vision);
                SerializedProperty mask = so.FindProperty("obstacleMask");
                if ((mask.intValue & bit) != 0) return;
                mask.intValue |= bit;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                Created.Add($"{Path.GetFileNameWithoutExtension(prefabPath)}: duvarlar artık görüşü kapatıyor");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ---------------- Sığınak sahnesi ----------------

        private static void SetupSettlementScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != Phase7ContentBuilder.SettlementSceneName)
            {
                Created.Add($"UYARI: Açık sahne '{scene.name}', SandBox değil. Dalga sistemi, Atölye ve ışık eklenmedi; SandBox'ı açıp aracı tekrar çalıştır.");
                return;
            }

            bool changed = false;
            Campfire campfire = Object.FindAnyObjectByType<Campfire>();
            MapLayers layers = MapLayers.Find(scene);
            Vector3 center = campfire != null ? campfire.transform.position : Vector3.zero;

            // Dalga sistemi
            if (Object.FindAnyObjectByType<WaveDirector>() == null && layers.ground != null)
            {
                layers.ground.CompressBounds();
                BoundsInt b = layers.ground.cellBounds;
                int cx = (b.xMin + b.xMax) / 2, cy = (b.yMin + b.yMax) / 2;

                GameObject root = new GameObject("WaveDefense");
                SceneManager.MoveGameObjectToScene(root, scene);
                WaveDirector director = root.AddComponent<WaveDirector>();

                GameObject targetObject = new GameObject("WaveTarget");
                targetObject.transform.SetParent(root.transform, false);
                targetObject.transform.position = center;

                Vector3Int[] starts =
                {
                    new Vector3Int(b.xMax - 2, cy, 0),              // Doğu
                    new Vector3Int(cx, b.yMin + 1, 0),              // Güney
                    new Vector3Int(b.xMax - 3, b.yMin + 2, 0)       // Güneydoğu
                };
                string[] names = { "WaveSpawn_East", "WaveSpawn_South", "WaveSpawn_SouthEast" };
                SerializedObject so = new SerializedObject(director);
                SerializedProperty points = so.FindProperty("spawnPoints");
                points.arraySize = starts.Length;
                for (int i = 0; i < starts.Length; i++)
                {
                    GameObject p = new GameObject(names[i]);
                    p.transform.SetParent(root.transform, false);
                    p.transform.position = layers.ground.GetCellCenterWorld(layers.FindFreeCell(starts[i]));
                    points.GetArrayElementAtIndex(i).objectReferenceValue = p.AddComponent<WaveSpawnPoint>();
                }
                so.FindProperty("normalPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ZombieController>(ZombieNormalPath);
                so.FindProperty("fastPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ZombieController>(ZombieFastPath);
                so.FindProperty("targetPoint").objectReferenceValue = targetObject.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
                Created.Add("Sahne: WaveDefense (dalga yöneticisi + doğu, güney, güneydoğu giriş noktaları)");
                changed = true;
            }

            // Atölye
            if (Object.FindAnyObjectByType<UpgradeStation>() == null)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorkshopPrefabPath);
                if (prefab != null)
                {
                    GameObject workshop = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    Vector3 position = center + new Vector3(3f, -1.5f, 0f);
                    if (layers.ground != null) position = layers.ground.GetCellCenterWorld(layers.FindFreeCell(layers.ground.WorldToCell(position)));
                    workshop.transform.position = position;
                    Created.Add("Sahne: Atölye kamp ateşinin sağ altına kondu");
                    changed = true;
                }
            }

            // Gün / gece ışığı
            Light2D globalLight = null;
            foreach (Light2D light in Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (light.gameObject.scene == scene && light.lightType == Light2D.LightType.Global) globalLight = light;
            }
            if (globalLight != null && globalLight.GetComponent<DayNightLighting>() == null)
            {
                globalLight.gameObject.AddComponent<DayNightLighting>();
                Created.Add("Sahne: Global Light 2D'ye gün/gece ışığı eklendi");
                changed = true;
            }

            // Atölye penceresi
            if (Object.FindAnyObjectByType<UpgradeShopUI>() == null)
            {
                InventoryUI inventoryUI = Object.FindAnyObjectByType<InventoryUI>();
                if (inventoryUI != null)
                {
                    CreateShopPanel(inventoryUI.gameObject);
                    Created.Add("Sahne: GameplayUI'a Atölye penceresi eklendi");
                    changed = true;
                }
                else
                {
                    Created.Add("UYARI: GameplayUI (InventoryUI) bulunamadı; Atölye penceresi eklenmedi.");
                }
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                Created.Add("SandBox sahnesini kaydet (Ctrl+S).");
            }
        }

        private static void CreateShopPanel(GameObject canvasObject)
        {
            RectTransform canvasRect = (RectTransform)canvasObject.transform;
            GameObject panelObject = CreateImage("UpgradeShopPanel", canvasRect, PanelColor, true);
            RectTransform panel = Place(panelObject, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 860f));

            TMP_Text title = CreateText("TitleText", panel, "Atölye", 36, TextAlignmentOptions.Left);
            title.color = TitleColor;
            Place(title.gameObject, new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(420f, 46f));

            TMP_Text gold = CreateText("GoldText", panel, "Altın: 0", 26, TextAlignmentOptions.Right);
            gold.color = TitleColor;
            Place(gold.gameObject, new Vector2(1f, 1f), new Vector2(-24f, -22f), new Vector2(420f, 40f));

            GameObject contentObject = new GameObject("Content", typeof(RectTransform));
            contentObject.layer = LayerMask.NameToLayer("UI");
            contentObject.transform.SetParent(panel, false);
            RectTransform content = (RectTransform)contentObject.transform;
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = new Vector2(0f, -78f);
            content.sizeDelta = new Vector2(-48f, 680f);

            GameObject rowObject = CreateImage("RowTemplate", content, RowColor, false);
            RectTransform row = (RectTransform)rowObject.transform;
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = Vector2.zero;
            row.sizeDelta = new Vector2(0f, 56f);

            TMP_Text name = CreateText("NameText", row, "Ad", 24, TextAlignmentOptions.Left);
            Place(name.gameObject, new Vector2(0f, 1f), new Vector2(14f, -2f), new Vector2(560f, 30f));
            TMP_Text info = CreateText("InfoText", row, "Açıklama", 17, TextAlignmentOptions.Left);
            info.color = MutedText;
            Place(info.gameObject, new Vector2(0f, 1f), new Vector2(14f, -30f), new Vector2(640f, 24f));

            GameObject buttonObject = CreateImage("BuyButton", row, ButtonColor, true);
            Place(buttonObject, new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(150f, 44f));
            Button buy = buttonObject.AddComponent<Button>();
            buy.targetGraphic = buttonObject.GetComponent<Image>();
            TMP_Text buyLabel = CreateText("Label", (RectTransform)buttonObject.transform, "Al", 21, TextAlignmentOptions.Center);
            Stretch(buyLabel.rectTransform, 4f);

            TMP_Text message = CreateText("MessageText", panel, "", 22, TextAlignmentOptions.Left);
            Place(message.gameObject, new Vector2(0f, 0f), new Vector2(24f, 30f), new Vector2(680f, 40f));

            GameObject closeObject = CreateImage("CloseButton", panel, CloseColor, true);
            Place(closeObject, new Vector2(1f, 0f), new Vector2(-24f, 20f), new Vector2(130f, 52f));
            Button close = closeObject.AddComponent<Button>();
            close.targetGraphic = closeObject.GetComponent<Image>();
            TMP_Text closeLabel = CreateText("Label", (RectTransform)closeObject.transform, "Kapat", 24, TextAlignmentOptions.Center);
            Stretch(closeLabel.rectTransform, 4f);

            UpgradeShopUI component = canvasObject.AddComponent<UpgradeShopUI>();
            SerializedObject so = new SerializedObject(component);
            so.FindProperty("panel").objectReferenceValue = panelObject;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("goldText").objectReferenceValue = gold;
            so.FindProperty("messageText").objectReferenceValue = message;
            so.FindProperty("content").objectReferenceValue = content;
            so.FindProperty("rowTemplate").objectReferenceValue = row;
            so.FindProperty("rowHeight").floatValue = 60f;
            so.FindProperty("closeButton").objectReferenceValue = close;
            so.ApplyModifiedPropertiesWithoutUndo();

            rowObject.SetActive(false);
            panelObject.SetActive(false);
        }

        // ---------------- UI yardımcıları ----------------

        private static GameObject CreateImage(string name, Transform parent, Color color, bool raycast)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return go;
        }

        private static TMP_Text CreateText(string name, RectTransform parent, string text, float size, TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = TextColor;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Place(GameObject go, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        // ---------------- Genel yardımcılar ----------------

        private static ItemData Item(string assetName) => AssetDatabase.LoadAssetAtPath<ItemData>($"{ItemFolder}/{assetName}.asset");

        private static Sprite Icon(string fileName) => AssetDatabase.LoadAssetAtPath<Sprite>($"{IconFolder}/{fileName}.png");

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

        private static SerializedProperty P(SerializedObject so, string propertyName)
        {
            SerializedProperty property = so.FindProperty($"<{propertyName}>k__BackingField");
            if (property == null) Debug.LogError($"[Phase8ContentBuilder] Alan bulunamadı: {propertyName}", so.targetObject);
            return property;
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
