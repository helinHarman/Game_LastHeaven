using LastHaven.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Bütün menülerde klavye ve gamepad ile gezinme.
    /// Yön tuşu / çubuk / Enter / X okuma işini Unity'nin EventSystem'i zaten yapar, ama önce bir düğmenin
    /// "seçili" olması gerekir. Bu script:
    /// 1) Menü açıkken seçili bir şey yoksa en üstteki menüden bir düğme seçer,
    /// 2) Seçili düğmenin etrafına altın rengi çerçeve çizer (fare kullanılırken gizlenir),
    /// 3) Seçili düğme kaydırılan bir listedeyse listeyi ona kaydırır,
    /// 4) Oyuna dönülünce seçimi temizler (X'e basmak eski düğmeye tekrar basmasın).
    ///
    /// Seçim LateUpdate'te yapılır: menüyü açan X basışı aynı karede yeni düğmeye de basmaz.
    /// Konum: Kendiliğinden kurulur (UpdatePackBootstrap).
    /// </summary>
    [DisallowMultipleComponent]
    public class MenuNavigator : MonoBehaviour
    {
        private const int SortingOrder = 1000;
        private const float FramePadding = 6f;
        private const float FrameThickness = 4f;
        private const float ScrollMargin = 30f;

        private static Selectable requestedFirst;

        private readonly Vector3[] corners = new Vector3[4];
        private RectTransform frame;
        private GameObject lastSelected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            requestedFirst = null;
        }

        /// <summary>Bir menü açılırken ilk seçilecek düğmeyi belirtir. Belirtilmezse en üstteki düğme seçilir.</summary>
        public static void FocusFirst(Selectable selectable)
        {
            requestedFirst = selectable;
        }

        private void Awake()
        {
            BuildFrame();
        }

        private void LateUpdate()
        {
            EventSystem events = EventSystem.current;
            GameManager gm = GameManager.Instance;
            if (events == null || gm == null || gm.Input == null)
            {
                frame.gameObject.SetActive(false);
                return;
            }

            if (gm.CurrentState == GameState.Playing)
            {
                requestedFirst = null;
                lastSelected = null;
                if (events.currentSelectedGameObject != null) events.SetSelectedGameObject(null);
                frame.gameObject.SetActive(false);
                return;
            }

            GameObject selected = events.currentSelectedGameObject;
            if (selected != null && !selected.activeInHierarchy)
            {
                events.SetSelectedGameObject(null); // Kapanan menünün düğmesi seçili kalmasın.
                selected = null;
            }

            if (gm.Input.UsingPointer)
            {
                lastSelected = selected;
                if (selected != null) requestedFirst = null;
                frame.gameObject.SetActive(false);
                return;
            }

            if (!IsUsable(selected) || requestedFirst != null)
            {
                Selectable next = FindNext();
                selected = next != null ? next.gameObject : null;
                events.SetSelectedGameObject(selected);
            }

            if (selected != null && selected != lastSelected) ScrollIntoView((RectTransform)selected.transform);
            lastSelected = selected;
            DrawFrame(selected);
        }

        // ---------------- Seçim ----------------

        private static bool IsUsable(GameObject go) =>
            go != null && go.TryGetComponent(out Selectable selectable) && IsUsable(selectable);

        private static bool IsUsable(Selectable selectable) =>
            selectable != null && selectable.IsActive() && selectable.IsInteractable()
            && selectable.navigation.mode != Navigation.Mode.None;

        /// <summary>
        /// Sıra: menünün istediği düğme; yoksa (ör. düğme pasifleştiyse) son seçilene en yakın düğme;
        /// o da yoksa en üstteki menünün en üst düğmesi.
        /// </summary>
        private Selectable FindNext()
        {
            Canvas.ForceUpdateCanvases(); // Bu karede kurulan menülerde konumlar hesaplansın.
            Selectable requested = requestedFirst;
            requestedFirst = null;
            if (IsUsable(requested)) return requested;

            bool nearLast = lastSelected != null && lastSelected.activeInHierarchy;
            Vector2 lastPosition = nearLast ? (Vector2)lastSelected.transform.position : Vector2.zero;

            Selectable best = null;
            int bestOrder = int.MinValue;
            float bestScore = float.MaxValue;
            foreach (Selectable candidate in Selectable.allSelectablesArray)
            {
                if (!IsUsable(candidate)) continue;

                int order = OrderOf(candidate);
                Vector2 position = candidate.transform.position;
                // Yakınlık ya da "en üst, eşitse en sol". Küçük puan daha iyi.
                float score = nearLast ? (position - lastPosition).sqrMagnitude : position.x * 0.01f - position.y;
                if (order < bestOrder || (order == bestOrder && score >= bestScore)) continue;

                best = candidate;
                bestOrder = order;
                bestScore = score;
            }
            return best;
        }

        /// <summary>Düğmenin bulunduğu Canvas'ın çizim sırası (büyük = daha üstte).</summary>
        private static int OrderOf(Selectable selectable)
        {
            Canvas canvas = selectable.GetComponentInParent<Canvas>();
            if (canvas == null) return int.MinValue;
            return canvas.overrideSorting ? canvas.sortingOrder : canvas.rootCanvas.sortingOrder;
        }

        // ---------------- Kaydırma ----------------

        private void ScrollIntoView(RectTransform target)
        {
            ScrollRect scroll = target.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null || !target.IsChildOf(scroll.content)) return;

            RectTransform view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            target.GetWorldCorners(corners);
            float bottom = view.InverseTransformPoint(corners[0]).y - ScrollMargin;
            float top = view.InverseTransformPoint(corners[1]).y + ScrollMargin;

            float move = 0f;
            if (top > view.rect.yMax) move = view.rect.yMax - top;
            else if (bottom < view.rect.yMin) move = view.rect.yMin - bottom;
            if (Mathf.Approximately(move, 0f)) return;

            Vector2 position = scroll.content.anchoredPosition;
            float max = Mathf.Max(0f, scroll.content.rect.height - view.rect.height);
            position.y = Mathf.Clamp(position.y + move, 0f, max);
            scroll.content.anchoredPosition = position;
        }

        // ---------------- Çerçeve ----------------

        private void BuildFrame()
        {
            GameObject canvasObject = new GameObject("MenuFocusCanvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;

            frame = MenuFactory.CreateRect("Frame", canvasObject.transform);
            AddEdge("Top", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, FrameThickness));
            AddEdge("Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, FrameThickness));
            AddEdge("Left", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(FrameThickness, 0f));
            AddEdge("Right", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(FrameThickness, 0f));
            frame.gameObject.SetActive(false);
        }

        private void AddEdge(string edgeName, Vector2 anchorMin, Vector2 anchorMax, Vector2 size)
        {
            RectTransform edge = MenuFactory.CreateImage(edgeName, frame, UIStyle.Gold, false).rectTransform;
            edge.anchorMin = anchorMin;
            edge.anchorMax = anchorMax;
            edge.anchoredPosition = Vector2.zero;
            edge.sizeDelta = size;
        }

        /// <summary>Menüler ekran üstü (overlay) Canvas'ta olduğu için köşeler doğrudan ekran pikselidir.</summary>
        private void DrawFrame(GameObject selected)
        {
            bool show = IsUsable(selected);
            frame.gameObject.SetActive(show);
            if (!show) return;

            ((RectTransform)selected.transform).GetWorldCorners(corners);
            frame.position = (corners[0] + corners[2]) * 0.5f;
            frame.sizeDelta = (Vector2)(corners[2] - corners[0]) + Vector2.one * (FramePadding * 2f);
        }
    }
}
