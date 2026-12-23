using System;
using System.Collections;
using System.Collections.Generic;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Effects;
using LastHaven.Enemies;
using LastHaven.InventorySystem;
using LastHaven.Progression;
using LastHaven.Quests;
using LastHaven.ResourceManagement;
using LastHaven.Settlement;
using UnityEngine;

namespace LastHaven.Defense
{
    /// <summary>
    /// Gece zombi dalgaları (GDD: "Zombi saldırıları zamanla daha tehlikeli hâle gelir").
    /// SettlementManager gece başladığını söyleyince dalga gönderir:
    ///   zombi sayısı = Base Count + Per Wave × (daha önce püskürtülen dalga sayısı), en fazla Max Zombies.
    ///   Fast From Wave'den sonra her üç zombiden biri Hızlı Zombi olur.
    /// Zombiler kenardaki WaveSpawnPoint'lerden gelir, Target Point'e (kamp ateşi) yürür, yol kapalıysa duvar kırar.
    /// İçeri giren her zombi yiyecek çalar ve morali düşürür. Hepsi ölünce dalga püskürtülmüş sayılır:
    /// XP, altın ve moral ödülü verilir, "wave_defended" görev sinyali yayınlanır.
    ///
    /// Phase 9 – BÜYÜK SÜRÜ: "Son Savunma" görevi (QuestId "final_defense") aktifken gelen ilk gece dalgası
    /// final dalgasıdır: Final Count kadar zombi (Max Zombies sınırı yok), her iki zombiden biri hızlı.
    /// Püskürtülünce "final_defended" sinyali yayınlanır; görev biter ve Zafer ekranı açılır (EndScreenUI).
    ///
    /// Phase 10 – sıkışan zombi düzeltmesi:
    /// - Bir dalga zombisi Stuck Seconds boyunca hiç ilerlemezse (duvara/engele sıkıştıysa) en yakın doğma
    ///   noktasına ışınlanır ve yeniden yürür. Max Rescues kez kurtarıldıktan sonra hâlâ sıkışıyorsa kaçmış sayılır.
    ///   Duvar kıran ya da oyuncuya vuran zombi sıkışmış sayılmaz.
    /// - Sabah olunca dalga biter: kalan zombiler kaçar ve dalga püskürtülmüş sayılır (gece hayatta kalmak yeter).
    /// - Kasabaya giren zombi oyuncunun yerini öğrenir ve ona yönelir.
    ///
    /// Konum: Sığınak sahnesinde "WaveDefense" nesnesi ("Create Phase 8 Content" aracı kurar).
    /// </summary>
    [DisallowMultipleComponent]
    public class WaveDirector : MonoBehaviour
    {
        public const string RaidDayKey = "raid_day";
        public const string WavesDefendedKey = "waves_defended";
        public const string DefendedSignal = "wave_defended";
        public const string FinalQuestId = "final_defense";
        public const string FinalDefendedSignal = "final_defended";

        public static WaveDirector Instance { get; private set; }

        [Header("Zombiler")]
        [SerializeField] private ZombieController normalPrefab;
        [SerializeField] private ZombieController fastPrefab;
        [SerializeField] private List<WaveSpawnPoint> spawnPoints = new List<WaveSpawnPoint>();
        [Tooltip("Zombilerin yürüdüğü kasaba merkezi (kamp ateşi).")]
        [SerializeField] private Transform targetPoint;

        [Header("Zorluk")]
        [SerializeField, Min(1)] private int baseCount = 3;
        [SerializeField, Min(0)] private int perWave = 2;
        [SerializeField, Min(1)] private int fastFromWave = 2;
        [SerializeField, Min(1)] private int maxZombies = 20;
        [SerializeField, Min(0.1f)] private float spawnInterval = 1.5f;

        [Header("Büyük sürü (Son Savunma görevi)")]
        [SerializeField, Min(1)] private int finalCount = 26;
        [SerializeField, Min(0.1f)] private float finalSpawnInterval = 0.9f;

        [Header("Ödül (dalga püskürtülünce)")]
        [SerializeField, Min(0)] private int baseXp = 60;
        [SerializeField, Min(0)] private int xpPerWave = 20;
        [SerializeField, Min(0)] private int baseGold = 25;
        [SerializeField, Min(0)] private int goldPerWave = 10;
        [SerializeField, Min(0)] private int moraleReward = 5;

        [Header("İçeri giren zombi")]
        [SerializeField, Min(0)] private int foodStolen = 1;
        [SerializeField, Min(0)] private int moraleLoss = 2;
        [Tooltip("Bir dalgada içeri giren zombiler en fazla bu kadar moral düşürür / bu kadar yiyecek çalar.")]
        [SerializeField, Min(0)] private int maxMoraleLossPerWave = 3;
        [SerializeField, Min(0)] private int maxFoodStolenPerWave = 2;

        private int waveMoraleLost;
        private int waveFoodStolen;

        [Header("Sıkışma ve sabah (Phase 10)")]
        [Tooltip("Bu kadar saniye yerinden kıpırdamayan dalga zombisi sıkışmış sayılır.")]
        [SerializeField, Min(3f)] private float stuckSeconds = 10f;
        [Tooltip("Bir zombi en fazla kaç kez ışınlanarak kurtarılır; sonra kaçmış sayılır.")]
        [SerializeField, Min(0)] private int maxRescues = 2;
        [Tooltip("Sabah olunca kalan zombiler kaçar ve dalga biter.")]
        [SerializeField] private bool endWaveAtDawn = true;

        [SerializeField] private bool logWaves = true;

        private class Tracker
        {
            public Vector2 position;
            public float since;
            public int rescues;
        }

        private readonly Dictionary<ZombieController, Tracker> trackers = new Dictionary<ZombieController, Tracker>();
        private bool wasNight;

        private readonly List<ZombieController> alive = new List<ZombieController>();
        private Coroutine spawnRoutine;
        private bool spawning;
        private int spawnedThisWave;
        private int totalThisWave;
        private float nextCheck;
        private SettlementManager settlement;

        public bool IsWaveActive { get; private set; }
        /// <summary>Şu anki dalga büyük final sürüsü mü?</summary>
        public bool IsFinalWave { get; private set; }
        /// <summary>1'den başlar: şu anki (ya da sıradaki) dalganın numarası.</summary>
        public int WaveNumber => WavesDefended + 1;
        public int WavesDefended => GameSession.Instance != null ? GameSession.Instance.GetInt(WavesDefendedKey, 0) : localDefended;
        public int RemainingCount => Mathf.Max(0, totalThisWave - spawnedThisWave) + alive.Count;

        /// <summary>Dalga başladı, bitti ya da kalan sayı değişti.</summary>
        public static event Action Changed;

        private int localDefended;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Changed = null;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            settlement = SettlementManager.Instance;
            if (settlement == null)
            {
                Debug.LogWarning("[WaveDirector] SettlementManager yok (_Systems). Gece dalgaları çalışmaz.", this);
                return;
            }
            settlement.NightStarted += OnNightStarted;
            wasNight = settlement.IsNight;

            // Gece ortasında sığınağa döndüysek ve bu gecenin saldırısı henüz olmadıysa başlat.
            if (settlement.IsNight) OnNightStarted(settlement.Day);
        }

        private void OnDestroy()
        {
            if (settlement != null) settlement.NightStarted -= OnNightStarted;
            if (Instance == this) Instance = null;
        }

        private void OnNightStarted(int day)
        {
            GameSession session = GameSession.Instance;
            if (session != null)
            {
                if (session.GetInt(RaidDayKey, 0) == day) return; // Bu gecenin saldırısı oldu.
                session.SetInt(RaidDayKey, day);
            }
            StartWave();
        }

        /// <summary>Dalgayı hemen başlatır (test için Inspector'daki üç nokta menüsünden de çağrılabilir).</summary>
        [ContextMenu("Dalgayı şimdi başlat")]
        public void StartWave()
        {
            if (IsWaveActive) return;
            if (normalPrefab == null || spawnPoints.Count == 0 || targetPoint == null)
            {
                Debug.LogWarning("[WaveDirector] Normal Prefab, Spawn Points veya Target Point boş; dalga başlatılamadı.", this);
                return;
            }

            int index = WavesDefended; // 0 = ilk dalga
            IsFinalWave = IsFinalQuestActive();
            totalThisWave = IsFinalWave ? finalCount : Mathf.Min(maxZombies, baseCount + perWave * index);
            spawnedThisWave = 0;
            alive.Clear();
            trackers.Clear();
            IsWaveActive = true;
            waveMoraleLost = 0;
            waveFoodStolen = 0;
            if (IsFinalWave)
            {
                if (logWaves) Debug.Log($"[WaveDirector] BÜYÜK SÜRÜ geliyor: {totalThisWave} zombi.", this);
                Notify($"BÜYÜK SÜRÜ GELİYOR! {totalThisWave} zombi. Kasabayı koru!");
            }
            else
            {
                if (logWaves) Debug.Log($"[WaveDirector] Dalga {index + 1} başladı: {totalThisWave} zombi.", this);
                Notify($"Dalga {index + 1} geliyor! {totalThisWave} zombi kasabaya saldırıyor.");
            }
            Changed?.Invoke();
            if (spawnRoutine != null) StopCoroutine(spawnRoutine);
            spawnRoutine = StartCoroutine(SpawnRoutine(index));
        }

        private IEnumerator SpawnRoutine(int index)
        {
            spawning = true;
            WaitForSeconds wait = new WaitForSeconds(IsFinalWave ? finalSpawnInterval : spawnInterval);
            for (int i = 0; i < totalThisWave; i++)
            {
                bool fast = fastPrefab != null && (IsFinalWave ? i % 2 == 1 : index + 1 >= fastFromWave && i % 3 == 2);
                ZombieController prefab = fast ? fastPrefab : normalPrefab;
                WaveSpawnPoint point = spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Count)];
                if (point != null)
                {
                    ZombieController zombie = Instantiate(prefab, point.GetPoint(), Quaternion.identity);
                    zombie.StartSiege(targetPoint.position);
                    zombie.ReachedSiegeGoal += OnZombieReachedGoal;
                    alive.Add(zombie);
                    trackers[zombie] = new Tracker { position = zombie.transform.position, since = Time.time };
                }
                spawnedThisWave++;
                Changed?.Invoke();
                yield return wait;
            }
            spawning = false;
            spawnRoutine = null;
        }

        private void Update()
        {
            bool dawn = false;
            if (settlement != null)
            {
                bool night = settlement.IsNight;
                dawn = wasNight && !night;
                wasNight = night;
            }

            if (!IsWaveActive) return;
            if (dawn && endWaveAtDawn)
            {
                EndWaveAtDawn();
                return;
            }
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 0.5f;

            int before = alive.Count;
            alive.RemoveAll(z => z == null || z.Health == null || z.Health.IsDead);
            if (alive.Count != before) Changed?.Invoke();

            CheckStuckZombies();

            if (!spawning && alive.Count == 0) WaveDefended();
        }

        // ---------------- Sıkışan zombiler (Phase 10) ----------------

        private readonly List<ZombieController> stuckBuffer = new List<ZombieController>();

        private void CheckStuckZombies()
        {
            stuckBuffer.Clear();
            foreach (ZombieController zombie in alive)
            {
                if (!trackers.TryGetValue(zombie, out Tracker tracker))
                {
                    tracker = new Tracker { position = zombie.transform.position, since = Time.time };
                    trackers[zombie] = tracker;
                }

                Vector2 position = zombie.transform.position;
                if ((position - tracker.position).sqrMagnitude > 0.25f || IsBusy(zombie))
                {
                    tracker.position = position;
                    tracker.since = Time.time;
                    continue;
                }
                if (Time.time - tracker.since >= stuckSeconds) stuckBuffer.Add(zombie);
            }

            foreach (ZombieController zombie in stuckBuffer) RescueStuck(zombie);
        }

        /// <summary>Duvar kırıyor ya da oyuncuya vuruyorsa yerinde durması normaldir.</summary>
        private static bool IsBusy(ZombieController zombie)
        {
            string state = zombie.CurrentStateName;
            if (state == "Attack") return true;
            if (state != "Siege") return false;
            float range = zombie.Data != null ? zombie.Data.AttackRange + 0.6f : 1.2f;
            Collider2D wall = Physics2D.OverlapCircle(zombie.transform.position, range, LayerMask.GetMask("Building"));
            return wall != null && !wall.isTrigger;
        }

        private void RescueStuck(ZombieController zombie)
        {
            Tracker tracker = trackers[zombie];
            tracker.rescues++;
            if (tracker.rescues > maxRescues)
            {
                if (logWaves) Debug.Log($"[WaveDirector] {zombie.name} sıkıştı ve kurtarılamadı; kaçmış sayıldı.", zombie);
                RemoveZombie(zombie);
                Changed?.Invoke();
                return;
            }

            WaveSpawnPoint point = NearestSpawnPoint(zombie.transform.position);
            if (point == null) return;
            Vector3 target = point.GetPoint();
            if (logWaves) Debug.Log($"[WaveDirector] {zombie.name} sıkıştı; doğma noktasına ışınlandı ({tracker.rescues}/{maxRescues}).", zombie);
            if (zombie.Body != null)
            {
                zombie.Body.position = target;
                zombie.Body.linearVelocity = Vector2.zero;
            }
            zombie.transform.position = target;
            zombie.ClearPath();
            zombie.StartSiege(targetPoint != null ? (Vector2)targetPoint.position : (Vector2)target);
            tracker.position = target;
            tracker.since = Time.time;
        }

        private WaveSpawnPoint NearestSpawnPoint(Vector2 from)
        {
            WaveSpawnPoint best = null;
            float bestDistance = float.MaxValue;
            foreach (WaveSpawnPoint point in spawnPoints)
            {
                if (point == null) continue;
                float d = ((Vector2)point.transform.position - from).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = point;
                }
            }
            return best;
        }

        /// <summary>Zombiyi ödül vermeden sahneden kaldırır (kaçtı).</summary>
        private void RemoveZombie(ZombieController zombie)
        {
            alive.Remove(zombie);
            trackers.Remove(zombie);
            if (zombie == null) return;
            zombie.ReachedSiegeGoal -= OnZombieReachedGoal;
            EffectsManager.Burst(zombie.transform.position + new Vector3(0f, 0.5f, 0f), new Color(0.35f, 0.4f, 0.3f, 1f), 10);
            Destroy(zombie.gameObject);
        }

        private void EndWaveAtDawn()
        {
            if (spawnRoutine != null) StopCoroutine(spawnRoutine);
            spawnRoutine = null;
            spawning = false;
            spawnedThisWave = totalThisWave;

            alive.RemoveAll(z => z == null || z.Health == null || z.Health.IsDead);
            int fled = alive.Count;
            for (int i = alive.Count - 1; i >= 0; i--) RemoveZombie(alive[i]);

            if (fled > 0)
            {
                if (logWaves) Debug.Log($"[WaveDirector] Sabah oldu: kalan {fled} zombi kaçtı.", this);
                Notify($"Sabah oldu! Kalan {fled} zombi kaçtı.");
            }
            WaveDefended();
        }

        /// <summary>Test için: dalgadaki tüm zombileri öldürür (ödüller verilir).</summary>
        public void DebugKillRemaining()
        {
            foreach (ZombieController zombie in alive.ToArray())
            {
                if (zombie != null && zombie.Health != null && !zombie.Health.IsDead)
                    zombie.Health.TakeDamage(DamageInfo.Simple(zombie.Health.Current + 1000f));
            }
        }

        private void OnZombieReachedGoal(ZombieController zombie)
        {
            GameObject hunted = GameObject.FindWithTag("Player");
            if (zombie != null && hunted != null) zombie.AlertTo(hunted.transform.position);
            // Güncelleme: bir dalga kasabayı tek gecede bitirmesin; kayıp dalga başına sınırlı.
            int canSteal = Mathf.Min(foodStolen, Mathf.Max(0, maxFoodStolenPerWave - waveFoodStolen));
            int stolen = canSteal > 0 && SettlementStorage.Instance != null ? SettlementStorage.Instance.RemoveUpTo(ResourceType.Food, canSteal) : 0;
            waveFoodStolen += stolen;
            int loss = Mathf.Min(1, moraleLoss, Mathf.Max(0, maxMoraleLossPerWave - waveMoraleLost));
            if (settlement != null && loss > 0) loss = settlement.ApplyMoralePenalty(loss);
            waveMoraleLost += loss;
            Notify(stolen > 0 ? $"Bir zombi kasabaya girdi! -{stolen} yiyecek" : "Bir zombi kasabaya girdi!");
        }

        private void WaveDefended()
        {
            IsWaveActive = false;
            int index = WavesDefended;
            bool final = IsFinalWave;
            IsFinalWave = false;
            int xp = baseXp + xpPerWave * index;
            int gold = baseGold + goldPerWave * index;

            GameSession session = GameSession.Instance;
            if (session != null) session.SetInt(WavesDefendedKey, index + 1);
            else localDefended = index + 1;

            GameObject player = GameObject.FindWithTag("Player");
            PlayerProgression progression = player != null ? player.GetComponent<PlayerProgression>() : null;
            if (progression != null)
            {
                progression.AddXp(xp);
                progression.AddGold(gold);
            }
            if (settlement != null) settlement.ChangeMorale(moraleReward);

            if (logWaves) Debug.Log($"[WaveDirector] Dalga {index + 1} püskürtüldü{(final ? " (BÜYÜK SÜRÜ)" : "")}: +{xp} XP, +{gold} altın, moral +{moraleReward}.", this);
            Notify(final ? "BÜYÜK SÜRÜ PÜSKÜRTÜLDÜ!" : $"Dalga {index + 1} püskürtüldü! +{xp} XP, +{gold} altın");
            GameEvents.RaiseQuestSignal(DefendedSignal);
            if (final) GameEvents.RaiseQuestSignal(FinalDefendedSignal);
            Changed?.Invoke();
        }

        /// <summary>"Son Savunma" görevi şu an aktif mi?</summary>
        public static bool IsFinalQuestActive()
        {
            QuestManager quests = QuestManager.Instance;
            if (quests == null) return false;
            foreach (QuestProgress progress in quests.GetActiveQuests())
            {
                if (progress.State == QuestState.Active && progress.Quest.QuestId == FinalQuestId) return true;
            }
            return false;
        }

        private static void Notify(string message)
        {
            GameObject player = GameObject.FindWithTag("Player");
            PlayerInventory inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (inventory != null) inventory.Notify(message);
        }
    }
}
