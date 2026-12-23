using System;
using LastHaven.Progression;
using LastHaven.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Atölye listesindeki TEK kart: ikon, ad, açıklama ve fiyat düğmesi.
    /// Ya bir geliştirmeyi (Upgrade) ya da satılık bir eşyayı (Offer) gösterir; diğeri null olur.
    /// Satın almayı kendisi yapmaz, düğmeye basılınca UpgradeShopUI'a haber verir.
    /// </summary>
    public class UpgradeShopCard
    {
        private const float CardHeight = 104f;

        private TMP_Text nameText;
        private TMP_Text infoText;
        private TMP_Text priceText;
        private Image buttonImage;
        private Image coinIcon;

        public UpgradeData Upgrade { get; }
        public UpgradeStation.ShopOffer Offer { get; }
        public Button Button { get; private set; }

        public UpgradeShopCard(Transform parent, UpgradeData upgrade, UpgradeStation.ShopOffer offer, Action<UpgradeShopCard> onBuy)
        {
            Upgrade = upgrade;
            Offer = offer;

            Image card = MenuFactory.CreateImage("Card", parent, UIStyle.CardColor, false);
            card.sprite = UIStyle.RoundedPanel;
            card.type = Image.Type.Sliced;
            RectTransform rect = card.rectTransform;
            MenuFactory.SetHeight(rect.gameObject, CardHeight);

            BuildBadge(rect);
            BuildTexts(rect);
            BuildButton(rect, onBuy);
        }

        private void BuildBadge(RectTransform rect)
        {
            Image badge = MenuFactory.CreateImage("Badge", rect, BadgeColor(Upgrade), false);
            badge.sprite = UIStyle.RoundedPanel;
            badge.type = Image.Type.Sliced;
            UpgradeShopView.Place(badge.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            badge.rectTransform.pivot = new Vector2(0f, 0.5f);
            badge.rectTransform.anchoredPosition = new Vector2(16f, 0f);
            badge.rectTransform.sizeDelta = new Vector2(76f, 76f);
            if (Offer != null && Offer.item.Icon != null)
            {
                Image icon = MenuFactory.CreateImage("Icon", badge.rectTransform, Color.white, false);
                icon.sprite = Offer.item.Icon;
                icon.preserveAspect = true;
                MenuFactory.Stretch(icon.rectTransform, 10f);
            }
            else
            {
                TMP_Text badgeText = MenuFactory.CreateText(badge.rectTransform, "BadgeText", BadgeLabel(Upgrade), 24,
                                                            TextAlignmentOptions.Center, Color.white, 0f);
                UIStyle.ApplyFont(badgeText, true);
                MenuFactory.Stretch(badgeText.rectTransform, 2f);
            }
        }

        private void BuildTexts(RectTransform rect)
        {
            nameText = MenuFactory.CreateText(rect, "Name", "", 30, TextAlignmentOptions.BottomLeft, MenuFactory.TextColor, 0f);
            UIStyle.ApplyFont(nameText, true);
            UpgradeShopView.Place(nameText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 1f), new Vector2(110f, 0f), new Vector2(-260f, -10f));
            infoText = MenuFactory.CreateText(rect, "Info", "", 21, TextAlignmentOptions.TopLeft, MenuFactory.MutedColor, 0f);
            infoText.textWrappingMode = TextWrappingModes.Normal;
            UpgradeShopView.Place(infoText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(110f, 6f), new Vector2(-260f, -4f));
        }

        private void BuildButton(RectTransform rect, Action<UpgradeShopCard> onBuy)
        {
            Button = MenuFactory.CreateButton(rect, "Buy", () => onBuy(this), 64f);
            RectTransform buttonRect = (RectTransform)Button.transform;
            UpgradeShopView.Place(buttonRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            buttonRect.pivot = new Vector2(1f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(-18f, 0f);
            buttonRect.sizeDelta = new Vector2(220f, 66f);
            priceText = Button.GetComponentInChildren<TMP_Text>(true);
            priceText.alignment = TextAlignmentOptions.Center;
            priceText.rectTransform.offsetMin = new Vector2(44f, 4f);
            UIStyle.ApplyFont(priceText, true);

            coinIcon = MenuFactory.CreateImage("Coin", buttonRect, Color.white, false);
            coinIcon.sprite = UIStyle.Coin;
            UpgradeShopView.Place(coinIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            coinIcon.rectTransform.anchoredPosition = new Vector2(34f, 0f);
            coinIcon.rectTransform.sizeDelta = new Vector2(32f, 32f);

            buttonImage = Button.GetComponent<Image>();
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

        // ---------------- İçeriği güncelle ----------------

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Geliştirme kartını tazeler: seviye, şimdiki ve sonraki etki, fiyat.</summary>
        public void ShowUpgrade(PlayerUpgrades upgrades, Color okColor, Color missingColor)
        {
            int current = upgrades != null ? upgrades.GetLevel(Upgrade) : 0;
            UpgradeLevel next = Upgrade.GetLevel(current + 1);
            nameText.text = $"{Upgrade.DisplayName}  <size=70%><color=#{Hex(MenuFactory.MutedColor)}>Sv {current}/{Upgrade.MaxLevel}</color></size>";

            string reason = "";
            bool canBuy = upgrades != null && upgrades.CanBuy(Upgrade, out reason);
            string now = current > 0 ? Upgrade.FormatBonus(Upgrade.BonusAt(current)) : "yok";
            if (next == null)
            {
                infoText.text = $"{Upgrade.Description}\nŞu an: {now}  <color=#{Hex(okColor)}>(en yüksek seviye)</color>";
            }
            else
            {
                string tail = canBuy ? "" : $"  <color=#{Hex(missingColor)}>{reason}</color>";
                infoText.text = $"{Upgrade.Description}\nŞu an: {now}  >  <color=#{Hex(okColor)}>{Upgrade.FormatBonus(next.totalBonus)}</color>{tail}";
            }
            SetButton(next != null ? next.goldCost.ToString() : "TAMAM", canBuy, next != null);
        }

        /// <summary>Eşya kartını tazeler: miktar, açıklama, neden alınamadığı ve fiyat.</summary>
        public void ShowOffer(int gold, int level, Color missingColor)
        {
            nameText.text = Offer.amount > 1 ? $"{Offer.item.DisplayName}  <size=70%>x{Offer.amount}</size>" : Offer.item.DisplayName;
            string reason = level < Offer.requiredPlayerLevel ? $"Seviye {Offer.requiredPlayerLevel} gerekli"
                          : gold < Offer.price ? $"{Offer.price - gold} altın eksik" : "";
            string description = Offer.item.Description;
            infoText.text = reason.Length > 0
                ? $"{description}\n<color=#{Hex(missingColor)}>{reason}</color>"
                : description;
            SetButton(Offer.price.ToString(), reason.Length == 0, true);
        }

        /// <summary>
        /// Alınamayan satır gri görünür ama seçilebilir kalır: gamepad/klavyeyle liste gezilebilsin.
        /// Basılırsa UpgradeShopUI neden alınamadığını yazar.
        /// </summary>
        private void SetButton(string label, bool canBuy, bool showCoin)
        {
            priceText.text = label;
            priceText.color = canBuy ? MenuFactory.TextColor : new Color(0.75f, 0.72f, 0.68f, 1f);
            buttonImage.color = canBuy ? new Color(0.36f, 0.55f, 0.24f, 1f) : new Color(0.3f, 0.3f, 0.3f, 1f);
            coinIcon.enabled = showCoin;
            priceText.rectTransform.offsetMin = new Vector2(showCoin ? 44f : 4f, 4f);
        }
    }
}
