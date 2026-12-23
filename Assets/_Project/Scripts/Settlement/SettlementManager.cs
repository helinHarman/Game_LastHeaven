using System;
using System.Collections.Generic;
using LastHaven.Core;
using LastHaven.Defense;
using LastHaven.InventorySystem;
using LastHaven.NPC;
using LastHaven.ResourceManagement;
using UnityEngine;

namespace LastHaven.Settlement
{
    /// <summary>
    /// Kasabanın gün döngüsü ve morali.
    /// Her "gün" (varsayılan 3 dakika) sonunda:
    ///   1) Üretim yapıları (Bostan) stoklara ekler,
    ///   2) Her kasaba sakini 1 yiyecek tüketir,
    ///   3) Yiyecek yettiyse moral artar, yetmediyse düşer.
    /// Sakin sayısı = sahnedeki aktif NPC'ler (ateş yanmadan önce 0). Başka sahnedeyken son sayı kullanılır.
    /// Phase 8: Günün son kısmı GECE'dir. Gece başlayınca NightStarted olayı yayınlanır; sığınaktaysan
    /// WaveDirector zombi dalgası gönderir. Başka haritadaysan saldırı "sen yokken" olur: moral ve yiyecek düşer.
    /// Moral, üretim yapılarının verimini etkiler (ProductionBuilding).
    /// Phase 9: Gün, saat ve moral kayda yazılır (RestoreState). Ana menüdeyken zaman işlemez.
    ///
    /// Konum: _Systems prefab'ı. "Create Phase 6 Buildings" aracı ekler.
    /// </summary>
    [DisallowMultipleComponent]
    public class SettlementManager : MonoBehaviour
    {
        public static SettlementManager Instance { get; private set; }

        [Header("Gün")]
        [SerializeField, Min(10f)] private float dayLengthSeconds = 180f;

        [Tooltip("Günün bu oranından sonrası gece (0.65 = son %35).")]
        [SerializeField, Range(0.3f, 0.95f)] private float nightStartsAt = 0.65f;

        [Header("Sen yokken gece saldırısı")]
        [SerializeField, Min(0)] private int awayRaidMoraleLoss = 5;
        [SerializeField, Min(0)] private int awayRaidFoodLoss = 2;

        [Header("Tüketim")]
        [SerializeField, Min(0)] private int foodPerResident = 1;

        [Header("Moral (0-100)")]
        [SerializeField, Range(0, 100)] private int startingMorale = 60;
        [SerializeField, Min(0)] private int moraleGainWhenFed = 5;
        [Tooltip("Eski ayar (artık kullanılmıyor): aç kalınca sabit moral kaybı.")]
#pragma warning disable 0414
        [SerializeField, Min(0)] private int moraleLossWhenHungry = 15;
#pragma warning restore 0414
        [Tooltip("Eksik her yiyecek için moral kaybı (kısmen doyanlar daha az üzülür).")]
        [SerializeField, Min(0)] private int moraleLossPerMissingFood = 2;
        [SerializeField, Min(0)] private int maxHungerMoraleLoss = 6;
        [Tooltip("Arka arkaya bu kadar aç gün moral düşürmez (ilk gün tolerans).")]
        [SerializeField, Min(0)] private int hungryDaysTolerated = 1;
        [Tooltip("Bir günde cezalarla en fazla bu kadar moral kaybedilir.")]
        [SerializeField, Min(1)] private int maxMoraleLossPerDay = 8;
        [Tooltip("Sen yokken saldırının moral kaybı en fazla bu kadar.")]
        [SerializeField, Min(0)] private int maxAwayRaidMoraleLoss = 2;

        private int hungryDays;
        private int lossDay = -1;
        private int lostToday;

        [SerializeField] private bool logDays = true;

        private readonly List<string> report = new List<string>();
        private float dayTimer;
        private float nextResidentCheck;
        private bool nightAnnounced;

        public int Day { get; private set; } = 1;
        public int Morale { get; private set; }
        public int Residents { get; private set; }
        public float DayLength => dayLengthSeconds;
        public float DayProgress => Mathf.Clamp01(dayTimer / dayLengthSeconds);
        /// <summary>Gün içinde geçen saniye (kayıt için).</summary>
        public float DayTimer => dayTimer;
        public bool IsNight => DayProgress >= nightStartsAt;
        /// <summary>0 = gündüz, 1 = gece yarısı. Işık geçişi için (alacakaranlıkta yumuşak).</summary>
        public float Darkness
        {
            get
            {
                float p = DayProgress;
                float duskStart = nightStartsAt - 0.08f;
                if (p < duskStart) return Mathf.Clamp01((0.06f - p) / 0.06f); // Şafak
                return Mathf.Clamp01((p - duskStart) / 0.08f);
            }
        }

        /// <summary>Gece başladı: (gün numarası).</summary>
        public event Action<int> NightStarted;

        /// <summary>Gün, moral ya da sakin sayısı değişti.</summary>
        public event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) return;
            Instance = this;
            Morale = startingMorale;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (Instance != this) return;
            // Ana menüde gün ilerlemesin (gece saldırısı vb. olmasın).
            if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.MainMenu) return;
            if (Time.unscaledTime >= nextResidentCheck)
            {
                nextResidentCheck = Time.unscaledTime + 2f;
                RefreshResidents();
            }

            dayTimer += Time.deltaTime;
            if (!nightAnnounced && IsNight)
            {
                nightAnnounced = true;
                BeginNight();
            }
            if (dayTimer >= dayLengthSeconds)
            {
                dayTimer -= dayLengthSeconds;
                nightAnnounced = false;
                StartNextDay();
            }
        }

        /// <summary>Kayıttan yükleme: gün, gün içi süre, moral ve sakin sayısı. Gece olmuşsa bu gecenin olayı tekrar yayınlanmaz.</summary>
        public void RestoreState(int day, float timer, int morale, int residents)
        {
            Residents = Mathf.Max(0, residents);
            Day = Mathf.Max(1, day);
            dayTimer = Mathf.Clamp(timer, 0f, dayLengthSeconds - 0.01f);
            Morale = Mathf.Clamp(morale, 0, 100);
            nightAnnounced = IsNight; // Gece ortasında yüklendiyse dalgayı WaveDirector kendisi kontrol eder.
            report.Clear();
            Changed?.Invoke();
        }

        /// <summary>Yeni oyun: 1. günün başı, başlangıç morali.</summary>
        public void ResetState()
        {
            Day = 1;
            dayTimer = 0f;
            Morale = startingMorale;
            Residents = 0;
            nightAnnounced = false;
            report.Clear();
            Changed?.Invoke();
        }

        /// <summary>Üretim yapıları gün başında buraya kısa bir not ekler (ör. "Bostan: +4 Yiyecek").</summary>
        public void AddToReport(string line)
        {
            if (!string.IsNullOrEmpty(line)) report.Add(line);
        }

        /// <summary>Günü hemen bitirir (test için Inspector'daki üç nokta menüsünden de çağrılabilir).</summary>
        [ContextMenu("Günü şimdi bitir")]
        public void StartNextDay()
        {
            Day++;
            report.Clear();
            RefreshResidents();

            // 1) Üretim
            GameEvents.RaiseSettlementDayStarted(Day);

            // 2) Tüketim ve moral
            SettlementStorage storage = SettlementStorage.Instance;
            int need = Residents * foodPerResident;
            if (need > 0 && storage != null)
            {
                int eaten = storage.RemoveUpTo(ResourceType.Food, need);
                if (eaten >= need)
                {
                    hungryDays = 0;
                    ChangeMorale(moraleGainWhenFed);
                    report.Add($"{Residents} kişi {eaten} yiyecek yedi");
                }
                else
                {
                    hungryDays++;
                    if (hungryDays <= hungryDaysTolerated)
                    {
                        report.Add($"Yiyecek yetmedi ({eaten}/{need}). Bugün idare ettiler ama yarın da yetmezse moral düşer. ERZAK sandığına konserve/patates bırak");
                    }
                    else
                    {
                        int loss = Mathf.Min(maxHungerMoraleLoss, (need - eaten) * moraleLossPerMissingFood);
                        int applied = ApplyMoralePenalty(loss);
                        report.Add($"Yiyecek yetmedi! ({eaten}/{need}) Moral -{applied}. ERZAK sandığına konserve/patates bırak");
                    }
                }
            }

            string summary = $"Gün {Day}" + (report.Count > 0 ? ": " + string.Join(", ", report) : "");
            if (logDays) Debug.Log($"[SettlementManager] {summary} | Moral {Morale}", this);
            NotifyPlayer(summary);
            Changed?.Invoke();
        }

        /// <summary>Test için: günü gecenin başına sarar (gece olayları hemen çalışır).</summary>
        [ContextMenu("Geceyi şimdi başlat")]
        public void SkipToNight()
        {
            if (IsNight) return;
            dayTimer = nightStartsAt * dayLengthSeconds;
        }

        private void BeginNight()
        {
            if (logDays) Debug.Log($"[SettlementManager] Gün {Day}: gece çöktü.", this);
            NotifyPlayer("Gece çöktü. Zombiler kasabaya yaklaşıyor!");
            WarnIfFoodLow();
            NightStarted?.Invoke(Day);
            Changed?.Invoke();

            // Sığınakta değilsek (WaveDirector yok) saldırı sen yokken olur.
            if (WaveDirector.Instance == null) AwayRaid();
        }

        /// <summary>Güncelleme: yarın sabah yiyecek yetmeyecekse oyuncuyu önceden uyar.</summary>
        private void WarnIfFoodLow()
        {
            SettlementStorage storage = SettlementStorage.Instance;
            int need = Residents * foodPerResident;
            if (storage == null || need <= 0) return;
            int have = storage.Get(ResourceType.Food);
            if (have < need) NotifyPlayer($"Erzak az! Sabah {need} yiyecek lazım, depoda {have} var. ERZAK sandığına yiyecek bırak.");
        }

        private void AwayRaid()
        {
            GameSession session = GameSession.Instance;
            if (session != null)
            {
                if (session.GetInt(WaveDirector.RaidDayKey, 0) == Day) return;
                session.SetInt(WaveDirector.RaidDayKey, Day);
            }
            int lostFood = SettlementStorage.Instance != null ? SettlementStorage.Instance.RemoveUpTo(ResourceType.Food, awayRaidFoodLoss) : 0;
            int raidLoss = ApplyMoralePenalty(Mathf.Min(awayRaidMoraleLoss, maxAwayRaidMoraleLoss));
            string text = $"Sen yokken kasabaya saldırı oldu! Moral -{raidLoss}" + (lostFood > 0 ? $", {lostFood} yiyecek kayıp" : "");
            if (logDays) Debug.Log("[SettlementManager] " + text, this);
            NotifyPlayer(text);
        }

        /// <summary>Moralin üretime etkisi: 30'un altı yarı verim, 70 ve üstü %50 fazla.</summary>
        public float ProductionMultiplier => Morale < 30 ? 0.5f : (Morale >= 70 ? 1.5f : 1f);

        /// <summary>
        /// Güncelleme: cezalar buradan geçer. Bir günde en fazla maxMoraleLossPerDay moral kaybedilir,
        /// böylece moral bir anda çökmez. Uygulanan kaybı döndürür.
        /// </summary>
        public int ApplyMoralePenalty(int amount)
        {
            if (amount <= 0) return 0;
            if (lossDay != Day)
            {
                lossDay = Day;
                lostToday = 0;
            }
            int applied = Mathf.Min(amount, Mathf.Max(0, maxMoraleLossPerDay - lostToday));
            lostToday += applied;
            if (applied > 0) ChangeMorale(-applied);
            return applied;
        }

        public void ChangeMorale(int delta)
        {
            int value = Mathf.Clamp(Morale + delta, 0, 100);
            if (value == Morale) return;
            Morale = value;
            Changed?.Invoke();
        }

        private void RefreshResidents()
        {
            NPCController[] all = FindObjectsByType<NPCController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (all.Length == 0) return; // Bu sahnede NPC yok (ör. şehir): son sayı geçerli.

            int active = 0;
            foreach (NPCController npc in all)
            {
                if (npc.isActiveAndEnabled) active++;
            }
            if (active != Residents)
            {
                Residents = active;
                Changed?.Invoke();
            }
        }

        private static void NotifyPlayer(string message)
        {
            GameObject player = GameObject.FindWithTag("Player");
            PlayerInventory inventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            if (inventory != null) inventory.Notify(message);
        }
    }
}
