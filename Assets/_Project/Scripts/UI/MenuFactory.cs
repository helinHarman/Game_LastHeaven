using System;
using LastHaven.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Menüleri (ana menü, duraklatma, ayarlar, görevler, Game Over, Zafer) KODLA kuran yardımcı.
    /// Bütün menüler aynı renkleri ve yazı boyutlarını kullanır; böylece arayüz tek bir tasarım dilinde kalır.
    /// Renkleri değiştirmek istersen sadece buradaki değerleri değiştir.
    /// Güncelleme paketi: yazılar Pixelify Sans fontunu kullanır, panel ve düğmeler yuvarlak köşeli (UIStyle).
    /// Bir nesneye eklenmez.
    /// </summary>
    public static class MenuFactory
    {
        public static readonly Color OverlayColor = new Color(0f, 0f, 0f, 0.65f);
        public static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.09f, 0.96f);
        public static readonly Color ButtonColor = new Color(0.45f, 0.32f, 0.14f, 1f);
        public static readonly Color TextColor = new Color(0.92f, 0.9f, 0.85f, 1f);
        public static readonly Color TitleColor = new Color(1f, 0.8f, 0.4f, 1f);
        public static readonly Color MutedColor = new Color(0.7f, 0.68f, 0.62f, 1f);
        public static readonly Color DangerColor = new Color(0.9f, 0.3f, 0.25f, 1f);
        public static readonly Color GoodColor = new Color(0.6f, 0.9f, 0.55f, 1f);

        /// <summary>Ekranı kaplayan, çözünürlüğe göre ölçeklenen bir Canvas (1920x1080 referans).</summary>
        public static Canvas CreateCanvas(Transform parent, string name, int sortingOrder)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = LayerMask.NameToLayer("UI");
            if (parent != null) go.transform.SetParent(parent, false);
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image CreateImage(string name, Transform parent, Color color, bool raycast)
        {
            RectTransform rect = CreateRect(name, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>Tam ekran yarı saydam karartma (arkadaki oyuna tıklanmasın).</summary>
        public static Image CreateOverlay(Transform parent, string name, Color color)
        {
            Image overlay = CreateImage(name, parent, color, true);
            Stretch(overlay.rectTransform, 0f);
            return overlay;
        }

        /// <summary>Ortada duran, içindekileri yukarıdan aşağı dizen panel.</summary>
        public static RectTransform CreatePanel(Transform parent, string name, Vector2 size)
        {
            Image image = CreateImage(name, parent, PanelColor, true);
            image.sprite = UIStyle.RoundedPanel;
            image.type = Image.Type.Sliced;
            Outline outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = UIStyle.FrameColor;
            outline.effectDistance = new Vector2(3f, -3f);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
            AddVerticalLayout(rect.gameObject, 36, 16);
            return rect;
        }

        /// <summary>İçindekileri alt alta dizer (genişliği doldurur, yükseklik LayoutElement'ten).</summary>
        public static VerticalLayoutGroup AddVerticalLayout(GameObject go, int padding, float spacing)
        {
            VerticalLayoutGroup layout = go.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(padding, padding, padding, padding);
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static LayoutElement SetHeight(GameObject go, float height)
        {
            LayoutElement element = go.GetComponent<LayoutElement>();
            if (element == null) element = go.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
            return element;
        }

        /// <summary>Boşluk bırakmak için (esneyen ya da sabit yükseklikte).</summary>
        public static void CreateSpacer(Transform parent, float height, bool flexible)
        {
            RectTransform rect = CreateRect("Spacer", parent);
            LayoutElement element = SetHeight(rect.gameObject, height);
            if (flexible) element.flexibleHeight = 1f;
        }

        public static TMP_Text CreateText(Transform parent, string name, string text, float size, TextAlignmentOptions alignment, Color color, float height)
        {
            RectTransform rect = CreateRect(name, parent);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = color;
            label.raycastTarget = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            UIStyle.ApplyFont(label, size >= 40f);
            if (height > 0f) SetHeight(rect.gameObject, height);
            return label;
        }

        public static Button CreateButton(Transform parent, string label, Action onClick, float height = 64f)
        {
            Image image = CreateImage("Button_" + label, parent, ButtonColor, true);
            image.sprite = UIStyle.RoundedPanel;
            image.type = Image.Type.Sliced;
            Shadow shadow = image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
            shadow.effectDistance = new Vector2(0f, -4f);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.2f, 1.1f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                AudioManager.PlayUIClick();
                onClick?.Invoke();
            });
            SetHeight(image.gameObject, height);

            TMP_Text text = CreateText(image.transform, "Label", label, 30, TextAlignmentOptions.Center, TextColor, 0f);
            Stretch(text.rectTransform, 4f);
            return button;
        }

        public static void SetButtonLabel(Button button, string label)
        {
            TMP_Text text = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
            if (text != null) text.text = label;
        }

        /// <summary>Solda yazı, sağda kaydırıcı (0-1).</summary>
        public static Slider CreateSlider(Transform parent, string label, float value, Action<float> onChanged)
        {
            RectTransform row = CreateRow(parent, "Row_" + label, 52f);
            TMP_Text text = CreateText(row, "Label", label, 26, TextAlignmentOptions.Left, TextColor, 0f);
            LayoutElement labelElement = text.gameObject.AddComponent<LayoutElement>();
            labelElement.preferredWidth = 260f;
            labelElement.minWidth = 260f;

            GameObject sliderObject = CreateRect("Slider", row).gameObject;
            LayoutElement sliderElement = sliderObject.AddComponent<LayoutElement>();
            sliderElement.flexibleWidth = 1f;
            sliderElement.preferredHeight = 28f;

            Image background = CreateImage("Background", sliderObject.transform, new Color(0.2f, 0.21f, 0.22f, 1f), true);
            Stretch(background.rectTransform, 0f);

            RectTransform fillArea = CreateRect("Fill Area", sliderObject.transform);
            Stretch(fillArea, 0f);
            Image fill = CreateImage("Fill", fillArea, ButtonColor, false);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(0f, 1f);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;

            RectTransform handleArea = CreateRect("Handle Slide Area", sliderObject.transform);
            Stretch(handleArea, 0f);
            handleArea.offsetMin = new Vector2(12f, 0f);
            handleArea.offsetMax = new Vector2(-12f, 0f);
            Image handle = CreateImage("Handle", handleArea, TitleColor, true);
            handle.rectTransform.sizeDelta = new Vector2(24f, 0f);
            handle.rectTransform.anchorMin = new Vector2(0f, 0f);
            handle.rectTransform.anchorMax = new Vector2(0f, 1f);

            Slider slider = sliderObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = Mathf.Clamp01(value);
            if (onChanged != null) slider.onValueChanged.AddListener(v => onChanged(v));
            return slider;
        }

        /// <summary>Solda yazı, sağda işaret kutusu.</summary>
        public static Toggle CreateToggle(Transform parent, string label, bool value, Action<bool> onChanged)
        {
            RectTransform row = CreateRow(parent, "Row_" + label, 52f);
            TMP_Text text = CreateText(row, "Label", label, 26, TextAlignmentOptions.Left, TextColor, 0f);
            LayoutElement labelElement = text.gameObject.AddComponent<LayoutElement>();
            labelElement.flexibleWidth = 1f;

            Image box = CreateImage("Box", row, new Color(0.2f, 0.21f, 0.22f, 1f), true);
            LayoutElement boxElement = box.gameObject.AddComponent<LayoutElement>();
            boxElement.preferredWidth = 44f;
            boxElement.minWidth = 44f;
            boxElement.preferredHeight = 44f;
            Image check = CreateImage("Checkmark", box.transform, TitleColor, false);
            Stretch(check.rectTransform, 9f);

            Toggle toggle = box.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = check;
            toggle.isOn = value;
            if (onChanged != null) toggle.onValueChanged.AddListener(v => onChanged(v));
            return toggle;
        }

        private static RectTransform CreateRow(Transform parent, string name, float height)
        {
            RectTransform row = CreateRect(name, parent);
            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 16f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            SetHeight(row.gameObject, height);
            return row;
        }

        /// <summary>Menülere tıklanabilmesi için sahnede bir EventSystem olmasını sağlar.</summary>
        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
