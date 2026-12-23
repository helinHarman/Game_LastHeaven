using System.Collections.Generic;
using LastHaven.Audio;
using LastHaven.Core;
using LastHaven.InventorySystem;
using LastHaven.Player;
using LastHaven.Progression;
using LastHaven.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Atölye (mağaza) penceresi: üstte karakter geliştirmeleri, altta satılık eşyalar. Her satırda fiyatlı "Al" düğmesi.
    /// ESC veya X ile kapanır.
    ///
    /// Güncelleme paketi: pencere baştan tasarlandı ve artık KODLA kuruluyor (MenuFactory + UIStyle):
    /// Pixelify Sans font, yuvarlak köşeli kartlar, eşya ikonları, coin ikonlu fiyat düğmeleri, kaydırılabilir liste,
    /// üstte altın ve seviye göstergesi. Sahnedeki eski panel (Phase 8) gizlenir; Inspector'daki eski alanlar
    /// sadece uyumluluk için duruyor, doldurmana gerek yok.
    ///
    /// Konum: GameplayUI canvas'ı ("Create Phase 8 Content" aracı bileşeni ekler).
    /// </summary>
    [DisallowMultipleComponent]
    public class UpgradeShopUI : MonoBehaviour
    {
        public static UpgradeShopUI Instance { get; private set; }

#pragma warning disable 0414, 0649 // Eski alanlar sahnede kayıtlı; sadece uyumluluk için duruyor.
        [Header("Eski panel (Phase 8) - güncelleme paketiyle kullanılmıyor, gizlenir")]
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text goldText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private RectTransform content;
        [SerializeField] private RectTransform rowTemplate;
        [SerializeField, Min(20f)] private float rowHeight = 64f;
        [SerializeField] private Button closeButton;
#pragma warning restore 0414, 0649

        [Header("Renkler")]
        [SerializeField] private Color okColor = new Color(0.6f, 0.9f, 0.55f, 1f);
        [SerializeField] private Color missingColor = new Color(1f, 0.5f, 0.45f, 1f);
        [SerializeField] private Color headerColor = new Color(1f, 0.8f, 0.4f, 1f);

        private const int SortingOrder = 45;
        private const float CardHeight = 104f;

        private class Row
        {
            public RectTransform rect;
            public TMP_Text nameText, infoText, priceText;
            public Button button;
            public Image buttonImage, coinIcon;
            public UpgradeData upgrade;
            public UpgradeStation.ShopOffer offer;
        }

        private readonly List<Row> rows = new List<Row>();
        private UpgradeStation station;
        private PlayerInteractor interactor;
        private PlayerUpgrades upgrades;
        private PlayerProgression progression;
        private PlayerInventory inventory;
        private InputReader input;

        // Yeni arayüz
        private Canvas shopCanvas;
        private RectTransform listContent;
        private ScrollRect scroll;
        private TMP_Text shopTitle;
        private TMP_Text shopGold;
        private TMP_Text shopLevel;
        private TMP_Text shopMessage;

        public bool IsOpen => shopCanvas != null && shopCanvas.gameObject.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            if (panel != null) panel.SetActive(false); // Eski Phase 8 paneli.
            if (rowTemplate != null) rowTemplate.gameObject.SetActive(false);
            BuildShopUI();
        }

        private void Start()
        {
            input = GameManager.Instance != null ? GameManager.Instance.Input : null;
            if (input != null) input.PausePressed += OnPausePressed;
            GameManager.StateChanged += OnGameStateChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (input != null) input.PausePressed -= OnPausePressed;
            GameManager.StateChanged -= OnGameStateChanged;
            Unbind();
        }

        // ---------------- Arayüzü kur ----------------

        private void BuildShopUI()
        {
            shopCanvas = MenuFactory.CreateCanvas(transform, "ShopCanvas", SortingOrder);
            shopCanvas.overrideSorting = true; // GameplayUI'nin içinde ama her şeyin üstünde çizilsin.
            Image overlay = MenuFactory.CreateOverlay(shopCanvas.transform, "Overlay", new Color(0f, 0f, 0f, 0.6f));

            Image panelImage = MenuFactory.CreateImage("ShopPanel", overlay.transform, MenuFactory.PanelColor, true);
            panelImage.sprite = UIStyle.RoundedPanel;
            panelImage.type = Image.Type.Sliced;
            Outline outline = panelImage.gameObject.AddComponent<Outline>();
            outline.effectColor = UIStyle.FrameColor;
            outline.effectDistance = new Vector2(4f, -4f);
            RectTransform shopPanel = panelImage.rectTransform;
            shopPanel.anchorMin = shopPanel.anchorMax = shopPanel.pivot = new Vector2(0.5f, 0.5f);
            shopPanel.sizeDelta = new Vector2(1200f, 880f);

            // ---- Başlık şeridi ----
            Image header = MenuFactory.CreateImage("Header", shopPanel, new Color(0.16f, 0.12f, 0.07f, 1f), false);
            header.sprite = UIStyle.RoundedPanel;
            header.type = Image.Type.Sliced;
            RectTransform headerRect = header.rectTransform;
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.offsetMin = new Vector2(16f, -120f);
            headerRect.offsetMax = new Vector2(-16f, -16f);

            shopTitle = MenuFactory.CreateText(headerRect, "Title", "ATÖLYE", 56, TextAlignmentOptions.Left, UIStyle.Gold, 0f);
            UIStyle.ApplyFont(shopTitle, true);
            Place(shopTitle.rectTransform, new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(28f, 8f), new Vector2(0f, -8f));

            TMP_Text subtitle = MenuFactory.CreateText(headerRect, "Subtitle", "Altınla kendini geliştir, malzeme ve silah al", 22,
                                                       TextAlignmentOptions.BottomLeft, MenuFactory.MutedColor, 0f);
            Place(subtitle.rectTransform, new Vector2(0f, 0f), new Vector2(0.6f, 0.4f), new Vector2(30f, 8f), Vector2.zero);

            // Altın ve seviye kutusu
            Image goldBox = MenuFactory.CreateImage("GoldBox", headerRect, new Color(0f, 0f, 0f, 0.35f), false);
            goldBox.sprite = UIStyle.RoundedPanel;
            goldBox.type = Image.Type.Sliced;
            Place(goldBox.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            goldBox.rectTransform.pivot = new Vector2(1f, 0.5f);
            goldBox.rectTransform.anchoredPosition = new Vector2(-96f, 0f);
            goldBox.rectTransform.sizeDelta = new Vector2(300f, 76f);

            Image coin = MenuFactory.CreateImage("Coin", goldBox.rectTransform, Color.white, false);
            coin.sprite = UIStyle.Coin;
            Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            coin.rectTransform.anchoredPosition = new Vector2(38f, 6f);
            coin.rectTransform.sizeDelta = new Vector2(40f, 40f);

            shopGold = MenuFactory.CreateText(goldBox.rectTransform, "Gold", "0", 38, TextAlignmentOptions.Left, UIStyle.Gold, 0f);
            UIStyle.ApplyFont(shopGold, true);
            Place(shopGold.rectTransform, new Vector2(0f, 0.35f), new Vector2(1f, 1f), new Vector2(66f, 0f), new Vector2(-10f, 0f));
            shopLevel = MenuFactory.CreateText(goldBox.rectTransform, "Level", "Seviye 1", 20, TextAlignmentOptions.Left, MenuFactory.MutedColor, 0f);
            Place(shopLevel.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.4f), new Vector2(66f, 4f), new Vector2(-10f, 0f));

            Button close = MenuFactory.CreateButton(headerRect, "X", Close, 64f);
            RectTransform closeRect = (RectTransform)close.transform;
            Place(closeRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-16f, 0f);
            closeRect.sizeDelta = new Vector2(64f, 64f);
            close.GetComponent<Image>().color = new Color(0.45f, 0.16f, 0.13f, 1f);

            // ---- Kaydırılabilir liste ----
            RectTransform viewport = MenuFactory.CreateRect("Viewport", shopPanel);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(24f, 76f);
            viewport.offsetMax = new Vector2(-24f, -132f);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image viewportHit = viewport.gameObject.AddComponent<Image>();
            viewportHit.color = new Color(0f, 0f, 0f, 0.001f); // Fare tekerleği için tıklanabilir alan.

            listContent = MenuFactory.CreateRect("Content", viewport);
            listContent.anchorMin = new Vector2(0f, 1f);
            listContent.anchorMax = new Vector2(1f, 1f);
            listContent.pivot = new Vector2(0.5f, 1f);
            listContent.offsetMin = Vector2.zero;
            listContent.offsetMax = Vector2.zero;
            VerticalLayoutGroup listLayout = MenuFactory.AddVerticalLayout(listContent.gameObject, 4, 10f);
            listLayout.padding = new RectOffset(4, 16, 4, 12);
            ContentSizeFitter fitter = listContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = listContent;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            // ---- Mesaj satırı ----
            shopMessage = MenuFactory.CreateText(shopPanel, "Message", "", 26, TextAlignmentOptions.Center, okColor, 0f);
            Place(shopMessage.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 18f), new Vector2(-24f, 66f));

            shopCanvas.gameObject.SetActive(false);
        }

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        // ---------------- Aç / kapat ----------------

        public void Open(UpgradeStation target, PlayerInteractor by)
        {
            GameManager gm = GameManager.Instance;
            if (target == null || by == null || shopCanvas == null || gm == null || gm.CurrentState != GameState.Playing) return;

            Unbind();
            station = target;
            interactor = by;
            upgrades = by.GetComponent<PlayerUpgrades>();
            progression = by.GetComponent<PlayerProgression>();
            inventory = by.Inventory;
            if (progression != null) progression.GoldChanged += OnGoldChanged;
            if (upgrades != null) upgrades.Changed += Refresh;

            MenuFactory.EnsureEventSystem();
            BuildRows();
            SetMessage("", okColor);
            shopTitle.text = station.DisplayName.ToUpperInvariant();
            shopCanvas.gameObject.SetActive(true);
            scroll.verticalNormalizedPosition = 1f;
            gm.SetState(GameState.InGameMenu);
            Refresh();
            if (rows.Count > 0) MenuNavigator.FocusFirst(rows[0].button);
        }

        public void Close()
        {
            if (shopCanvas != null) shopCanvas.gameObject.SetActive(false);
            Unbind();
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.InGameMenu) gm.SetState(GameState.Playing);
            if (interactor != null) interactor.RefreshFocus();
            interactor = null;
        }

        private void Unbind()
        {
            if (progression != null) progression.GoldChanged -= OnGoldChanged;
            if (upgrades != null) upgrades.Changed -= Refresh;
            progression = null;
            upgrades = null;
            inventory = null;
            station = null;
        }

        private void OnPausePressed()
        {
            if (IsOpen) Close();
        }

        private void OnGameStateChanged(GameState oldState, GameState newState)
        {
            if (newState != GameState.InGameMenu && IsOpen)
            {
                shopCanvas.gameObject.SetActive(false);
                Unbind();
            }
        }

        private void OnGoldChanged(int gold) => Refresh();

        // ---------------- Satırlar ----------------

        private void BuildRows()
        {
            foreach (Transform child in listContent) Destroy(child.gameObject);
            rows.Clear();

            if (upgrades != null && upgrades.Upgrades.Count > 0)
            {
                AddHeader("KARAKTER GELİŞTİRMELERİ");
                foreach (UpgradeData upgrade in upgrades.Upgrades)
                {
                    if (upgrade != null) AddCard(upgrade, null);
                }
            }
            if (station != null && station.Offers.Count > 0)
            {
                AddHeader("SATILIK EŞYALAR");
                foreach (UpgradeStation.ShopOffer offer in station.Offers)
                {
                    if (offer != null && offer.item != null) AddCard(null, offer);
                }
            }
        }

        private void AddHeader(string text)
        {
            RectTransform rect = MenuFactory.CreateRect("Header_" + text, listContent);
            MenuFactory.SetHeight(rect.gameObject, 54f);
            TMP_Text label = MenuFactory.CreateText(rect, "Label", text, 30, TextAlignmentOptions.BottomLeft, headerColor, 0f);
            UIStyle.ApplyFont(label, true);
            Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 8f), Vector2.zero);
            Image line = MenuFactory.CreateImage("Line", rect, UIStyle.FrameColor, false);
            Place(line.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(8f, 0f), new Vector2(0f, 3f));
        }

        private void AddCard(UpgradeData upgrade, UpgradeStation.ShopOffer offer)
        {
            Image card = MenuFactory.CreateImage("Card", listContent, UIStyle.CardColor, false);
            card.sprite = UIStyle.RoundedPanel;
            card.type = Image.Type.Sliced;
            RectTransform rect = card.rectTransform;
            MenuFactory.SetHeight(rect.gameObject, CardHeight);

            // Sol: ikon ya da rozet
            Image badge = MenuFactory.CreateImage("Badge", rect, BadgeColor(upgrade), false);
            badge.sprite = UIStyle.RoundedPanel;
            badge.type = Image.Type.Sliced;
            Place(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            badge.rectTransform.pivot = new Vector2(0f, 0.5f);
            badge.rectTransform.anchoredPosition = new Vector2(16f, 0f);
            badge.rectTransform.sizeDelta = new Vector2(76f, 76f);
            if (offer != null && offer.item.Icon != null)
            {
                Image icon = MenuFactory.CreateImage("Icon", badge.rectTransform, Color.white, false);
                icon.sprite = offer.item.Icon;
                icon.preserveAspect = true;
                MenuFactory.Stretch(icon.rectTransform, 10f);
            }
            else
            {
                TMP_Text badgeText = MenuFactory.CreateText(badge.rectTransform, "BadgeText", BadgeLabel(upgrade), 24,
                                                            TextAlignmentOptions.Center, Color.white, 0f);
                UIStyle.ApplyFont(badgeText, true);
                MenuFactory.Stretch(badgeText.rectTransform, 2f);
            }

            // Orta: ad ve açıklama
            TMP_Text nameText = MenuFactory.CreateText(rect, "Name", "", 30, TextAlignmentOptions.BottomLeft, MenuFactory.TextColor, 0f);
            UIStyle.ApplyFont(nameText, true);
            Place(nameText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(110f, 0f), new Vector2(-260f, -10f));
            TMP_Text infoText = MenuFactory.CreateText(rect, "Info", "", 21, TextAlignmentOptions.TopLeft, MenuFactory.MutedColor, 0f);
            infoText.textWrappingMode = TextWrappingModes.Normal;
            Place(infoText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(110f, 6f), new Vector2(-260f, -4f));

            // Sağ: fiyat düğmesi (coin ikonlu)
            Row row = new Row { rect = rect, nameText = nameText, infoText = infoText, upgrade = upgrade, offer = offer };
            Button button = MenuFactory.CreateButton(rect, "Buy", () => OnBuyClicked(row), 64f);
            RectTransform buttonRect = (RectTransform)button.transform;
            Place(buttonRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            buttonRect.pivot = new Vector2(1f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(-18f, 0f);
            buttonRect.sizeDelta = new Vector2(220f, 66f);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.offsetMin = new Vector2(44f, 4f);
            UIStyle.ApplyFont(label, true);

            Image coin = MenuFactory.CreateImage("Coin", buttonRect, Color.white, false);
            coin.sprite = UIStyle.Coin;
            Place(coin.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            coin.rectTransform.anchoredPosition = new Vector2(34f, 0f);
            coin.rectTransform.sizeDelta = new Vector2(32f, 32f);

            row.button = button;
            row.buttonImage = button.GetComponent<Image>();
            row.priceText = label;
            row.coinIcon = coin;
            rows.Add(row);
        }

        private static Color BadgeColor(UpgradeData upgrade)
        {
            if (upgrade == null) return new Color(0.22f, 0.23f, 0.24f, 1f);
            switch (upgrade.Stat)
            {
                case UpgradeStat.MaxHealth: return new Color(0.62f, 0.17f, 0.15f, 1f);
                case UpgradeStat.MaxStamina: return new Color(0.3f, 0.55f, 0.2f, 1f);
                case UpgradeStat.MoveSpeed: return new Color(0.2f, 0.42f, 0.62f, 1f);
                default: return new Color(0.66f, 0.42f, 0.12f, 1f);
            }
        }

        private static string BadgeLabel(UpgradeData upgrade)
        {
            if (upgrade == null) return "?";
            switch (upgrade.Stat)
            {
                case UpgradeStat.MaxHealth: return "CAN";
                case UpgradeStat.MaxStamina: return "DAY";
                case UpgradeStat.MoveSpeed: return "HIZ";
                default: return "GÜÇ";
            }
        }

        // ---------------- Görünüm ----------------

        private void Refresh()
        {
            if (station == null) return;
            int gold = progression != null ? progression.Gold : 0;
            int level = progression != null ? progression.Level : 1;
            shopGold.text = gold.ToString();
            shopLevel.text = $"Seviye {level}";

            foreach (Row row in rows)
            {
                if (row.upgrade != null) RefreshUpgradeRow(row);
                else if (row.offer != null) RefreshOfferRow(row, gold, level);
            }
        }

        private string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        private void RefreshUpgradeRow(Row row)
        {
            UpgradeData upgrade = row.upgrade;
            int current = upgrades != null ? upgrades.GetLevel(upgrade) : 0;
            UpgradeLevel next = upgrade.GetLevel(current + 1);
            row.nameText.text = $"{upgrade.DisplayName}  <size=70%><color=#{Hex(MenuFactory.MutedColor)}>Sv {current}/{upgrade.MaxLevel}</color></size>";

            string reason = "";
            bool canBuy = upgrades != null && upgrades.CanBuy(upgrade, out reason);
            string now = current > 0 ? upgrade.FormatBonus(upgrade.BonusAt(current)) : "yok";
            if (next == null)
            {
                row.infoText.text = $"{upgrade.Description}\nŞu an: {now}  <color=#{Hex(okColor)}>(en yüksek seviye)</color>";
            }
            else
            {
                string tail = canBuy ? "" : $"  <color=#{Hex(missingColor)}>{reason}</color>";
                row.infoText.text = $"{upgrade.Description}\nŞu an: {now}  >  <color=#{Hex(okColor)}>{upgrade.FormatBonus(next.totalBonus)}</color>{tail}";
            }
            SetButton(row, next != null ? next.goldCost.ToString() : "TAMAM", canBuy, next != null);
        }

        private void RefreshOfferRow(Row row, int gold, int level)
        {
            UpgradeStation.ShopOffer offer = row.offer;
            row.nameText.text = offer.amount > 1 ? $"{offer.item.DisplayName}  <size=70%>x{offer.amount}</size>" : offer.item.DisplayName;
            string reason = level < offer.requiredPlayerLevel ? $"Seviye {offer.requiredPlayerLevel} gerekli"
                          : gold < offer.price ? $"{offer.price - gold} altın eksik" : "";
            string description = offer.item.Description;
            row.infoText.text = reason.Length > 0
                ? $"{description}\n<color=#{Hex(missingColor)}>{reason}</color>"
                : description;
            SetButton(row, offer.price.ToString(), reason.Length == 0, true);
        }

        /// <summary>
        /// Alınamayan satır gri görünür ama seçilebilir kalır: gamepad/klavyeyle liste gezilebilsin.
        /// Basılırsa OnBuyClicked neden alınamadığını yazar.
        /// </summary>
        private void SetButton(Row row, string label, bool canBuy, bool showCoin)
        {
            row.priceText.text = label;
            row.priceText.color = canBuy ? MenuFactory.TextColor : new Color(0.75f, 0.72f, 0.68f, 1f);
            row.buttonImage.color = canBuy ? new Color(0.36f, 0.55f, 0.24f, 1f) : new Color(0.3f, 0.3f, 0.3f, 1f);
            row.coinIcon.enabled = showCoin;
            row.priceText.rectTransform.offsetMin = new Vector2(showCoin ? 44f : 4f, 4f);
        }

        // ---------------- Satın alma ----------------

        private void OnBuyClicked(Row row)
        {
            if (row.upgrade != null)
            {
                if (upgrades == null) return;
                bool ok = upgrades.CanBuy(row.upgrade, out _);
                SetMessage(upgrades.Buy(row.upgrade), ok ? okColor : missingColor);
            }
            else if (row.offer != null)
            {
                BuyOffer(row.offer);
            }
            Refresh();
        }

        private void BuyOffer(UpgradeStation.ShopOffer offer)
        {
            if (progression == null || inventory == null) return;
            if (progression.Level < offer.requiredPlayerLevel)
            {
                SetMessage($"Seviye {offer.requiredPlayerLevel} gerekli", missingColor);
                return;
            }
            if (inventory.Inventory.SpaceFor(offer.item) < offer.amount)
            {
                SetMessage("Çantada yer yok", missingColor);
                return;
            }
            if (!progression.TrySpendGold(offer.price))
            {
                SetMessage("Altın yetmedi", missingColor);
                return;
            }
            inventory.Collect(offer.item, offer.amount);
            GameEvents.RaiseQuestSignal(PlayerUpgrades.PurchaseSignal);
            SetMessage($"Satın alındı: {offer.item.DisplayName} x{offer.amount}", okColor);
        }

        private void SetMessage(string text, Color color)
        {
            if (shopMessage == null) return;
            shopMessage.text = text;
            shopMessage.color = color;
        }
    }
}
