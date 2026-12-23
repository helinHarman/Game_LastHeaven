using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Defense;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.Player;
using LastHaven.Progression;
using LastHaven.Quests;
using LastHaven.ResourceManagement;
using LastHaven.Settlement;
using LastHaven.Weapons;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastHaven.SaveSystem
{
    /// <summary>
    /// Kayıt ve yükleme (tek kayıt yuvası). Dosya: Application.persistentDataPath/lasthaven_save.json
    /// Kaydedilenler: oyuncunun yeri, canı, açlığı, staminası, envanteri, silahı ve şarjörleri, seviye/XP/altın,
    /// bütün görevler (aktif + tamamlanan), kasaba stokları, gün/saat/moral, yapı seviyeleri, duvar canları,
    /// geliştirmeler, alınan eşyalar, aranan sandıklar, keşfedilen bölgeler (GameSession bayrakları).
    /// - Save(): Duraklatma menüsündeki "Kaydet". Ayrıca otomatik: haritaya varınca ve her yeni günde.
    /// - Continue(): Ana menüdeki "Devam Et" ve Game Over'daki "Son Kayıttan Devam Et".
    /// - NewGame(): Her şeyi sıfırlar ve kasaba sahnesini açar.
    /// Dalga sırasında, ölüyken ya da yolculukta kayıt yapılmaz.
    ///
    /// Konum: _Systems prefab'ı ("Create Phase 9 Content" aracı ekler ve Database alanını bağlar).
    /// </summary>
    [DefaultExecutionOrder(-800)]
    [DisallowMultipleComponent]
    public class SaveManager : MonoBehaviour
    {
        public const int SaveVersion = 1;
        public const string DefaultFileName = "lasthaven_save.json";

        public static SaveManager Instance { get; private set; }

        [Tooltip("Eşya/silah/görev listesi (Create Phase 9 Content doldurur).")]
        [SerializeField] private GameDatabase database;

        /// <summary>Eşya/silah/görev listesi. Depodan eşya geri alırken de kullanılır (Phase 10).</summary>
        public GameDatabase Database => database;

        [Header("Sahneler")]
        [Tooltip("Yeni oyunun başladığı kasaba sahnesi.")]
        [SerializeField] private string newGameScene = "SandBox";
        [SerializeField] private string mainMenuScene = "MainMenu";

        [Header("Kayıt")]
        [SerializeField] private string fileName = DefaultFileName;
        [SerializeField] private bool autoSaveOnArrival = true;
        [SerializeField] private bool autoSaveOnNewDay = true;
        [SerializeField] private bool logSaves = true;

        private float playTime;

        public string SavePath => Path.Combine(Application.persistentDataPath, fileName);
        public bool HasSave => File.Exists(SavePath);
        public string MainMenuScene => mainMenuScene;
        public float PlayTime => playTime;

        /// <summary>Kayıt yapıldı: (otomatik mi)</summary>
        public event Action<bool> Saved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) return;
            Instance = this;
            if (database == null) Debug.LogWarning("[SaveManager] Database alanı boş. 'LAST HAVEN > Create Phase 9 Content' çalıştır.", this);
        }

        private void Start()
        {
            GameEvents.SettlementDayStarted += OnDayStarted;
            if (GameSession.Instance != null) GameSession.Instance.Arrived += OnArrived;
        }

        private void OnDestroy()
        {
            GameEvents.SettlementDayStarted -= OnDayStarted;
            if (GameSession.Instance != null) GameSession.Instance.Arrived -= OnArrived;
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState != GameState.MainMenu && gm.CurrentState != GameState.GameOver)
            {
                playTime += Time.unscaledDeltaTime;
            }
        }

        // ---------------- Otomatik kayıt ----------------

        private void OnDayStarted(int day)
        {
            if (autoSaveOnNewDay) TryAutoSave();
        }

        private void OnArrived(string sceneName)
        {
            if (autoSaveOnArrival) StartCoroutine(AutoSaveAfterTravel());
        }

        private IEnumerator AutoSaveAfterTravel()
        {
            // Yolculuk (kararma) bitene kadar bekle.
            float timeout = Time.unscaledTime + 5f;
            while (GameSession.Instance != null && GameSession.Instance.IsTraveling && Time.unscaledTime < timeout) yield return null;
            TryAutoSave();
        }

        private void TryAutoSave()
        {
            if (!CanSave(out _)) return;
            Save(true, out _);
        }

        // ---------------- Kaydet ----------------

        /// <summary>Şu an kayıt yapılabilir mi; değilse nedeni (menüde gösterilir).</summary>
        public bool CanSave(out string reason)
        {
            reason = "";
            GameManager gm = GameManager.Instance;
            if (gm != null && (gm.CurrentState == GameState.MainMenu || gm.CurrentState == GameState.GameOver))
            {
                reason = "Şu an kayıt yapılamaz.";
                return false;
            }
            if (GameSession.Instance != null && GameSession.Instance.IsTraveling)
            {
                reason = "Yolculuk sırasında kayıt yapılamaz.";
                return false;
            }
            GameObject player = GameObject.FindWithTag("Player");
            Health health = player != null ? player.GetComponent<Health>() : null;
            if (player == null || (health != null && health.IsDead))
            {
                reason = "Oyuncu yokken kayıt yapılamaz.";
                return false;
            }
            if (WaveDirector.Instance != null && WaveDirector.Instance.IsWaveActive)
            {
                reason = "Zombi saldırısı sürerken kayıt yapılamaz.";
                return false;
            }
            return true;
        }

        /// <summary>Oyunu diske kaydeder. message: oyuncuya gösterilecek sonuç.</summary>
        public bool Save(bool automatic, out string message)
        {
            if (!CanSave(out message)) return false;
            try
            {
                SaveData data = Capture();
                string json = JsonUtility.ToJson(data, true);
                string tempPath = SavePath + ".tmp";
                File.WriteAllText(tempPath, json);
                File.Copy(tempPath, SavePath, true);
                File.Delete(tempPath);

                message = automatic ? "Otomatik kayıt yapıldı." : "Oyun kaydedildi.";
                if (logSaves) Debug.Log($"[SaveManager] {message} ({SavePath})", this);
                Saved?.Invoke(automatic);
                if (automatic) Notify(message);
                return true;
            }
            catch (Exception e)
            {
                message = "Kayıt başarısız: " + e.Message;
                Debug.LogException(e, this);
                return false;
            }
        }

        private SaveData Capture()
        {
            SaveData data = new SaveData
            {
                version = SaveVersion,
                savedAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm"),
                playTimeSeconds = playTime,
                scene = SceneManager.GetActiveScene().name
            };

            // Oyuncu
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                data.playerX = player.transform.position.x;
                data.playerY = player.transform.position.y;
                CapturePlayer(player, data.player);
            }

            // Dünya
            GameSession session = GameSession.Instance;
            if (session != null)
            {
                data.flags = session.ExportFlags();
                foreach (KeyValuePair<string, int> pair in session.ExportNumbers()) data.numbers.Add(new KeyValue(pair.Key, pair.Value));
            }

            // Görevler
            if (QuestManager.Instance != null)
            {
                foreach (QuestProgress progress in QuestManager.Instance.AllProgress)
                {
                    if (progress.Quest == null || string.IsNullOrEmpty(progress.Quest.QuestId)) continue;
                    data.quests.Add(new QuestSave
                    {
                        questId = progress.Quest.QuestId,
                        state = (int)progress.State,
                        startOrder = progress.StartOrder,
                        counts = (int[])progress.Counts.Clone()
                    });
                }
            }

            // Kasaba
            SettlementManager settlement = SettlementManager.Instance;
            if (settlement != null)
            {
                data.settlement.day = settlement.Day;
                data.settlement.dayTimer = settlement.DayTimer;
                data.settlement.morale = settlement.Morale;
                data.settlement.residents = settlement.Residents;
            }
            if (SettlementStorage.Instance != null)
            {
                foreach (KeyValuePair<ResourceType, int> pair in SettlementStorage.Instance.ExportStock())
                {
                    data.settlement.stock.Add(new KeyValue(pair.Key.ToString(), pair.Value));
                }
            }
            return data;
        }

        private static void CapturePlayer(GameObject player, PlayerSave save)
        {
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory != null)
            {
                Inventory inv = inventory.Inventory;
                for (int i = 0; i < inv.Capacity; i++)
                {
                    ItemStack slot = inv.GetSlot(i);
                    if (slot != null && !slot.IsEmpty && slot.item != null) save.items.Add(new ItemAmount(slot.item.ItemId, slot.amount));
                }
            }

            Health health = player.GetComponent<Health>();
            if (health != null) save.health = health.Current;

            PlayerStats stats = player.GetComponent<PlayerStats>();
            if (stats != null)
            {
                save.hunger = stats.Hunger;
                save.stamina = stats.Stamina;
            }

            PlayerProgression progression = player.GetComponent<PlayerProgression>();
            if (progression != null)
            {
                save.level = progression.Level;
                save.xp = progression.Xp;
                save.gold = progression.Gold;
            }

            WeaponController weapons = player.GetComponent<WeaponController>();
            if (weapons != null)
            {
                save.currentWeapon = weapons.CurrentWeapon != null ? weapons.CurrentWeapon.WeaponId : "";
                foreach (KeyValuePair<WeaponData, int> pair in weapons.GetMagazineSnapshot())
                {
                    if (pair.Key != null) save.magazines.Add(new KeyValue(pair.Key.WeaponId, pair.Value));
                }
            }
        }

        // ---------------- Yükle ----------------

        /// <summary>Ana menü için kaydın kısa özeti.</summary>
        public SaveSummary PeekSave()
        {
            SaveSummary summary = new SaveSummary();
            SaveData data = ReadFile();
            if (data == null) return summary;
            summary.exists = true;
            summary.savedAt = data.savedAt;
            summary.sceneName = data.scene;
            summary.day = data.settlement != null ? data.settlement.day : 1;
            summary.level = data.player != null ? data.player.level : 1;
            return summary;
        }

        private SaveData ReadFile()
        {
            if (!HasSave) return null;
            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
                if (data == null || string.IsNullOrEmpty(data.scene)) return null;
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveManager] Kayıt dosyası okunamadı: {e.Message}", this);
                return null;
            }
        }

        /// <summary>Kayıttan devam eder. Kayıt yoksa false döner.</summary>
        public bool Continue()
        {
            SaveData data = ReadFile();
            if (data == null || GameSession.Instance == null) return false;
            if (database == null)
            {
                Debug.LogError("[SaveManager] Database boş; kayıt yüklenemez. 'LAST HAVEN > Create Phase 9 Content' çalıştır.", this);
                return false;
            }

            string scene = Application.CanStreamedLevelBeLoaded(data.scene) ? data.scene : newGameScene;
            Vector3? position = scene == data.scene ? new Vector3(data.playerX, data.playerY, 0f) : (Vector3?)null;
            bool started = GameSession.Instance.LoadScene(scene, position,
                () => ApplyWorld(data),
                player =>
                {
                    ApplyPlayer(player, data.player);
                    if (logSaves) Debug.Log($"[SaveManager] Kayıt yüklendi: {data.savedAt}, {scene}, gün {data.settlement.day}.", this);
                    Notify("Kayıt yüklendi.");
                },
                true);
            return started;
        }

        private void ApplyWorld(SaveData data)
        {
            playTime = data.playTimeSeconds;

            GameSession session = GameSession.Instance;
            if (session != null)
            {
                List<KeyValuePair<string, int>> numbers = new List<KeyValuePair<string, int>>();
                foreach (KeyValue entry in data.numbers)
                {
                    if (entry != null && !string.IsNullOrEmpty(entry.key)) numbers.Add(new KeyValuePair<string, int>(entry.key, entry.value));
                }
                session.ImportWorld(data.flags, numbers);
            }

            if (QuestManager.Instance != null)
            {
                List<QuestProgress> restored = new List<QuestProgress>();
                foreach (QuestSave saved in data.quests)
                {
                    QuestData quest = database.FindQuest(saved.questId);
                    if (quest == null)
                    {
                        Debug.LogWarning($"[SaveManager] Görev bulunamadı: '{saved.questId}'. Veritabanını yenile.", this);
                        continue;
                    }
                    QuestProgress progress = new QuestProgress(quest, saved.startOrder);
                    progress.State = (QuestState)Mathf.Clamp(saved.state, 0, (int)QuestState.Completed);
                    if (saved.counts != null)
                    {
                        for (int i = 0; i < progress.Counts.Length && i < saved.counts.Length; i++) progress.Counts[i] = saved.counts[i];
                    }
                    restored.Add(progress);
                }
                QuestManager.Instance.RestoreProgress(restored);
            }

            if (SettlementStorage.Instance != null)
            {
                Dictionary<ResourceType, int> stock = new Dictionary<ResourceType, int>();
                foreach (KeyValue entry in data.settlement.stock)
                {
                    if (entry != null && Enum.TryParse(entry.key, out ResourceType type)) stock[type] = entry.value;
                }
                SettlementStorage.Instance.RestoreStock(stock);
            }

            if (SettlementManager.Instance != null)
            {
                SettlementSave s = data.settlement;
                SettlementManager.Instance.RestoreState(s.day, s.dayTimer, s.morale, s.residents);
            }
        }

        private void ApplyPlayer(GameObject player, PlayerSave save)
        {
            if (player == null || save == null)
            {
                Debug.LogWarning("[SaveManager] Sahnede 'Player' etiketli oyuncu yok; oyuncu verisi yüklenemedi.", this);
                return;
            }

            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory != null)
            {
                Inventory inv = inventory.Inventory;
                for (int i = 0; i < inv.Capacity; i++)
                {
                    ItemStack slot = inv.GetSlot(i);
                    if (slot != null && !slot.IsEmpty) inv.RemoveFromSlot(i, slot.amount);
                }
                foreach (ItemAmount entry in save.items)
                {
                    ItemData item = database.FindItem(entry.id);
                    if (item == null)
                    {
                        Debug.LogWarning($"[SaveManager] Eşya bulunamadı: '{entry.id}'. Veritabanını yenile.", this);
                        continue;
                    }
                    inv.TryAdd(item, entry.amount);
                }
            }

            PlayerProgression progression = player.GetComponent<PlayerProgression>();
            if (progression != null) progression.Restore(save.level, save.xp, save.gold);

            // Geliştirmeler (azami can vb.) PlayerUpgrades.Start'ta GameSession'dan zaten uygulandı.
            Health health = player.GetComponent<Health>();
            if (health != null && save.health > 0f) health.SetCurrent(save.health);

            PlayerStats stats = player.GetComponent<PlayerStats>();
            if (stats != null && save.hunger >= 0f) stats.RestoreState(save.hunger, Mathf.Max(0f, save.stamina));

            WeaponController weapons = player.GetComponent<WeaponController>();
            if (weapons != null)
            {
                Dictionary<WeaponData, int> magazines = new Dictionary<WeaponData, int>();
                foreach (KeyValue entry in save.magazines)
                {
                    WeaponData weapon = database.FindWeapon(entry.key);
                    if (weapon != null) magazines[weapon] = entry.value;
                }
                weapons.RestoreMagazines(magazines);
                WeaponData current = database.FindWeapon(save.currentWeapon);
                if (current != null) weapons.Equip(current);
            }
        }

        // ---------------- Yeni oyun / ana menü / çıkış ----------------

        /// <summary>Her şeyi sıfırlar ve kasabada yeni oyuna başlar. (Kayıt dosyası ilk kayda kadar korunur.)</summary>
        public bool NewGame()
        {
            if (GameSession.Instance == null) return false;
            return GameSession.Instance.LoadScene(newGameScene, null, ResetEverything, null, true);
        }

        private void ResetEverything()
        {
            playTime = 0f;
            if (GameSession.Instance != null) GameSession.Instance.ResetWorld();
            if (SettlementStorage.Instance != null) SettlementStorage.Instance.ResetToStartingStock();
            if (SettlementManager.Instance != null) SettlementManager.Instance.ResetState();
            if (QuestManager.Instance != null) QuestManager.Instance.ResetAll();
            if (logSaves) Debug.Log("[SaveManager] Yeni oyun başladı.", this);
        }

        /// <summary>Ana menüye döner. saveFirst: mümkünse önce kaydeder.</summary>
        public void ReturnToMainMenu(bool saveFirst)
        {
            if (saveFirst && CanSave(out _)) Save(false, out _);
            if (GameSession.Instance == null || !GameSession.Instance.LoadScene(mainMenuScene, null, null, null, false))
            {
                Debug.LogWarning($"[SaveManager] '{mainMenuScene}' sahnesi açılamadı.", this);
            }
        }

        /// <summary>Oyundan çıkar. saveFirst: mümkünse önce kaydeder.</summary>
        public void QuitGame(bool saveFirst)
        {
            if (saveFirst && CanSave(out _)) Save(false, out _);
            Debug.Log("[SaveManager] Oyundan çıkılıyor.", this);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>SADECE TEST: kayıt dosyasını siler.</summary>
        public void DeleteSave()
        {
            if (HasSave) File.Delete(SavePath);
        }

        private static void Notify(string message)
        {
            GameObject player = GameObject.FindWithTag("Player");
            PlayerInventory inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (inventory != null) inventory.Notify(message);
        }
    }
}
