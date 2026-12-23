using System;
using System.Collections;
using System.Collections.Generic;
using LastHaven.Combat;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.Player;
using LastHaven.Progression;
using LastHaven.Weapons;
using LastHaven.World;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastHaven.Core
{
    /// <summary>
    /// Oyun oturumu: haritalar arası yolculuk ve sahne değişince kaybolmaması gereken her şey.
    /// - TravelTo: ekranı karartır, yeni haritayı yükler, oyuncuyu doğru giriş noktasına (SpawnPoint) koyar.
    /// - Oyuncunun envanteri, canı, açlığı, staminası, seviyesi/XP/altını ve şarjörleri yeni haritaya taşınır.
    /// - Dünya durumu: inşa edilen yapılar, alınan yerdeki eşyalar, aranan sandıklar, yakılan ateş.
    /// - Yeni haritaya varınca "arrived_[SahneAdı]" görev sinyali yayınlanır (ör. arrived_DeadCity).
    /// Phase 9: Dünya durumu SaveManager ile diske yazılır (ExportFlags/ExportNumbers/ImportWorld).
    /// LoadScene: kayıttan yükleme, yeni oyun ve ana menüye dönüş için kararmalı sahne yükler.
    ///
    /// Konum: _Systems prefab'ı ("Create Phase 7 Content" aracı ekler).
    /// </summary>
    [DefaultExecutionOrder(-900)]
    [DisallowMultipleComponent]
    public class GameSession : MonoBehaviour
    {
        private class PlayerSnapshot
        {
            public readonly List<ItemStack> items = new List<ItemStack>();
            public float health, hunger, stamina;
            public int level, xp, gold;
            public WeaponData weapon;
            public Dictionary<WeaponData, int> magazines;
        }

        public static GameSession Instance { get; private set; }

        [SerializeField, Min(0.05f)] private float fadeDuration = 0.35f;
        [SerializeField, Min(0f)] private float bannerDuration = 2f;
        [SerializeField] private bool logTravel = true;

        private readonly HashSet<string> flags = new HashSet<string>();
        private readonly Dictionary<string, int> numbers = new Dictionary<string, int>();

        private PlayerSnapshot pendingSnapshot;
        private string pendingSpawnId;
        private Vector3? pendingPosition;
        private Action pendingBeforeStart;
        private string pendingBanner;
        private CanvasGroup fadeGroup;
        private TMP_Text bannerText;

        public bool IsTraveling { get; private set; }

        /// <summary>Yolculuk bitti, yeni haritadayız: (sahne adı)</summary>
        public event Action<string> Arrived;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) return;
            Instance = this;
            CreateFadeCanvas();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameEvents.QuestSignal += OnQuestSignal;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameEvents.QuestSignal -= OnQuestSignal;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------------- Dünya durumu ----------------

        public bool HasFlag(string key) => !string.IsNullOrEmpty(key) && flags.Contains(key);

        public void SetFlag(string key)
        {
            if (!string.IsNullOrEmpty(key)) flags.Add(key);
        }

        public int GetInt(string key, int fallback) => key != null && numbers.TryGetValue(key, out int value) ? value : fallback;

        public void SetInt(string key, int value)
        {
            if (!string.IsNullOrEmpty(key)) numbers[key] = value;
        }

        /// <summary>Daha önce yayınlanmış görev sinyali mi? (ör. "campfire_lit")</summary>
        public bool HasSignal(string signalId) => HasFlag("signal:" + signalId);

        private void OnQuestSignal(string signalId) => SetFlag("signal:" + signalId);

        /// <summary>Kayıt için: bütün bayraklar (kopya).</summary>
        public List<string> ExportFlags() => new List<string>(flags);

        /// <summary>Kayıt için: bütün sayılar (kopya).</summary>
        public Dictionary<string, int> ExportNumbers() => new Dictionary<string, int>(numbers);

        /// <summary>Kayıttan yükleme: dünya durumunu tamamen değiştirir.</summary>
        public void ImportWorld(IEnumerable<string> newFlags, IEnumerable<KeyValuePair<string, int>> newNumbers)
        {
            ResetWorld();
            if (newFlags != null)
            {
                foreach (string flag in newFlags) SetFlag(flag);
            }
            if (newNumbers != null)
            {
                foreach (KeyValuePair<string, int> pair in newNumbers) SetInt(pair.Key, pair.Value);
            }
        }

        /// <summary>Yeni oyun: bütün dünya durumunu siler (yapılar, alınan eşyalar, geliştirmeler...).</summary>
        public void ResetWorld()
        {
            flags.Clear();
            numbers.Clear();
        }

        // ---------------- Kayıt / yeni oyun / ana menü yüklemesi ----------------

        /// <summary>
        /// Bir sahneyi kararmayla yükler (Phase 9). Oyuncu verisi TAŞINMAZ.
        /// beforeStart: yeni sahnedeki nesnelerin Start'ından ÖNCE çalışır (dünya durumunu burada yükle).
        /// playerPosition: oyuncu bu noktaya konur (boşsa sahnedeki yerinde kalır).
        /// afterStart: bir kare sonra, oyuncu nesnesiyle çağrılır (can, envanter vb. burada yüklenir).
        /// gameplay: true ise sonunda oyun "Playing" durumuna geçer (ana menü için false).
        /// </summary>
        public bool LoadScene(string sceneName, Vector3? playerPosition, Action beforeStart, Action<GameObject> afterStart, bool gameplay)
        {
            if (IsTraveling || string.IsNullOrEmpty(sceneName)) return false;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[GameSession] '{sceneName}' sahnesi Build Profiles listesinde yok. 'LAST HAVEN > Create Phase 9 Content' listeye ekler.", this);
                return false;
            }
            StartCoroutine(LoadRoutine(sceneName, playerPosition, beforeStart, afterStart, gameplay));
            return true;
        }

        private IEnumerator LoadRoutine(string sceneName, Vector3? playerPosition, Action beforeStart, Action<GameObject> afterStart, bool gameplay)
        {
            IsTraveling = true;
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState != GameState.MainMenu) gm.SetState(GameState.InGameMenu); // Zaman aksın, tuşlar kapalı.

            yield return Fade(0f, 1f);

            pendingSpawnId = null;
            pendingPosition = playerPosition;
            pendingBeforeStart = beforeStart;
            if (logTravel) Debug.Log($"[GameSession] Sahne yükleniyor: {sceneName}", this);

            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
            while (load != null && !load.isDone) yield return null;

            yield return null; // Start'lar çalışsın.
            if (afterStart != null)
            {
                try
                {
                    afterStart(GameObject.FindWithTag("Player"));
                }
                catch (Exception e)
                {
                    Debug.LogException(e, this);
                }
            }

            gm = GameManager.Instance;
            if (gameplay && gm != null) gm.SetState(GameState.Playing);

            yield return Fade(1f, 0f);
            IsTraveling = false;
        }

        // ---------------- Yolculuk ----------------

        /// <summary>Başka bir haritaya gider. spawnId: varılan haritadaki SpawnPoint'in adı. bannerName: ekranda yazacak bölge adı.</summary>
        public void TravelTo(string sceneName, string spawnId, string bannerName)
        {
            if (IsTraveling || string.IsNullOrEmpty(sceneName)) return;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[GameSession] '{sceneName}' sahnesi Build Profiles listesinde yok. 'LAST HAVEN > Create Phase 7 Content' listeye ekler.", this);
                return;
            }
            StartCoroutine(TravelRoutine(sceneName, spawnId, bannerName));
        }

        private IEnumerator TravelRoutine(string sceneName, string spawnId, string bannerName)
        {
            IsTraveling = true;
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.Playing) gm.SetState(GameState.InGameMenu); // Yolculukta hareket yok.

            yield return Fade(0f, 1f);

            pendingSnapshot = CapturePlayer();
            pendingSpawnId = spawnId;
            pendingBanner = bannerName;
            if (logTravel) Debug.Log($"[GameSession] Yolculuk: {SceneManager.GetActiveScene().name} -> {sceneName} (giriş: {spawnId})", this);

            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);
            while (load != null && !load.isDone) yield return null;

            // Yeni sahnedeki herkesin Start'ı çalışsın, sonra oyuncu verisini geri yükle.
            yield return null;
            RestorePlayer(pendingSnapshot);
            pendingSnapshot = null;

            gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.InGameMenu) gm.SetState(GameState.Playing);

            GameEvents.RaiseQuestSignal("arrived_" + sceneName);
            Arrived?.Invoke(sceneName);

            yield return Fade(1f, 0f);
            IsTraveling = false;

            if (!string.IsNullOrEmpty(pendingBanner)) yield return ShowBanner(pendingBanner);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Start'lardan ÖNCE çalışır: oyuncuyu giriş noktasına koy ki kamera oradan başlasın.
            if (pendingBeforeStart != null)
            {
                Action action = pendingBeforeStart;
                pendingBeforeStart = null;
                try
                {
                    action();
                }
                catch (Exception e)
                {
                    Debug.LogException(e, this);
                }
            }
            if (pendingPosition.HasValue)
            {
                Vector3 position = pendingPosition.Value;
                pendingPosition = null;
                GameObject savedPlayer = GameObject.FindWithTag("Player");
                if (savedPlayer != null)
                {
                    savedPlayer.transform.position = position;
                    Rigidbody2D savedBody = savedPlayer.GetComponent<Rigidbody2D>();
                    if (savedBody != null) savedBody.position = position;
                    SnapCameras(position);
                }
                return;
            }
            if (string.IsNullOrEmpty(pendingSpawnId)) return;
            SpawnPoint point = SpawnPoint.Find(pendingSpawnId);
            GameObject player = GameObject.FindWithTag("Player");
            if (point == null)
            {
                Debug.LogWarning($"[GameSession] '{scene.name}' sahnesinde '{pendingSpawnId}' adlı SpawnPoint yok; oyuncu yerinde kaldı.", this);
            }
            else if (player != null)
            {
                player.transform.position = point.transform.position;
                Rigidbody2D body = player.GetComponent<Rigidbody2D>();
                if (body != null) body.position = point.transform.position;
                SnapCameras(point.transform.position);
            }
            pendingSpawnId = null;
        }

        /// <summary>Kamera, sahnenin kayıtlı yerinden oyuncuya doğru kaymasın: kameraları direkt oyuncunun üstüne taşır.</summary>
        private static void SnapCameras(Vector3 target)
        {
            foreach (Behaviour behaviour in FindObjectsByType<Behaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (behaviour is Camera || behaviour.GetType().Name == "CinemachineCamera")
                {
                    Transform t = behaviour.transform;
                    t.position = new Vector3(target.x, target.y, t.position.z);
                }
            }
        }

        // ---------------- Oyuncu verisi ----------------

        private static PlayerSnapshot CapturePlayer()
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) return null;

            PlayerSnapshot snap = new PlayerSnapshot();
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory != null)
            {
                for (int i = 0; i < inventory.Inventory.Capacity; i++)
                {
                    ItemStack slot = inventory.Inventory.GetSlot(i);
                    if (slot != null && !slot.IsEmpty) snap.items.Add(new ItemStack(slot.item, slot.amount));
                }
            }

            Health health = player.GetComponent<Health>();
            snap.health = health != null ? health.Current : -1f;

            PlayerStats stats = player.GetComponent<PlayerStats>();
            snap.hunger = stats != null ? stats.Hunger : -1f;
            snap.stamina = stats != null ? stats.Stamina : -1f;

            PlayerProgression progression = player.GetComponent<PlayerProgression>();
            if (progression != null)
            {
                snap.level = progression.Level;
                snap.xp = progression.Xp;
                snap.gold = progression.Gold;
            }

            WeaponController weapons = player.GetComponent<WeaponController>();
            if (weapons != null)
            {
                snap.weapon = weapons.CurrentWeapon;
                snap.magazines = weapons.GetMagazineSnapshot();
            }
            return snap;
        }

        private void RestorePlayer(PlayerSnapshot snap)
        {
            if (snap == null) return;
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null)
            {
                Debug.LogWarning("[GameSession] Yeni haritada 'Player' etiketli oyuncu yok; veriler taşınamadı.", this);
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
                foreach (ItemStack stack in snap.items) inv.TryAdd(stack.item, stack.amount);
            }

            PlayerProgression progression = player.GetComponent<PlayerProgression>();
            if (progression != null) progression.Restore(snap.level, snap.xp, snap.gold);

            Health health = player.GetComponent<Health>();
            if (health != null && snap.health > 0f) health.SetCurrent(snap.health);

            PlayerStats stats = player.GetComponent<PlayerStats>();
            if (stats != null && snap.hunger >= 0f) stats.RestoreState(snap.hunger, snap.stamina);

            WeaponController weapons = player.GetComponent<WeaponController>();
            if (weapons != null)
            {
                weapons.RestoreMagazines(snap.magazines);
                if (snap.weapon != null) weapons.Equip(snap.weapon);
            }
        }

        // ---------------- Kararma ve bölge adı ----------------

        private void CreateFadeCanvas()
        {
            GameObject canvasObject = new GameObject("TravelFade", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            fadeGroup = canvasObject.GetComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;

            GameObject black = new GameObject("Black", typeof(RectTransform), typeof(Image));
            black.transform.SetParent(canvasObject.transform, false);
            RectTransform blackRect = (RectTransform)black.transform;
            blackRect.anchorMin = Vector2.zero;
            blackRect.anchorMax = Vector2.one;
            blackRect.offsetMin = Vector2.zero;
            blackRect.offsetMax = Vector2.zero;
            black.GetComponent<Image>().color = Color.black;

            GameObject bannerObject = new GameObject("AreaBanner", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            bannerObject.transform.SetParent(transform, false);
            Canvas bannerCanvas = bannerObject.GetComponent<Canvas>();
            bannerCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            bannerCanvas.sortingOrder = 99;
            bannerObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;

            if (TMP_Settings.defaultFontAsset != null)
            {
                GameObject textObject = new GameObject("BannerText", typeof(RectTransform), typeof(TextMeshProUGUI));
                textObject.transform.SetParent(bannerObject.transform, false);
                RectTransform textRect = (RectTransform)textObject.transform;
                textRect.anchorMin = new Vector2(0.5f, 0.7f);
                textRect.anchorMax = new Vector2(0.5f, 0.7f);
                textRect.sizeDelta = new Vector2(1200f, 120f);
                bannerText = textObject.GetComponent<TextMeshProUGUI>();
                bannerText.alignment = TextAlignmentOptions.Center;
                bannerText.fontSize = 64;
                bannerText.color = new Color(1f, 0.85f, 0.55f, 0f);
                bannerText.raycastTarget = false;
                bannerText.text = "";
            }
        }

        private IEnumerator Fade(float from, float to)
        {
            if (fadeGroup == null) yield break;
            fadeGroup.blocksRaycasts = true;
            float t = 0f;
            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                fadeGroup.alpha = Mathf.Lerp(from, to, t / fadeDuration);
                yield return null;
            }
            fadeGroup.alpha = to;
            fadeGroup.blocksRaycasts = to > 0.5f;
        }

        private IEnumerator ShowBanner(string text)
        {
            if (bannerText == null || bannerDuration <= 0f) yield break;
            bannerText.text = text;
            float t = 0f;
            float total = bannerDuration + 1f;
            while (t < total)
            {
                t += Time.unscaledDeltaTime;
                float alpha = t < 0.5f ? t / 0.5f : (t > total - 0.5f ? (total - t) / 0.5f : 1f);
                Color c = bannerText.color;
                c.a = Mathf.Clamp01(alpha);
                bannerText.color = c;
                yield return null;
            }
            bannerText.text = "";
        }
    }
}
