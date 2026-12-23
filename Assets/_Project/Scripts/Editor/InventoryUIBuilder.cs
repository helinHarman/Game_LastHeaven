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
    /// SADECE EDİTÖRDE çalışır. Açık sahneye "GameplayUI" Canvas'ını kurar:
    /// - Envanter paneli (InventoryUI): kutular, kategori sekmeleri, eşya detayı, butonlar.
    /// - Etkileşim yazısı (InteractionPromptUI): "[E] Topla: ...".
    /// - Bildirimler (PickupFeedUI): "+2 Odun", "Envanter dolu!".
    /// Bütün bağlantıları otomatik yapar. Oluşan nesneler normal UI nesneleridir.
    /// Kullanım: LAST HAVEN > Create Inventory UI
    /// </summary>
    public static class InventoryUIBuilder
    {
        private static readonly Color PanelColor = new Color(0.08f, 0.09f, 0.1f, 0.94f);
        private static readonly Color SubPanelColor = new Color(0.13f, 0.14f, 0.15f, 1f);
        private static readonly Color ButtonColor = new Color(0.25f, 0.26f, 0.27f, 1f);
        private static readonly Color TextColor = new Color(0.92f, 0.9f, 0.85f, 1f);
        private static readonly Color MutedText = new Color(0.65f, 0.63f, 0.58f, 1f);

        private static readonly (InventoryFilter filter, string label)[] Tabs =
        {
            (InventoryFilter.All, "Tümü"),
            (InventoryFilter.Food, "Yiyecek"),
            (InventoryFilter.Medical, "Tıbbi"),
            (InventoryFilter.Materials, "Malzeme"),
            (InventoryFilter.Ammo, "Mühimmat"),
            (InventoryFilter.Weapons, "Silah"),
        };

        [MenuItem("LAST HAVEN/Create Inventory UI")]
        private static void Create()
        {
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN",
                    "Önce TextMeshPro dosyalarını içeri al:\nWindow > TextMeshPro > Import TMP Essential Resources", "Tamam");
                return;
            }
            if (Object.FindFirstObjectByType<InventoryUI>() != null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Bu sahnede zaten bir envanter arayüzü (InventoryUI) var.", "Tamam");
                return;
            }

            // ---- Canvas ----
            GameObject canvasObject = new GameObject("GameplayUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasObject, "Create Inventory UI");
            canvasObject.layer = LayerMask.NameToLayer("UI");
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20; // HUD'un (10) üstünde.
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            RectTransform canvasRect = (RectTransform)canvasObject.transform;

            // ---- Etkileşim yazısı (alt orta) ----
            RectTransform prompt = Place(CreateImage("InteractionPrompt", canvasRect, PanelColor, false), new Vector2(0.5f, 0f), new Vector2(0f, 150f), new Vector2(560f, 56f));
            TMP_Text promptText = Stretch(CreateText("PromptText", prompt, "[E] Topla", 28, TextAlignmentOptions.Center));

            // ---- Bildirimler (sol alt) ----
            GameObject feedObject = new GameObject("PickupFeed", typeof(RectTransform), typeof(VerticalLayoutGroup));
            feedObject.layer = canvasObject.layer;
            feedObject.transform.SetParent(canvasRect, false);
            RectTransform feed = Place(feedObject, new Vector2(0f, 0f), new Vector2(24f, 40f), new Vector2(460f, 220f));
            VerticalLayoutGroup feedLayout = feedObject.GetComponent<VerticalLayoutGroup>();
            feedLayout.childAlignment = TextAnchor.LowerLeft;
            feedLayout.childControlHeight = false;
            feedLayout.childControlWidth = true;
            feedLayout.childForceExpandHeight = false;
            feedLayout.spacing = 4f;
            TMP_Text feedLine = CreateText("FeedLineTemplate", feed, "+1 Eşya", 26, TextAlignmentOptions.Left);
            feedLine.rectTransform.sizeDelta = new Vector2(460f, 34f);

            // ---- Envanter paneli (orta) ----
            RectTransform panel = Place(CreateImage("InventoryPanel", canvasRect, PanelColor, true), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 690f));

            TMP_Text title = CreateText("Title", panel, "ENVANTER", 40, TextAlignmentOptions.Left);
            TopLeft(title.rectTransform, new Vector2(28f, -18f), new Vector2(400f, 52f));
            TMP_Text capacity = CreateText("CapacityText", panel, "0 / 20", 28, TextAlignmentOptions.Right);
            TopRight(capacity.rectTransform, new Vector2(-28f, -24f), new Vector2(240f, 40f));

            // Sekmeler
            Button[] tabButtons = new Button[Tabs.Length];
            for (int i = 0; i < Tabs.Length; i++)
            {
                tabButtons[i] = CreateButton("Tab_" + Tabs[i].filter, panel, Tabs[i].label, 22, out _);
                TopLeft((RectTransform)tabButtons[i].transform, new Vector2(28f + i * 128f, -84f), new Vector2(120f, 44f));
            }

            // Kutular
            GameObject gridObject = new GameObject("SlotGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            gridObject.layer = canvasObject.layer;
            gridObject.transform.SetParent(panel, false);
            RectTransform grid = (RectTransform)gridObject.transform;
            TopLeft(grid, new Vector2(28f, -146f), new Vector2(552f, 440f));
            GridLayoutGroup gridLayout = gridObject.GetComponent<GridLayoutGroup>();
            gridLayout.cellSize = new Vector2(104f, 104f);
            gridLayout.spacing = new Vector2(8f, 8f);
            gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gridLayout.constraintCount = 5;

            InventorySlotUI slotTemplate = CreateSlotTemplate(grid);

            // Detay
            RectTransform details = Place(CreateImage("Details", panel, SubPanelColor, false), new Vector2(1f, 1f), new Vector2(-28f, -146f), new Vector2(460f, 440f));
            Image detailIcon = CreateImage("Icon", details, Color.white, false).GetComponent<Image>();
            detailIcon.preserveAspect = true;
            TopLeft(detailIcon.rectTransform, new Vector2(16f, -16f), new Vector2(96f, 96f));
            TMP_Text detailName = CreateText("Name", details, "Eşya", 30, TextAlignmentOptions.Left);
            TopLeft(detailName.rectTransform, new Vector2(128f, -24f), new Vector2(316f, 40f));
            TMP_Text detailCategory = CreateText("Category", details, "Kategori", 22, TextAlignmentOptions.Left);
            detailCategory.color = MutedText;
            TopLeft(detailCategory.rectTransform, new Vector2(128f, -68f), new Vector2(316f, 30f));
            TMP_Text detailDescription = CreateText("Description", details, "Açıklama", 22, TextAlignmentOptions.TopLeft);
            TopLeft(detailDescription.rectTransform, new Vector2(16f, -128f), new Vector2(428f, 120f));
            TMP_Text detailStats = CreateText("Stats", details, "", 22, TextAlignmentOptions.TopLeft);
            detailStats.color = new Color(0.75f, 0.9f, 0.65f, 1f);
            TopLeft(detailStats.rectTransform, new Vector2(16f, -256f), new Vector2(428f, 170f));

            // Butonlar
            Button useButton = CreateButton("UseButton", panel, "Kullan", 24, out TMP_Text useLabel);
            BottomRight((RectTransform)useButton.transform, new Vector2(-344f, 28f), new Vector2(150f, 54f));
            Button dropOne = CreateButton("DropOneButton", panel, "1 Bırak", 24, out _);
            BottomRight((RectTransform)dropOne.transform, new Vector2(-186f, 28f), new Vector2(150f, 54f));
            Button dropAll = CreateButton("DropAllButton", panel, "Hepsini Bırak", 22, out _);
            BottomRight((RectTransform)dropAll.transform, new Vector2(-28f, 28f), new Vector2(150f, 54f));

            TMP_Text hint = CreateText("Hint", panel, "Sol tık: seç    Sağ tık: kullan    Tab / ESC: kapat", 20, TextAlignmentOptions.Left);
            hint.color = MutedText;
            RectTransform hintRect = hint.rectTransform;
            hintRect.anchorMin = hintRect.anchorMax = hintRect.pivot = new Vector2(0f, 0f);
            hintRect.anchoredPosition = new Vector2(28f, 40f);
            hintRect.sizeDelta = new Vector2(560f, 30f);

            // ---- Script'ler ve bağlantılar ----
            InventoryUI inventoryUI = canvasObject.AddComponent<InventoryUI>();
            SerializedObject so = new SerializedObject(inventoryUI);
            so.FindProperty("panel").objectReferenceValue = panel.gameObject;
            so.FindProperty("slotContainer").objectReferenceValue = grid;
            so.FindProperty("slotTemplate").objectReferenceValue = slotTemplate;
            so.FindProperty("capacityText").objectReferenceValue = capacity;
            so.FindProperty("detailsRoot").objectReferenceValue = details.gameObject;
            so.FindProperty("detailIcon").objectReferenceValue = detailIcon;
            so.FindProperty("detailName").objectReferenceValue = detailName;
            so.FindProperty("detailCategory").objectReferenceValue = detailCategory;
            so.FindProperty("detailDescription").objectReferenceValue = detailDescription;
            so.FindProperty("detailStats").objectReferenceValue = detailStats;
            so.FindProperty("useButton").objectReferenceValue = useButton;
            so.FindProperty("useButtonLabel").objectReferenceValue = useLabel;
            so.FindProperty("dropOneButton").objectReferenceValue = dropOne;
            so.FindProperty("dropAllButton").objectReferenceValue = dropAll;
            SerializedProperty tabs = so.FindProperty("filterTabs");
            tabs.arraySize = Tabs.Length;
            for (int i = 0; i < Tabs.Length; i++)
            {
                SerializedProperty element = tabs.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("filter").enumValueIndex = (int)Tabs[i].filter;
                element.FindPropertyRelative("button").objectReferenceValue = tabButtons[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            InteractionPromptUI promptUI = canvasObject.AddComponent<InteractionPromptUI>();
            SerializedObject promptSo = new SerializedObject(promptUI);
            promptSo.FindProperty("root").objectReferenceValue = prompt.gameObject;
            promptSo.FindProperty("label").objectReferenceValue = promptText;
            promptSo.ApplyModifiedPropertiesWithoutUndo();

            PickupFeedUI feedUI = canvasObject.AddComponent<PickupFeedUI>();
            SerializedObject feedSo = new SerializedObject(feedUI);
            feedSo.FindProperty("container").objectReferenceValue = feed;
            feedSo.FindProperty("lineTemplate").objectReferenceValue = feedLine;
            feedSo.ApplyModifiedPropertiesWithoutUndo();

            // Editörde panel açık görünmesin (oyunda zaten Tab ile açılır).
            panel.gameObject.SetActive(false);
            prompt.gameObject.SetActive(false);

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                Undo.RegisterCreatedObjectUndo(eventSystem, "Create EventSystem");
            }

            Selection.activeGameObject = canvasObject;
            EditorSceneManager.MarkSceneDirty(canvasObject.scene);
            Debug.Log("[InventoryUIBuilder] GameplayUI oluşturuldu. Prefab yapmak için 'GameplayUI' nesnesini Prefabs/UI klasörüne sürükle.");
        }

        // ---------------- Parçalar ----------------

        private static InventorySlotUI CreateSlotTemplate(RectTransform grid)
        {
            GameObject slot = CreateImage("SlotTemplate", grid, new Color(0.18f, 0.19f, 0.2f, 0.95f), true);
            Image background = slot.GetComponent<Image>();

            GameObject frame = CreateImage("SelectedFrame", slot.transform, new Color(1f, 0.78f, 0.3f, 0.35f), false);
            Stretch((RectTransform)frame.transform);

            Image icon = CreateImage("Icon", slot.transform, Color.white, false).GetComponent<Image>();
            icon.preserveAspect = true;
            RectTransform iconRect = icon.rectTransform;
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(14f, 14f);
            iconRect.offsetMax = new Vector2(-14f, -14f);

            TMP_Text amount = CreateText("Amount", (RectTransform)slot.transform, "99", 24, TextAlignmentOptions.BottomRight);
            RectTransform amountRect = amount.rectTransform;
            amountRect.anchorMin = Vector2.zero;
            amountRect.anchorMax = Vector2.one;
            amountRect.offsetMin = new Vector2(6f, 4f);
            amountRect.offsetMax = new Vector2(-8f, -4f);

            InventorySlotUI view = slot.AddComponent<InventorySlotUI>();
            SerializedObject so = new SerializedObject(view);
            so.FindProperty("background").objectReferenceValue = background;
            so.FindProperty("icon").objectReferenceValue = icon;
            so.FindProperty("amountText").objectReferenceValue = amount;
            so.FindProperty("selectedFrame").objectReferenceValue = frame;
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static Button CreateButton(string name, RectTransform parent, string label, float fontSize, out TMP_Text labelText)
        {
            GameObject go = CreateImage(name, parent, ButtonColor, true);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            labelText = Stretch(CreateText("Label", (RectTransform)go.transform, label, fontSize, TextAlignmentOptions.Center));
            return button;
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

        private static void TopLeft(RectTransform rect, Vector2 position, Vector2 size) => Place(rect.gameObject, new Vector2(0f, 1f), position, size);
        private static void TopRight(RectTransform rect, Vector2 position, Vector2 size) => Place(rect.gameObject, new Vector2(1f, 1f), position, size);
        private static void BottomRight(RectTransform rect, Vector2 position, Vector2 size) => Place(rect.gameObject, new Vector2(1f, 0f), position, size);

        private static RectTransform Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static TMP_Text Stretch(TMP_Text text)
        {
            Stretch(text.rectTransform);
            return text;
        }
    }
}
