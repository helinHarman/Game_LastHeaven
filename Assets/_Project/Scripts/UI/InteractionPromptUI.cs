using LastHaven.Core;
using LastHaven.Interaction;
using LastHaven.Player;
using TMPro;
using UnityEngine;

namespace LastHaven.UI
{
    /// <summary>
    /// Oyuncu etkileşilebilir bir şeye yaklaşınca ekranın altında "[E] Topla: Konserve" yazısını gösterir.
    /// PlayerInteractor'ın FocusChanged olayını dinler. Envanter/pause açıkken gizlenir.
    ///
    /// Konum: GameplayUI Canvas'ı ("LAST HAVEN > Create Inventory UI" kurar).
    /// </summary>
    [DisallowMultipleComponent]
    public class InteractionPromptUI : MonoBehaviour
    {
        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text label;
        [SerializeField] private string keyLabel = "E";

        private PlayerInteractor interactor;
        private IInteractable current;
        private float nextSearchTime;

        private void Start()
        {
            GameManager.StateChanged += OnStateChanged;
            TryBindPlayer();
            UpdateView();
        }

        private void OnDestroy()
        {
            GameManager.StateChanged -= OnStateChanged;
            if (interactor != null) interactor.FocusChanged -= OnFocusChanged;
        }

        private void Update()
        {
            if (interactor == null && Time.unscaledTime >= nextSearchTime) TryBindPlayer();
        }

        private void TryBindPlayer()
        {
            nextSearchTime = Time.unscaledTime + 1f;
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) return;

            interactor = player.GetComponent<PlayerInteractor>();
            if (interactor == null) return;
            interactor.FocusChanged += OnFocusChanged;
            OnFocusChanged(interactor.Focused);
        }

        private void OnFocusChanged(IInteractable target)
        {
            current = target;
            UpdateView();
        }

        private void OnStateChanged(GameState oldState, GameState newState) => UpdateView();

        private void UpdateView()
        {
            bool playing = GameManager.Instance == null || GameManager.Instance.IsPlaying;
            bool alive = current is Object obj && obj != null;
            bool show = playing && alive;

            if (root != null) root.SetActive(show);
            if (show && label != null) label.text = $"[{keyLabel}] {current.GetPrompt()}";
        }
    }
}
