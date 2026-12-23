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
    /// SADECE EDİTÖRDE çalışır. Açık sahnedeki GameplayUI Canvas'ına (yoksa yenisini kurar)
    /// İnşa panelini (BuildPanelUI) ve sağ üstteki kasaba bilgisini (SettlementHUD) ekler.
    /// Kullanım: LAST HAVEN > Create Settlement UI
    /// </summary>
    public static class SettlementUIBuilder
    {
        private static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.09f, 0.95f);
        private static readonly Color HudColor = new Color(0.05f, 0.06f, 0.07f, 0.75f);
        private static readonly Color FrameColor = new Color(0.16f, 0.17f, 0.18f, 1f);
        private static readonly Color ButtonColor = new Color(0.24f, 0.25f, 0.26f, 0.97f);
        private static readonly Color MainButtonColor = new Color(0.45f, 0.32f, 0.14f, 1f);
        private static readonly Color TextColor = new Color(0.92f, 0.9f, 0.85f, 1f);
        private static readonly Color TitleColor = new Color(1f, 0.8f, 0.4f, 1f);
        private static readonly Color MutedText = new Color(0.7f, 0.68f, 0.62f, 1f);

        [MenuItem("LAST HAVEN/Create Settlement UI")]
        private static void Create()
        {
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN",
                    "Önce TextMeshPro dosyalarını içeri al:\nWindow > TextMeshPro > Import TMP Essential Resources", "Tamam");
                return;
            }

            bool hasPanel = Object.FindFirstObjectByType<BuildPanelUI>() != null;
            bool hasHud = Object.FindFirstObjectByType<SettlementHUD>() != null;
            if (hasPanel && hasHud)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Bu sahnede İnşa paneli ve kasaba bilgisi zaten var.", "Tamam");
                return;
            }

            GameObject canvasObject = FindOrCreateCanvas();
            RectTransform canvasRect = (RectTransform)canvasObject.transform;

            if (!hasHud) CreateHud(canvasObject, canvasRect);
            if (!hasPanel) CreateBuildPanel(canvasObject, canvasRect);

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                Undo.RegisterCreatedObjectUndo(eventSystem, "Create EventSystem");
            }

            Selection.activeGameObject = canvasObject;
            EditorSceneManager.MarkSceneDirty(canvasObject.scene);
            Debug.Log("[SettlementUIBuilder] İnşa paneli ve kasaba bilgisi GameplayUI'a eklendi.");
        }

        private static void CreateHud(GameObject canvasObject, RectTransform canvasRect)
        {
            GameObject hudObject = CreateImage("SettlementPanel", canvasRect, HudColor, false);
            Undo.RegisterCreatedObjectUndo(hudObject, "Create Settlement HUD");
            RectTransform hud = Place(hudObject, new Vector2(1f, 1f), new Vector2(-24f, -126f), new Vector2(780f, 84f));

            TMP_Text day = CreateText("DayText", hud, "Gün 1   Moral 60   Sakin 0", 24, TextAlignmentOptions.Right);
            day.color = TitleColor;
            Place(day.gameObject, new Vector2(1f, 1f), new Vector2(-16f, -8f), new Vector2(750f, 32f));

            TMP_Text stock = CreateText("StockText", hud, "Odun 0/50   Metal 0/50", 21, TextAlignmentOptions.Right);
            Place(stock.gameObject, new Vector2(1f, 1f), new Vector2(-16f, -44f), new Vector2(750f, 30f));

            SettlementHUD component = canvasObject.AddComponent<SettlementHUD>();
            SerializedObject so = new SerializedObject(component);
            so.FindProperty("dayText").objectReferenceValue = day;
            so.FindProperty("stockText").objectReferenceValue = stock;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateBuildPanel(GameObject canvasObject, RectTransform canvasRect)
        {
            GameObject panelObject = CreateImage("BuildPanel", canvasRect, PanelColor, true);
            Undo.RegisterCreatedObjectUndo(panelObject, "Create Build Panel");
            RectTransform panel = Place(panelObject, new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(720f, 600f));

            RectTransform frame = Place(CreateImage("IconFrame", panel, FrameColor, false), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(120f, 120f));
            Image icon = CreateImage("Icon", frame, Color.white, false).GetComponent<Image>();
            icon.preserveAspect = true;
            Stretch(icon.rectTransform, 8f);

            TMP_Text title = CreateText("TitleText", panel, "Yapı", 36, TextAlignmentOptions.Left);
            title.color = TitleColor;
            Place(title.gameObject, new Vector2(0f, 1f), new Vector2(164f, -24f), new Vector2(530f, 46f));

            TMP_Text level = CreateText("LevelText", panel, "Henüz inşa edilmedi", 24, TextAlignmentOptions.TopLeft);
            Place(level.gameObject, new Vector2(0f, 1f), new Vector2(164f, -76f), new Vector2(530f, 70f));

            TMP_Text description = CreateText("DescriptionText", panel, "Açıklama", 22, TextAlignmentOptions.TopLeft);
            description.color = MutedText;
            Place(description.gameObject, new Vector2(0f, 1f), new Vector2(24f, -164f), new Vector2(672f, 90f));

            TMP_Text cost = CreateText("CostText", panel, "Bedel", 24, TextAlignmentOptions.TopLeft);
            Place(cost.gameObject, new Vector2(0f, 1f), new Vector2(24f, -262f), new Vector2(672f, 150f));

            TMP_Text message = CreateText("MessageText", panel, "", 22, TextAlignmentOptions.Left);
            Place(message.gameObject, new Vector2(0f, 0f), new Vector2(24f, 92f), new Vector2(672f, 34f));

            Button upgrade = CreateButton("UpgradeButton", panel, "İnşa Et", MainButtonColor, new Vector2(24f, 24f), new Vector2(160f, 56f), out TMP_Text upgradeLabel);
            Button repair = CreateButton("RepairButton", panel, "Onar", ButtonColor, new Vector2(196f, 24f), new Vector2(170f, 56f), out TMP_Text repairLabel);
            Button action = CreateButton("ActionButton", panel, "Kullan", ButtonColor, new Vector2(378f, 24f), new Vector2(200f, 56f), out TMP_Text actionLabel);
            Button close = CreateButton("CloseButton", panel, "Kapat", ButtonColor, new Vector2(590f, 24f), new Vector2(106f, 56f), out _);
            repairLabel.fontSize = 19;
            actionLabel.fontSize = 19;

            BuildPanelUI component = canvasObject.AddComponent<BuildPanelUI>();
            SerializedObject so = new SerializedObject(component);
            so.FindProperty("panel").objectReferenceValue = panelObject;
            so.FindProperty("icon").objectReferenceValue = icon;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("levelText").objectReferenceValue = level;
            so.FindProperty("descriptionText").objectReferenceValue = description;
            so.FindProperty("costText").objectReferenceValue = cost;
            so.FindProperty("messageText").objectReferenceValue = message;
            so.FindProperty("upgradeButton").objectReferenceValue = upgrade;
            so.FindProperty("upgradeLabel").objectReferenceValue = upgradeLabel;
            so.FindProperty("repairButton").objectReferenceValue = repair;
            so.FindProperty("repairLabel").objectReferenceValue = repairLabel;
            so.FindProperty("actionButton").objectReferenceValue = action;
            so.FindProperty("actionLabel").objectReferenceValue = actionLabel;
            so.FindProperty("closeButton").objectReferenceValue = close;
            so.ApplyModifiedPropertiesWithoutUndo();

            panelObject.SetActive(false);
        }

        private static Button CreateButton(string name, RectTransform parent, string text, Color color, Vector2 position, Vector2 size, out TMP_Text label)
        {
            GameObject go = CreateImage(name, parent, color, true);
            Place(go, new Vector2(0f, 0f), position, size);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            label = CreateText("Label", (RectTransform)go.transform, text, 24, TextAlignmentOptions.Center);
            Stretch(label.rectTransform, 6f);
            return button;
        }

        private static GameObject FindOrCreateCanvas()
        {
            InventoryUI inventoryUI = Object.FindFirstObjectByType<InventoryUI>();
            if (inventoryUI != null) return inventoryUI.gameObject;
            DialogueUI dialogueUI = Object.FindFirstObjectByType<DialogueUI>();
            if (dialogueUI != null) return dialogueUI.gameObject;

            GameObject canvasObject = new GameObject("GameplayUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Create GameplayUI");
            canvasObject.layer = LayerMask.NameToLayer("UI");
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvasObject;
        }

        private static GameObject CreateImage(string name, Transform parent, Color color, bool raycast)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return go;
        }

        private static TMP_Text CreateText(string name, RectTransform parent, string text, float size, TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            TextMeshProUGUI label = go.GetComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = TextColor;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Place(GameObject go, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
