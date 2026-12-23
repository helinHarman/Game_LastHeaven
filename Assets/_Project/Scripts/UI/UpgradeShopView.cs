using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Atölye penceresinin GÖRÜNÜMÜ: çerçeve, başlık, altın kutusu, kaydırılabilir liste ve mesaj satırı.
    /// Sadece çizer; ne satıldığını ve satın almayı UpgradeShopUI, tek tek kartları UpgradeShopCard yönetir.
    /// Bir nesneye eklenmez; UpgradeShopUI kodla kurar.
    /// </summary>
    public class UpgradeShopView
    {
        private const int SortingOrder = 45;

        private readonly Canvas canvas;
        private readonly Color headerColor;
        private RectTransform listContent;
        private ScrollRect scroll;
        private TMP_Text title;
        private TMP_Text gold;
        private TMP_Text level;
        private TMP_Text message;

        public UpgradeShopView(Transform parent, Color headerColor, Action onClose)
        {
            this.headerColor = headerColor;
            canvas = MenuFactory.CreateCanvas(parent, "ShopCanvas", SortingOrder);
            canvas.overrideSorting = true; // GameplayUI'nin içinde ama her şeyin üstünde çizilsin.
            Image overlay = MenuFactory.CreateOverlay(canvas.transform, "Overlay", new Color(0f, 0f, 0f, 0.6f));

            Image panelImage = MenuFactory.CreateImage("ShopPanel", overlay.transform, MenuFactory.PanelColor, true);
            panelImage.sprite = UIStyle.RoundedPanel;
            panelImage.type = Image.Type.Sliced;
            Outline outline = panelImage.gameObject.AddComponent<Outline>();
            outline.effectColor = UIStyle.FrameColor;
            outline.effectDistance = new Vector2(4f, -4f);
            RectTransform shopPanel = panelImage.rectTransform;
            shopPanel.anchorMin = shopPanel.anchorMax = shopPanel.pivot = new Vector2(0.5f, 0.5f);
            shopPanel.sizeDelta = new Vector2(1200f, 880f);

            BuildHeader(shopPanel, onClose);
            BuildList(shopPanel);
            BuildMessage(shopPanel);
            canvas.gameObject.SetActive(false);
        }

        private void BuildHeader(RectTransform shopPanel, Action onClose)
        {
            Image header = MenuFactory.CreateImage("Header", shopPanel, new Color(0.16f, 0.12f, 0.07f, 1f), false);
            header.sprite = UIStyle.RoundedPanel;
            header.type = Image.Type.Sliced;
            RectTransform headerRect = header.rectTransform;
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.offsetMin = new Vector2(16f, -120f);
            headerRect.offsetMax = new Vector2(-16f, -16f);

            title = MenuFactory.CreateText(headerRect, "Title", "ATÖLYE", 56, TextAlignmentOptions.Left, UIStyle.Gold, 0f);
            UIStyle.ApplyFont(title, true);
            Place(title.rectTransform, new Vector2(0f, 0f), new Vector2(0.55f, 1f), new Vector2(28f, 8f), new Vector2(0f, -8f));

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

            gold = MenuFactory.CreateText(goldBox.rectTransform, "Gold", "0", 38, TextAlignmentOptions.Left, UIStyle.Gold, 0f);
            UIStyle.ApplyFont(gold, true);
            Place(gold.rectTransform, new Vector2(0f, 0.35f), new Vector2(1f, 1f), new Vector2(66f, 0f), new Vector2(-10f, 0f));
            level = MenuFactory.CreateText(goldBox.rectTransform, "Level", "Seviye 1", 20, TextAlignmentOptions.Left, MenuFactory.MutedColor, 0f);
            Place(level.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.4f), new Vector2(66f, 4f), new Vector2(-10f, 0f));

            Button close = MenuFactory.CreateButton(headerRect, "X", onClose, 64f);
            RectTransform closeRect = (RectTransform)close.transform;
            Place(closeRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-16f, 0f);
            closeRect.sizeDelta = new Vector2(64f, 64f);
            close.GetComponent<Image>().color = new Color(0.45f, 0.16f, 0.13f, 1f);
        }

        private void BuildList(RectTransform shopPanel)
        {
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
        }

        private void BuildMessage(RectTransform shopPanel)
        {
            message = MenuFactory.CreateText(shopPanel, "Message", "", 26, TextAlignmentOptions.Center, Color.white, 0f);
            Place(message.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 18f), new Vector2(-24f, 66f));
        }

        // ---------------- UpgradeShopUI'ın kullandıkları ----------------

        public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;

        /// <summary>Kartların ekleneceği kaydırılabilir alan.</summary>
        public Transform ListContent => listContent;

        public void Show(string shopName)
        {
            title.text = shopName.ToUpperInvariant();
            canvas.gameObject.SetActive(true);
            scroll.verticalNormalizedPosition = 1f;
        }

        public void Hide()
        {
            if (canvas != null) canvas.gameObject.SetActive(false);
        }

        public void SetWallet(int goldAmount, int playerLevel)
        {
            gold.text = goldAmount.ToString();
            level.text = $"Seviye {playerLevel}";
        }

        public void SetMessage(string text, Color color)
        {
            if (message == null) return;
            message.text = text;
            message.color = color;
        }

        public void ClearList()
        {
            foreach (Transform child in listContent) UnityEngine.Object.Destroy(child.gameObject);
        }

        /// <summary>Listeye altı çizgili bir bölüm başlığı ekler.</summary>
        public void AddHeader(string text)
        {
            RectTransform rect = MenuFactory.CreateRect("Header_" + text, listContent);
            MenuFactory.SetHeight(rect.gameObject, 54f);
            TMP_Text label = MenuFactory.CreateText(rect, "Label", text, 30, TextAlignmentOptions.BottomLeft, headerColor, 0f);
            UIStyle.ApplyFont(label, true);
            Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 8f), Vector2.zero);
            Image line = MenuFactory.CreateImage("Line", rect, UIStyle.FrameColor, false);
            Place(line.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(8f, 0f), new Vector2(0f, 3f));
        }

        internal static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}
