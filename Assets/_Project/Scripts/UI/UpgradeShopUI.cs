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
    /// Bu sınıf pencereyi açıp kapatır ve satın almayı yapar. Görünüm iki yardımcıda:
    /// UpgradeShopView (pencere) ve UpgradeShopCard (listedeki tek kart).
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

        private readonly List<UpgradeShopCard> cards = new List<UpgradeShopCard>();
        private UpgradeShopView view;
        private UpgradeStation station;
        private PlayerInteractor interactor;
        private PlayerUpgrades upgrades;
        private PlayerProgression progression;
        private PlayerInventory inventory;
        private InputReader input;

        public bool IsOpen => view != null && view.IsOpen;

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
            view = new UpgradeShopView(transform, headerColor, Close);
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

        // ---------------- Aç / kapat ----------------

        public void Open(UpgradeStation target, PlayerInteractor by)
        {
            GameManager gm = GameManager.Instance;
            if (target == null || by == null || view == null || gm == null || gm.CurrentState != GameState.Playing) return;

            Unbind();
            station = target;
            interactor = by;
            upgrades = by.GetComponent<PlayerUpgrades>();
            progression = by.GetComponent<PlayerProgression>();
            inventory = by.Inventory;
            if (progression != null) progression.GoldChanged += OnGoldChanged;
            if (upgrades != null) upgrades.Changed += Refresh;

            MenuFactory.EnsureEventSystem();
            BuildCards();
            view.SetMessage("", okColor);
            view.Show(station.DisplayName);
            gm.SetState(GameState.InGameMenu);
            Refresh();
            if (cards.Count > 0) MenuNavigator.FocusFirst(cards[0].Button);
        }

        public void Close()
        {
            if (view != null) view.Hide();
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
                view.Hide();
                Unbind();
            }
        }

        private void OnGoldChanged(int gold) => Refresh();

        // ---------------- Kartlar ----------------

        private void BuildCards()
        {
            view.ClearList();
            cards.Clear();

            if (upgrades != null && upgrades.Upgrades.Count > 0)
            {
                view.AddHeader("KARAKTER GELİŞTİRMELERİ");
                foreach (UpgradeData upgrade in upgrades.Upgrades)
                {
                    if (upgrade != null) AddCard(upgrade, null);
                }
            }
            if (station != null && station.Offers.Count > 0)
            {
                view.AddHeader("SATILIK EŞYALAR");
                foreach (UpgradeStation.ShopOffer offer in station.Offers)
                {
                    if (offer != null && offer.item != null) AddCard(null, offer);
                }
            }
        }

        private void AddCard(UpgradeData upgrade, UpgradeStation.ShopOffer offer)
        {
            cards.Add(new UpgradeShopCard(view.ListContent, upgrade, offer, OnBuyClicked));
        }

        private void Refresh()
        {
            if (station == null) return;
            int gold = progression != null ? progression.Gold : 0;
            int level = progression != null ? progression.Level : 1;
            view.SetWallet(gold, level);

            foreach (UpgradeShopCard card in cards)
            {
                if (card.Upgrade != null) card.ShowUpgrade(upgrades, okColor, missingColor);
                else if (card.Offer != null) card.ShowOffer(gold, level, missingColor);
            }
        }

        // ---------------- Satın alma ----------------

        private void OnBuyClicked(UpgradeShopCard card)
        {
            if (card.Upgrade != null)
            {
                if (upgrades == null) return;
                bool ok = upgrades.CanBuy(card.Upgrade, out _);
                view.SetMessage(upgrades.Buy(card.Upgrade), ok ? okColor : missingColor);
            }
            else if (card.Offer != null)
            {
                BuyOffer(card.Offer);
            }
            Refresh();
        }

        private void BuyOffer(UpgradeStation.ShopOffer offer)
        {
            if (progression == null || inventory == null) return;
            if (progression.Level < offer.requiredPlayerLevel)
            {
                view.SetMessage($"Seviye {offer.requiredPlayerLevel} gerekli", missingColor);
                return;
            }
            if (inventory.Inventory.SpaceFor(offer.item) < offer.amount)
            {
                view.SetMessage("Çantada yer yok", missingColor);
                return;
            }
            if (!progression.TrySpendGold(offer.price))
            {
                view.SetMessage("Altın yetmedi", missingColor);
                return;
            }
            inventory.Collect(offer.item, offer.amount);
            GameEvents.RaiseQuestSignal(PlayerUpgrades.PurchaseSignal);
            view.SetMessage($"Satın alındı: {offer.item.DisplayName} x{offer.amount}", okColor);
        }
    }
}
