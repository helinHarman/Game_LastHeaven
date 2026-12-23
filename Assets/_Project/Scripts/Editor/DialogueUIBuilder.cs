using System.Collections.Generic;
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
    /// diyalog kutusunu ekler ve DialogueUI bağlantılarını yapar.
    /// Kullanım: LAST HAVEN > Create Dialogue UI
    /// </summary>
    public static class DialogueUIBuilder
    {
        private static readonly Color PanelColor = new Color(0.07f, 0.08f, 0.09f, 0.95f);
        private static readonly Color FrameColor = new Color(0.16f, 0.17f, 0.18f, 1f);
        private static readonly Color ButtonColor = new Color(0.22f, 0.23f, 0.24f, 0.97f);
        private static readonly Color TextColor = new Color(0.92f, 0.9f, 0.85f, 1f);
        private static readonly Color SpeakerColor = new Color(1f, 0.8f, 0.4f, 1f);
        private static readonly Color MutedText = new Color(0.65f, 0.63f, 0.58f, 1f);

        [MenuItem("LAST HAVEN/Create Dialogue UI")]
        private static void Create()
        {
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN",
                    "Önce TextMeshPro dosyalarını içeri al:\nWindow > TextMeshPro > Import TMP Essential Resources", "Tamam");
                return;
            }
            if (Object.FindFirstObjectByType<DialogueUI>() != null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Bu sahnede zaten bir DialogueUI var.", "Tamam");
                return;
            }

            GameObject canvasObject = FindOrCreateCanvas();
            RectTransform canvasRect = (RectTransform)canvasObject.transform;

            // ---- Konuşma kutusu (alt orta) ----
            GameObject panelObject = CreateImage("DialoguePanel", canvasRect, PanelColor, true);
            Undo.RegisterCreatedObjectUndo(panelObject, "Create Dialogue UI");
            RectTransform panel = Place(panelObject, new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(1240f, 250f));
            Button advance = panelObject.AddComponent<Button>();
            advance.transition = Selectable.Transition.None;
            advance.targetGraphic = panelObject.GetComponent<Image>();

            RectTransform frame = Place(CreateImage("PortraitFrame", panel, FrameColor, false), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(190f, 190f));
            Image portrait = CreateImage("Portrait", frame, Color.white, false).GetComponent<Image>();
            portrait.preserveAspect = true;
            Stretch(portrait.rectTransform, 10f);

            TMP_Text speaker = CreateText("SpeakerText", panel, "Konuşan", 32, TextAlignmentOptions.Left);
            speaker.color = SpeakerColor;
            Place(speaker.gameObject, new Vector2(0f, 1f), new Vector2(246f, -18f), new Vector2(900f, 44f));

            TMP_Text body = CreateText("BodyText", panel, "Konuşma metni.", 28, TextAlignmentOptions.TopLeft);
            Place(body.gameObject, new Vector2(0f, 1f), new Vector2(246f, -70f), new Vector2(960f, 150f));

            TMP_Text hint = CreateText("ContinueHint", panel, "E / Boşluk: devam", 20, TextAlignmentOptions.Right);
            hint.color = MutedText;
            Place(hint.gameObject, new Vector2(1f, 0f), new Vector2(-24f, 14f), new Vector2(300f, 30f));

            // ---- Seçenekler (kutunun sağ üstünde, yukarı doğru) ----
            List<Button> buttons = new List<Button>();
            List<TMP_Text> labels = new List<TMP_Text>();
            for (int i = 0; i < 3; i++)
            {
                GameObject go = CreateImage($"Choice{i + 1}", panel, ButtonColor, true);
                RectTransform rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 0f);
                rect.anchoredPosition = new Vector2(-24f, 12f + (2 - i) * 60f);
                rect.sizeDelta = new Vector2(480f, 52f);
                Button button = go.AddComponent<Button>();
                button.targetGraphic = go.GetComponent<Image>();
                TMP_Text label = CreateText("Label", rect, $"{i + 1}. Seçenek", 24, TextAlignmentOptions.Left);
                Stretch(label.rectTransform, 16f);
                buttons.Add(button);
                labels.Add(label);
                go.SetActive(false);
            }

            // ---- Bağlantılar ----
            DialogueUI dialogueUI = canvasObject.AddComponent<DialogueUI>();
            SerializedObject so = new SerializedObject(dialogueUI);
            so.FindProperty("panel").objectReferenceValue = panelObject;
            so.FindProperty("advanceButton").objectReferenceValue = advance;
            so.FindProperty("portrait").objectReferenceValue = portrait;
            so.FindProperty("speakerText").objectReferenceValue = speaker;
            so.FindProperty("bodyText").objectReferenceValue = body;
            so.FindProperty("continueHint").objectReferenceValue = hint.gameObject;
            SerializedProperty buttonList = so.FindProperty("choiceButtons");
            SerializedProperty labelList = so.FindProperty("choiceLabels");
            buttonList.arraySize = buttons.Count;
            labelList.arraySize = labels.Count;
            for (int i = 0; i < buttons.Count; i++)
            {
                buttonList.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
                labelList.GetArrayElementAtIndex(i).objectReferenceValue = labels[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            panelObject.SetActive(false);

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                Undo.RegisterCreatedObjectUndo(eventSystem, "Create EventSystem");
            }

            Selection.activeGameObject = canvasObject;
            EditorSceneManager.MarkSceneDirty(canvasObject.scene);
            Debug.Log("[DialogueUIBuilder] Diyalog kutusu GameplayUI'a eklendi.");
        }

        private static GameObject FindOrCreateCanvas()
        {
            InventoryUI inventoryUI = Object.FindFirstObjectByType<InventoryUI>();
            if (inventoryUI != null) return inventoryUI.gameObject;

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
