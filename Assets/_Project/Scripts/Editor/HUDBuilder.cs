using LastHaven.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Açık sahneye temel HUD'u (Canvas, barlar, yazılar) kurar
    /// ve HUDController bağlantılarını otomatik yapar. Oluşan nesneler normal UI nesneleridir;
    /// istediğin gibi taşıyıp renklerini değiştirebilirsin.
    /// Kullanım: LAST HAVEN > Create Basic HUD
    /// Önkoşul: Window > TextMeshPro > Import TMP Essential Resources (bir kez).
    /// </summary>
    public static class HUDBuilder
    {
        private static readonly Color PanelColor = new Color(0.08f, 0.09f, 0.1f, 0.75f);
        private static readonly Color BarBackground = new Color(0.15f, 0.15f, 0.16f, 1f);
        private static readonly Color TextColor = new Color(0.92f, 0.9f, 0.85f, 1f);

        [MenuItem("LAST HAVEN/Create Basic HUD")]
        private static void CreateHud()
        {
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN",
                    "Önce TextMeshPro dosyalarını içeri al:\nWindow > TextMeshPro > Import TMP Essential Resources\nSonra bu menüyü tekrar çalıştır.",
                    "Tamam");
                return;
            }

            if (Object.FindFirstObjectByType<HUDController>() != null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Bu sahnede zaten bir HUD var.", "Tamam");
                return;
            }

            // ---- Canvas ----
            GameObject canvasObject = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Create HUD");
            canvasObject.layer = LayerMask.NameToLayer("UI");
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            HUDController hud = canvasObject.AddComponent<HUDController>();

            // ---- Sol üst: durum paneli ----
            RectTransform status = CreatePanel("StatusPanel", canvasObject.transform, new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(380f, 150f));
            RectTransform healthFill = CreateBar("HealthBar", status, 0, "Can", new Color(0.75f, 0.16f, 0.14f), out TMP_Text healthText);
            RectTransform hungerFill = CreateBar("HungerBar", status, 1, "Açlık", new Color(0.85f, 0.55f, 0.15f), out _);
            RectTransform staminaFill = CreateBar("StaminaBar", status, 2, "Dayanıklılık", new Color(0.45f, 0.75f, 0.25f), out _);

            // ---- Sağ üst: seviye ve altın ----
            RectTransform info = CreatePanel("InfoPanel", canvasObject.transform, new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(260f, 90f));
            TMP_Text levelText = CreateText("LevelText", info, "Seviye 1", 30, TextAlignmentOptions.Right, new Vector2(-16f, -12f), new Vector2(230f, 36f));
            TMP_Text goldText = CreateText("GoldText", info, "Altın: 0", 26, TextAlignmentOptions.Right, new Vector2(-16f, -50f), new Vector2(230f, 32f));
            goldText.color = new Color(1f, 0.82f, 0.3f);

            // ---- Üst orta: görev ----
            TMP_Text questText = CreateText("QuestText", (RectTransform)canvasObject.transform, "Görev: -", 26, TextAlignmentOptions.Center,
                                            new Vector2(0f, -28f), new Vector2(800f, 40f), new Vector2(0.5f, 1f));

            // ---- Sağ alt: silah ----
            RectTransform weapon = CreatePanel("WeaponPanel", canvasObject.transform, new Vector2(1f, 0f), new Vector2(-24f, 40f), new Vector2(320f, 90f));
            TMP_Text weaponText = CreateText("WeaponText", weapon, "Silah", 28, TextAlignmentOptions.Right, new Vector2(-16f, -12f), new Vector2(290f, 34f));
            TMP_Text ammoText = CreateText("AmmoText", weapon, "", 26, TextAlignmentOptions.Right, new Vector2(-16f, -50f), new Vector2(290f, 32f));

            // ---- En alt: XP barı ----
            GameObject xpBack = CreateImage("XPBar", canvasObject.transform, BarBackground);
            RectTransform xpRect = xpBack.GetComponent<RectTransform>();
            xpRect.anchorMin = new Vector2(0f, 0f);
            xpRect.anchorMax = new Vector2(1f, 0f);
            xpRect.pivot = new Vector2(0.5f, 0f);
            xpRect.anchoredPosition = Vector2.zero;
            xpRect.sizeDelta = new Vector2(0f, 14f);
            RectTransform xpFill = CreateFill(xpRect, new Color(0.3f, 0.6f, 1f));

            // ---- EventSystem (menüler için) ----
            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                Undo.RegisterCreatedObjectUndo(eventSystem, "Create EventSystem");
            }

            // ---- Bağlantılar ----
            SerializedObject so = new SerializedObject(hud);
            so.FindProperty("healthFill").objectReferenceValue = healthFill;
            so.FindProperty("hungerFill").objectReferenceValue = hungerFill;
            so.FindProperty("staminaFill").objectReferenceValue = staminaFill;
            so.FindProperty("xpFill").objectReferenceValue = xpFill;
            so.FindProperty("healthText").objectReferenceValue = healthText;
            so.FindProperty("levelText").objectReferenceValue = levelText;
            so.FindProperty("goldText").objectReferenceValue = goldText;
            so.FindProperty("weaponText").objectReferenceValue = weaponText;
            so.FindProperty("ammoText").objectReferenceValue = ammoText;
            so.FindProperty("questText").objectReferenceValue = questText;
            so.ApplyModifiedPropertiesWithoutUndo();

            Selection.activeGameObject = canvasObject;
            EditorSceneManager.MarkSceneDirty(canvasObject.scene);
            Debug.Log("[HUDBuilder] HUD oluşturuldu. Prefab yapmak için 'HUD' nesnesini Prefabs/UI klasörüne sürükle.");
        }

        private static RectTransform CreatePanel(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            GameObject panel = CreateImage(name, parent, PanelColor);
            RectTransform rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform CreateBar(string name, RectTransform parent, int row, string label, Color color, out TMP_Text valueText)
        {
            float top = -16f - row * 44f;
            CreateText(name + "Label", parent, label, 22, TextAlignmentOptions.Left, new Vector2(16f, top), new Vector2(100f, 30f), new Vector2(0f, 1f));

            GameObject back = CreateImage(name, parent, BarBackground);
            RectTransform rect = back.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(120f, top - 4f);
            rect.sizeDelta = new Vector2(240f, 22f);

            RectTransform fill = CreateFill(rect, color);
            valueText = CreateText(name + "Value", rect, "", 18, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
            RectTransform valueRect = valueText.rectTransform;
            valueRect.anchorMin = Vector2.zero;
            valueRect.anchorMax = Vector2.one;
            valueRect.sizeDelta = Vector2.zero;
            return fill;
        }

        private static RectTransform CreateFill(RectTransform parent, Color color)
        {
            GameObject fill = CreateImage("Fill", parent, color);
            RectTransform rect = fill.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one; // HUDController anchorMax.x'i doluluğa göre değiştirir.
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static GameObject CreateImage(string name, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return go;
        }

        private static TMP_Text CreateText(string name, RectTransform parent, string text, float size, TextAlignmentOptions alignment,
                                           Vector2 position, Vector2 boxSize, Vector2? anchor = null)
        {
            Vector2 a = anchor ?? new Vector2(1f, 1f);
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = TextColor;
            label.raycastTarget = false;
            RectTransform rect = label.rectTransform;
            rect.anchorMin = a;
            rect.anchorMax = a;
            rect.pivot = a;
            rect.anchoredPosition = position;
            rect.sizeDelta = boxSize;
            return label;
        }
    }
}
