using LastHaven.Combat;
using LastHaven.Player;
using LastHaven.Progression;
using LastHaven.Quests;
using LastHaven.Weapons;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Temel HUD: Can, Açlık, Stamina ve XP barları; seviye, altın, aktif silah, mühimmat ve görev yazısı.
    /// Oyuncuyu "Player" etiketiyle kendisi bulur ve olaylarını dinler (her karede kontrol etmez).
    /// Barlar, dolum nesnesinin genişliği değiştirilerek çizilir (sprite gerekmez).
    ///
    /// Konum: HUD Canvas'ının kök nesnesi. "LAST HAVEN > Create Basic HUD" menüsü bunu otomatik kurar.
    /// Phase 9'da profesyonel görünüme kavuşacak; bağlantılar aynı kalacak.
    /// Phase 5: görev yazısı QuestManager'dan gelir (takip edilen görev ve hedefleri).
    /// Güncelleme paketi: "Stamina" yazısı "Dayanıklılık" oldu; altının yanında coin ikonu var ve altın gelince parlar;
    /// seviye yazısında XP de görünür. Yazılar oyunun fontunu kullanır.
    /// </summary>
    [DisallowMultipleComponent]
    public class HUDController : MonoBehaviour
    {
        [Header("Bar dolumları (sol kenara sabitlenmiş RectTransform)")]
        [SerializeField] private RectTransform healthFill;
        [SerializeField] private RectTransform hungerFill;
        [SerializeField] private RectTransform staminaFill;
        [SerializeField] private RectTransform xpFill;

        [Header("Yazılar")]
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private TMP_Text goldText;
        [SerializeField] private TMP_Text weaponText;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private TMP_Text questText;

        private Health health;
        private PlayerStats stats;
        private PlayerProgression progression;
        private WeaponController weapons;
        private QuestManager questManager;
        private readonly StringBuilder questBuilder = new StringBuilder();
        private float nextSearchTime;

        // ---- Güncelleme paketi ----
        /// <summary>HUD'daki coin ikonu (CoinEffects uçan paraları buraya gönderir). Sahnede HUD yoksa null.</summary>
        public static RectTransform GoldIcon { get; private set; }
        private Image goldIcon;
        private float goldPulse;
        private int lastGold = -1;
        private int currentLevel = 1;
        private int currentXp;
        private int currentXpNeeded = 100;

        private void Start()
        {
            ApplyUpdatePackStyle();
            if (questText != null)
            {
                questText.text = "Görev: -";
                questText.alignment = TextAlignmentOptions.Top; // Birden çok satır aşağı doğru uzasın.
            }
            TryBindPlayer();
            TryBindQuests();
        }

        private void Update()
        {
            UpdateGoldPulse();
            if ((health == null || questManager == null) && Time.unscaledTime >= nextSearchTime)
            {
                if (health == null) TryBindPlayer();
                if (questManager == null) TryBindQuests();
            }
        }

        private void OnDestroy()
        {
            if (goldIcon != null && GoldIcon == goldIcon.rectTransform) GoldIcon = null;
            Unbind();
            if (questManager != null) questManager.QuestsChanged -= OnQuestsChanged;
        }

        private void TryBindQuests()
        {
            nextSearchTime = Time.unscaledTime + 1f;
            if (questManager != null || QuestManager.Instance == null) return;
            questManager = QuestManager.Instance;
            questManager.QuestsChanged += OnQuestsChanged;
            OnQuestsChanged();
        }

        private void OnQuestsChanged()
        {
            if (questText == null || questManager == null) return;

            QuestProgress tracked = questManager.GetTrackedQuest();
            if (tracked == null)
            {
                questText.text = "Görev: -";
                return;
            }

            questBuilder.Clear();
            questBuilder.Append("<b>").Append(tracked.Quest.Title).Append("</b>");
            if (tracked.State == QuestState.ReadyToTurnIn)
            {
                questBuilder.Append("\n<size=80%>• Teslim et</size>");
            }
            else
            {
                for (int i = 0; i < tracked.Quest.Objectives.Count; i++)
                {
                    bool done = tracked.IsObjectiveComplete(i);
                    questBuilder.Append("\n<size=80%>");
                    if (done) questBuilder.Append("<color=#8a8a80>");
                    questBuilder.Append("• ").Append(tracked.GetObjectiveText(i));
                    if (done) questBuilder.Append("</color>");
                    questBuilder.Append("</size>");
                }
            }
            questText.text = questBuilder.ToString();
        }

        private void TryBindPlayer()
        {
            nextSearchTime = Time.unscaledTime + 1f;
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) return;

            Unbind();
            health = player.GetComponent<Health>();
            stats = player.GetComponent<PlayerStats>();
            progression = player.GetComponent<PlayerProgression>();
            weapons = player.GetComponent<WeaponController>();

            if (health != null)
            {
                health.Changed += OnHealthChanged;
                OnHealthChanged(health.Current, health.Max);
            }
            if (stats != null)
            {
                stats.HungerChanged += OnHungerChanged;
                stats.StaminaChanged += OnStaminaChanged;
                OnHungerChanged(stats.Hunger, stats.MaxHunger);
                OnStaminaChanged(stats.Stamina, stats.MaxStamina);
            }
            if (progression != null)
            {
                progression.XpChanged += OnXpChanged;
                progression.LevelChanged += OnLevelChanged;
                progression.GoldChanged += OnGoldChanged;
                OnXpChanged(progression.Xp, progression.XpToNextLevel);
                OnLevelChanged(progression.Level);
                OnGoldChanged(progression.Gold);
            }
            if (weapons != null)
            {
                weapons.WeaponChanged += OnWeaponChanged;
                weapons.AmmoChanged += OnAmmoChanged;
                OnWeaponChanged(weapons.CurrentWeapon);
                OnAmmoChanged();
            }
        }

        private void Unbind()
        {
            if (health != null) health.Changed -= OnHealthChanged;
            if (stats != null)
            {
                stats.HungerChanged -= OnHungerChanged;
                stats.StaminaChanged -= OnStaminaChanged;
            }
            if (progression != null)
            {
                progression.XpChanged -= OnXpChanged;
                progression.LevelChanged -= OnLevelChanged;
                progression.GoldChanged -= OnGoldChanged;
            }
            if (weapons != null)
            {
                weapons.WeaponChanged -= OnWeaponChanged;
                weapons.AmmoChanged -= OnAmmoChanged;
            }
        }

        private void OnHealthChanged(float current, float max)
        {
            SetFill(healthFill, current / max);
            SetText(healthText, $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}");
        }

        private void OnHungerChanged(float current, float max) => SetFill(hungerFill, current / max);
        private void OnStaminaChanged(float current, float max) => SetFill(staminaFill, current / max);
        private void OnXpChanged(int xp, int needed)
        {
            SetFill(xpFill, needed > 0 ? (float)xp / needed : 1f);
            currentXp = xp;
            currentXpNeeded = needed;
            RefreshLevelText();
        }

        private void OnLevelChanged(int level)
        {
            currentLevel = level;
            RefreshLevelText();
        }

        private void RefreshLevelText()
        {
            SetText(levelText, $"Seviye {currentLevel}  <size=60%><color=#9cc4ff>{currentXp}/{currentXpNeeded} XP</color></size>");
        }

        private void OnGoldChanged(int gold)
        {
            SetText(goldText, goldIcon != null ? gold.ToString() : $"Altın: {gold}");
            if (lastGold >= 0 && gold > lastGold) goldPulse = 1f;
            lastGold = gold;
        }

        // ---------------- Güncelleme paketi: görünüm ----------------

        private void ApplyUpdatePackStyle()
        {
            foreach (TMP_Text text in GetComponentsInChildren<TMP_Text>(true))
            {
                UIStyle.ApplyFont(text, text == levelText || text == weaponText || UIStyle.LooksBold(text));
                if (text.text == "Stamina")
                {
                    text.text = "Dayanıklılık";
                    text.enableAutoSizing = true;
                    text.fontSizeMin = 12f;
                    text.fontSizeMax = Mathf.Max(14f, text.fontSize);
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                }
            }

            if (goldText != null && goldIcon == null)
            {
                GameObject go = new GameObject("GoldIcon", typeof(RectTransform), typeof(Image));
                go.layer = goldText.gameObject.layer;
                RectTransform rect = (RectTransform)go.transform;
                rect.SetParent(goldText.rectTransform, false);
                rect.anchorMin = new Vector2(1f, 0.5f);
                rect.anchorMax = new Vector2(1f, 0.5f);
                rect.pivot = new Vector2(1f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(30f, 30f);
                goldIcon = go.GetComponent<Image>();
                goldIcon.sprite = UIStyle.Coin;
                goldIcon.preserveAspect = true;
                goldIcon.raycastTarget = false;
                Vector4 margin = goldText.margin;
                margin.z = 38f; // Sağdan ikon kadar boşluk.
                goldText.margin = margin;
                goldText.color = UIStyle.Gold;
            }
            if (goldIcon != null) GoldIcon = goldIcon.rectTransform;
        }

        private void UpdateGoldPulse()
        {
            if (goldIcon == null) return;
            if (GoldIcon == null) GoldIcon = goldIcon.rectTransform;
            goldPulse = Mathf.MoveTowards(goldPulse, 0f, Time.unscaledDeltaTime * 3f);
            float scale = 1f + 0.35f * Mathf.Sin(goldPulse * Mathf.PI);
            goldIcon.rectTransform.localScale = new Vector3(scale, scale, 1f);
            if (goldText != null) goldText.color = Color.Lerp(UIStyle.Gold, Color.white, goldPulse * 0.8f);
        }

        private void OnWeaponChanged(WeaponData weapon)
        {
            SetText(weaponText, weapon != null ? weapon.DisplayName : "Silah yok");
        }

        private void OnAmmoChanged()
        {
            WeaponData weapon = weapons != null ? weapons.CurrentWeapon : null;
            if (weapon == null || !weapon.IsRanged)
            {
                SetText(ammoText, "");
                return;
            }

            SetText(ammoText, weapons.IsReloading
                ? "Şarjör değiştiriliyor..."
                : $"{weapons.CurrentMagazine} / {weapons.ReserveAmmo}");
        }

        private static void SetFill(RectTransform fill, float value)
        {
            if (fill == null) return;
            Vector2 max = fill.anchorMax;
            max.x = Mathf.Clamp01(value);
            fill.anchorMax = max;
        }

        private static void SetText(TMP_Text label, string value)
        {
            if (label != null) label.text = value;
        }
    }
}
