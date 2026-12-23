using System;
using System.Collections;
using System.IO;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Defense;
using LastHaven.InventorySystem;
using LastHaven.Player;
using LastHaven.Quests;
using LastHaven.Settlement;
using UnityEngine;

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
    /// Bu sınıf NE ZAMAN kaydedilip yükleneceğine karar verir. İşin kendisi üç yardımcıda:
    /// SaveCapture (oyun -> SaveData), SaveFile (SaveData <-> disk), SaveRestore (SaveData -> oyun).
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
                SaveFile.Write(SavePath, SaveCapture.Capture(playTime));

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

        // ---------------- Yükle ----------------

        /// <summary>Ana menü için kaydın kısa özeti.</summary>
        public SaveSummary PeekSave()
        {
            SaveSummary summary = new SaveSummary();
            SaveData data = SaveFile.Read(SavePath);
            if (data == null) return summary;
            summary.exists = true;
            summary.savedAt = data.savedAt;
            summary.sceneName = data.scene;
            summary.day = data.settlement != null ? data.settlement.day : 1;
            summary.level = data.player != null ? data.player.level : 1;
            return summary;
        }

        /// <summary>Kayıttan devam eder. Kayıt yoksa false döner.</summary>
        public bool Continue()
        {
            SaveData data = SaveFile.Read(SavePath);
            if (data == null || GameSession.Instance == null) return false;
            if (database == null)
            {
                Debug.LogError("[SaveManager] Database boş; kayıt yüklenemez. 'LAST HAVEN > Create Phase 9 Content' çalıştır.", this);
                return false;
            }

            string scene = Application.CanStreamedLevelBeLoaded(data.scene) ? data.scene : newGameScene;
            Vector3? position = scene == data.scene ? new Vector3(data.playerX, data.playerY, 0f) : (Vector3?)null;
            SaveRestore restore = new SaveRestore(database);
            return GameSession.Instance.LoadScene(scene, position,
                () =>
                {
                    playTime = data.playTimeSeconds;
                    restore.ApplyWorld(data);
                },
                player =>
                {
                    restore.ApplyPlayer(player, data.player);
                    if (logSaves) Debug.Log($"[SaveManager] Kayıt yüklendi: {data.savedAt}, {scene}, gün {data.settlement.day}.", this);
                    Notify("Kayıt yüklendi.");
                },
                true);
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
            SaveFile.Delete(SavePath);
        }

        private static void Notify(string message)
        {
            GameObject player = GameObject.FindWithTag("Player");
            PlayerInventory inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (inventory != null) inventory.Notify(message);
        }
    }
}
