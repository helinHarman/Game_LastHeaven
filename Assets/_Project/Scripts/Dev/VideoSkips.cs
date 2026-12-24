#if UNITY_EDITOR // Bu dosya teslim build'ine GİRMEZ; yalnızca Unity Editor'da derlenir.
using System.Collections;
using System.Collections.Generic;
using LastHaven.AI;
using LastHaven.Building;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Defense;
using LastHaven.Enemies;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.Player;
using LastHaven.Progression;
using LastHaven.Quests;
using LastHaven.ResourceManagement;
using LastHaven.SaveSystem;
using LastHaven.Settlement;
using LastHaven.UI;
using LastHaven.Weapons;
using LastHaven.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastHaven.Dev
{
    /// <summary>
    /// Teslim videosu için atlamalar. Play modunda klavyeden (menü görüntüye girmez) ya da
    /// "LAST HAVEN > Dev > Video" menüsünden çalışır:
    ///   F1 Ateş ve eşya toplama   F2 Kemal Usta ve çit kurma   F3 Ölü Şehir   F4 Orman
    ///   F5 Atölye                 F6 Gece saldırısı            F7 Dalgayı bitir
    ///   F8 Son Savunma            F9 Son dalgayı bitir (Zafer) F11 Üç zombi türünü çağır
    ///   F12 Ölmeme koruması aç/kapat
    ///
    /// F1-F6 ve F8 bir "sahne" açar: ekran kararır, harita yüklenir; görevler, günün saati, yapılar, seviye ve
    /// çanta o sahneye göre kurulur. Aynı tuşa yeniden basınca sahne baştan başlar (tekrar çekim için).
    /// Görev ödülleri verilmez, bu yüzden ekranda üst üste "Görev tamamlandı" yazıları çıkmaz.
    ///
    /// Konum: Play'e basınca kendiliğinden kurulur; sahneye bir şey eklemek gerekmez.
    /// </summary>
    public class VideoSkips : MonoBehaviour
    {
        private const string Town = "SandBox";
        private const string City = "DeadCity";
        private const string Forest = "Forest";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Enemies/";
        private const float SafeHealthRatio = 0.35f;

        /// <summary>Hikâye sırası (QuestData.QuestId).</summary>
        private static readonly string[] QuestOrder =
        {
            "light_the_fire", "meet_survivors", "first_zombie_attack", "strengthen_shelter", "first_defenses",
            "dead_city", "heart_of_the_city", "forest_cabin", "town_under_attack", "final_defense"
        };

        /// <summary>Bir çekim sahnesinin bütün ayarları.</summary>
        private class Shot
        {
            public string title;
            public string scene;
            public Vector2 position;
            public int quest;                       // QuestOrder içindeki aktif görev
            public int[] counts = new int[0];       // Aktif görevin hedef sayaçları
            public int day = 1;
            public bool night;
            public int level = 1, xp, gold;
            public int fenceLevel, buildingLevel;   // Yapılar en az bu seviyede olsun
            public int wavesDefended;
            public string weapon;
            public (string item, int amount)[] bag = new (string, int)[0];
            public (string item, int amount, Vector2 at)[] ground = new (string, int, Vector2)[0];
        }

        private static readonly Shot FireShot = new Shot
        {
            title = "Ateş ve eşya toplama", scene = Town, position = new Vector2(17f, -7.5f),
            quest = 0, level = 1, xp = 60, // Ateş yanınca gelen 50 XP ile 2. seviyeye çıkılır.
            bag = new[] { ("wood", 3) },
            ground = new[] { ("wood", 2, new Vector2(18.2f, -7f)), ("matches", 1, new Vector2(18.4f, -5.6f)) }
        };

        private static readonly Shot BuildShot = new Shot
        {
            title = "Kemal Usta ve çit kurma", scene = Town, position = new Vector2(21.2f, -8.6f),
            quest = 3, counts = new[] { 10, 5 }, level = 3, gold = 150, weapon = "pistol",
            bag = new[] { ("wood", 10), ("metal", 5), ("pistol", 1), ("pistol_ammo", 36) }
        };

        private static readonly Shot CityShot = new Shot
        {
            title = "Ölü Şehir", scene = City, position = new Vector2(-17.5f, 4.5f),
            quest = 5, day = 2, level = 4, gold = 200, weapon = "pistol",
            bag = new[] { ("pistol", 1), ("pistol_ammo", 60), ("axe", 1), ("bandage", 3), ("medkit", 1) }
        };

        private static readonly Shot ForestShot = new Shot
        {
            title = "Orman", scene = Forest, position = new Vector2(20.5f, 5.2f),
            quest = 7, day = 3, level = 4, gold = 250, weapon = "axe",
            bag = new[] { ("axe", 1), ("pistol", 1), ("pistol_ammo", 60), ("bandage", 3), ("medkit", 1) }
        };

        private static readonly Shot WorkshopShot = new Shot
        {
            title = "Atölye", scene = Town, position = new Vector2(20.8f, -6.6f),
            quest = 8, day = 4, level = 5, gold = 600, fenceLevel = 2, buildingLevel = 1, weapon = "pistol",
            bag = new[] { ("pistol", 1), ("pistol_ammo", 60), ("axe", 1), ("bandage", 3), ("medkit", 1) }
        };

        private static readonly Shot NightShot = new Shot
        {
            title = "Gece saldırısı", scene = Town, position = new Vector2(18.5f, -12f),
            quest = 8, counts = new[] { 0, 1 }, day = 4, night = true, level = 6, gold = 200,
            fenceLevel = 2, buildingLevel = 1, wavesDefended = 2, weapon = "pistol",
            bag = new[] { ("pistol", 1), ("pistol_ammo", 96), ("hunting_rifle", 1), ("rifle_ammo", 24), ("axe", 1), ("bandage", 3), ("medkit", 2) }
        };

        private static readonly Shot FinalShot = new Shot
        {
            title = "Son Savunma", scene = Town, position = new Vector2(18.5f, -12f),
            quest = 9, day = 5, night = true, level = 7, gold = 300,
            fenceLevel = 4, buildingLevel = 1, wavesDefended = 3, weapon = "pistol",
            bag = new[] { ("pistol", 1), ("pistol_ammo", 120), ("hunting_rifle", 1), ("rifle_ammo", 36), ("axe", 1), ("bandage", 5), ("medkit", 3) }
        };

        private static VideoSkips instance;

        private bool protectPlayer;
        private Coroutine finishRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (instance != null) return;
            GameObject root = new GameObject("_VideoSkips (Editor)");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<VideoSkips>();
        }

        // ---------------- Tuşlar ve menü ----------------

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.f1Key.wasPressedThisFrame) Run(1);
            else if (keyboard.f2Key.wasPressedThisFrame) Run(2);
            else if (keyboard.f3Key.wasPressedThisFrame) Run(3);
            else if (keyboard.f4Key.wasPressedThisFrame) Run(4);
            else if (keyboard.f5Key.wasPressedThisFrame) Run(5);
            else if (keyboard.f6Key.wasPressedThisFrame) Run(6);
            else if (keyboard.f7Key.wasPressedThisFrame) Run(7);
            else if (keyboard.f8Key.wasPressedThisFrame) Run(8);
            else if (keyboard.f9Key.wasPressedThisFrame) Run(9);
            else if (keyboard.f11Key.wasPressedThisFrame) Run(11);
            else if (keyboard.f12Key.wasPressedThisFrame) Run(12);
        }

        /// <summary>Tuş numarasına göre atlamayı çalıştırır (F1 = 1 ... F12 = 12). Dev menüsü de bunu çağırır.</summary>
        public static void Run(int key)
        {
            if (instance == null) return;
            switch (key)
            {
                case 1: instance.Open(FireShot); break;
                case 2: instance.Open(BuildShot); break;
                case 3: instance.Open(CityShot); break;
                case 4: instance.Open(ForestShot); break;
                case 5: instance.Open(WorkshopShot); break;
                case 6: instance.Open(NightShot); break;
                case 7:
                case 9: instance.FinishWave(); break;
                case 8: instance.Open(FinalShot); break;
                case 11: instance.SummonAllTypes(); break;
                case 12: instance.ToggleProtection(); break;
            }
        }

        // ---------------- Çekim sahnesi açma ----------------

        private void Open(Shot shot)
        {
            GameSession session = GameSession.Instance;
            GameManager gm = GameManager.Instance;
            GameDatabase database = SaveManager.Instance != null ? SaveManager.Instance.Database : null;
            if (session == null || gm == null || database == null || QuestManager.Instance == null || SettlementManager.Instance == null)
            {
                Debug.LogWarning("[VideoSkips] _Systems hazır değil. MainMenu ya da SandBox sahnesinde Play'e bas.");
                return;
            }
            if (gm.CurrentState == GameState.InGameMenu && !session.HasFlag(StoryIntroUI.SeenFlag))
            {
                Debug.LogWarning("[VideoSkips] Önce giriş hikâyesini 'Devam' ile kapat, sonra tuşa bas.");
                return;
            }

            if (finishRoutine != null) StopCoroutine(finishRoutine);
            finishRoutine = null;

            Vector3 position = shot.position;
            if (!session.LoadScene(shot.scene, position, () => SetUpWorld(shot, database), player => SetUpPlayer(shot, database, player), true)) return;
            protectPlayer = true;
            Debug.Log($"[VideoSkips] Sahne: {shot.title}. Ölmeme koruması açık (F12 ile kapanır).");
        }

        /// <summary>Yeni haritanın Start'larından önce: dünya durumu, görevler, stok ve saat.</summary>
        private static void SetUpWorld(Shot shot, GameDatabase database)
        {
            GameSession session = GameSession.Instance;

            // Sandıklar ve yerdeki eşyalar her çekimde dolu olsun; yapılar ve geliştirmeler ilk iki sahne dışında kalsın.
            Dictionary<string, int> numbers = new Dictionary<string, int>();
            if (shot.quest > 3)
            {
                foreach (KeyValuePair<string, int> pair in session.ExportNumbers())
                {
                    if (pair.Key.StartsWith("build:") || pair.Key.StartsWith("upgrade:")) numbers[pair.Key] = pair.Value;
                }
            }
            numbers[WaveDirector.WavesDefendedKey] = shot.wavesDefended;

            List<string> flags = new List<string> { StoryIntroUI.SeenFlag };
            if (shot.quest > 0) flags.Add("signal:campfire_lit");
            session.ImportWorld(flags, numbers);

            foreach (BuildSlot slot in FindObjectsByType<BuildSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (slot.Building == null) continue;
                int wanted = slot.Building.Category == BuildingCategory.Wall ? shot.fenceLevel : shot.buildingLevel;
                string key = "build:" + slot.SlotKey;
                if (wanted > session.GetInt(key, 0)) session.SetInt(key, Mathf.Min(wanted, slot.Building.MaxLevel));
            }
            if (shot.quest > 2)
            {
                // "İlk saldırı" zombileri geride kaldı, yeniden doğmasın.
                foreach (QuestObjectActivator activator in FindObjectsByType<QuestObjectActivator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    session.SetFlag("activator:" + WorldKey.Of(activator));
                }
            }

            QuestManager.Instance.RestoreProgress(BuildQuestProgress(shot, database));

            SettlementStorage storage = SettlementStorage.Instance;
            if (storage != null)
            {
                if (shot.quest == 0) storage.ResetToStartingStock();
                else storage.RestoreStock(new Dictionary<ResourceType, int>
                {
                    { ResourceType.Wood, 50 }, { ResourceType.Metal, 40 }, { ResourceType.Food, 40 },
                    { ResourceType.Water, 30 }, { ResourceType.Medicine, 20 }
                });
            }

            // Gündüz sahneleri sabah başlar; geceye yaklaşık bir buçuk dakika kalır.
            SettlementManager settlement = SettlementManager.Instance;
            settlement.RestoreState(shot.day, settlement.DayLength * 0.15f, 80, shot.quest == 0 ? 0 : 4);
        }

        private static List<QuestProgress> BuildQuestProgress(Shot shot, GameDatabase database)
        {
            List<QuestProgress> result = new List<QuestProgress>();
            for (int i = 0; i <= shot.quest; i++)
            {
                QuestData quest = database.FindQuest(QuestOrder[i]);
                if (quest == null)
                {
                    Debug.LogError($"[VideoSkips] '{QuestOrder[i]}' görevi GameDatabase'de yok. 'Dev > Kayıt Veritabanını Yenile' çalıştır.");
                    continue;
                }
                QuestProgress progress = new QuestProgress(quest, i);
                bool done = i < shot.quest;
                for (int c = 0; c < progress.Counts.Length; c++)
                {
                    if (done) progress.Counts[c] = quest.Objectives[c].requiredAmount;
                    else if (c < shot.counts.Length) progress.Counts[c] = shot.counts[c];
                }
                if (done) progress.State = QuestState.Completed;
                else if (quest.NeedsTurnIn && progress.AllObjectivesComplete) progress.State = QuestState.ReadyToTurnIn;
                result.Add(progress);
            }
            return result;
        }

        /// <summary>Yeni haritanın Start'larından sonra, ekran hâlâ karanlıkken: oyuncu ve gece.</summary>
        private static void SetUpPlayer(Shot shot, GameDatabase database, GameObject player)
        {
            if (player == null)
            {
                Debug.LogError($"[VideoSkips] '{shot.scene}' sahnesinde oyuncu yok.");
                return;
            }

            PlayerProgression progression = player.GetComponent<PlayerProgression>();
            if (progression != null) progression.Restore(shot.level, shot.xp, shot.gold);

            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory != null)
            {
                foreach ((string item, int amount) in shot.bag)
                {
                    ItemData data = FindItem(database, item);
                    if (data != null) inventory.Inventory.TryAdd(data, amount);
                }
                foreach ((string item, int amount, Vector2 at) in shot.ground)
                {
                    ItemData data = FindItem(database, item);
                    if (data != null) ItemPickup.Spawn(inventory.PickupPrefab, data, amount, at);
                }
            }

            WeaponController weapons = player.GetComponent<WeaponController>();
            WeaponData weapon = shot.weapon != null ? database.FindWeapon(shot.weapon) : null;
            if (weapons != null && weapon != null) weapons.Equip(weapon);

            Health health = player.GetComponent<Health>();
            if (health != null) health.SetCurrent(health.Max);

            GameEvents.RaiseQuestSignal("arrived_" + shot.scene);
            if (shot.night) SettlementManager.Instance.SkipToNight(); // Dalgayı WaveDirector başlatır.
        }

        private static ItemData FindItem(GameDatabase database, string id)
        {
            ItemData data = database.FindItem(id);
            if (data == null) Debug.LogWarning($"[VideoSkips] '{id}' eşyası GameDatabase'de yok.");
            return data;
        }

        // ---------------- Dalgayı bitirme ----------------

        private void FinishWave()
        {
            WaveDirector waves = WaveDirector.Instance;
            if (waves == null || !waves.IsWaveActive)
            {
                Debug.LogWarning("[VideoSkips] Şu an dalga yok. Önce F6 (gece saldırısı) ya da F8 (Son Savunma).");
                return;
            }
            if (waves.IsFinalWave)
            {
                // 26 zombinin hepsinin doğmasını beklemeden: ekrandakiler ölür, şafak söker, kalanlar kaçar.
                waves.DebugKillRemaining();
                SettlementManager settlement = SettlementManager.Instance;
                settlement.RestoreState(settlement.Day + 1, settlement.DayLength * 0.04f, settlement.Morale, settlement.Residents);
                return;
            }
            if (finishRoutine != null) StopCoroutine(finishRoutine);
            finishRoutine = StartCoroutine(KillUntilWaveEnds());
        }

        private IEnumerator KillUntilWaveEnds()
        {
            while (WaveDirector.Instance != null && WaveDirector.Instance.IsWaveActive)
            {
                WaveDirector.Instance.DebugKillRemaining();
                yield return new WaitForSeconds(0.4f);
            }
            finishRoutine = null;
        }

        // ---------------- Zombiler ve koruma ----------------

        /// <summary>Normal, Hızlı ve Tükürücü zombiyi oyuncunun sağında yan yana doğurur.</summary>
        private void SummonAllTypes()
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null || GameManager.Instance == null || !GameManager.Instance.IsPlaying) return;
            Summon("Zombie_Normal", player, new Vector2(4.5f, 0f));
            Summon("Zombie_Fast", player, new Vector2(5.5f, 2f));
            Summon("Zombie_Spitter", player, new Vector2(5.5f, -2f));
        }

        private static void Summon(string prefabName, GameObject player, Vector2 offset)
        {
            ZombieController prefab = AssetDatabase.LoadAssetAtPath<ZombieController>(PrefabFolder + prefabName + ".prefab");
            if (prefab == null)
            {
                Debug.LogWarning($"[VideoSkips] {prefabName}.prefab bulunamadı.");
                return;
            }
            Vector2 point = (Vector2)player.transform.position + offset;
            PathfindingGrid grid = PathfindingGrid.Instance;
            if (grid != null && grid.TryGetFreePointNear(point, 4, out Vector2 free)) point = free;
            Instantiate(prefab, point, Quaternion.identity);
        }

        private void ToggleProtection()
        {
            protectPlayer = !protectPlayer;
            Debug.Log($"[VideoSkips] Ölmeme koruması {(protectPlayer ? "açık" : "kapalı")}.");
        }

        /// <summary>Koruma açıkken oyuncu hasar alır ve can çubuğu düşer, ama can %35'in altına inmez.</summary>
        private void LateUpdate()
        {
            if (!protectPlayer) return;
            GameObject player = GameObject.FindWithTag("Player");
            Health health = player != null ? player.GetComponent<Health>() : null;
            if (health == null || health.IsDead) return;
            float floor = health.Max * SafeHealthRatio;
            if (health.Current < floor) health.SetCurrent(floor);
        }
    }
}
#endif
