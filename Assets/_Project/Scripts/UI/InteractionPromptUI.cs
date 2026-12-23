using LastHaven.Building;
using LastHaven.Core;
using LastHaven.Interaction;
using LastHaven.Player;
using TMPro;
using UnityEngine;

namespace LastHaven.UI
{
    /// <summary>
    /// Oyuncu etkileşilebilir bir şeye yaklaşınca ekranın altında "[E] Topla: Konserve" yazısını gösterir.
    /// Gamepad kullanılıyorsa tuş adı X (inşa noktasında Üçgen) olur.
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
        private InputReader input;
        private IInteractable current;
        private float nextSearchTime;

        private void Start()
        {
            GameManager.StateChanged += OnStateChanged;
            input = GameManager.Instance != null ? GameManager.Instance.Input : null;
            if (input != null) input.DeviceChanged += UpdateView;
            TryBindPlayer();
            UpdateView();
        }

        private void OnDestroy()
        {
            GameManager.StateChanged -= OnStateChanged;
            if (input != null) input.DeviceChanged -= UpdateView;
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

        private string KeyName()
        {
            if (input == null || !input.UsingGamepad) return keyLabel;
            return current is BuildSlot ? "Üçgen" : "X";
        }

        private void UpdateView()
        {
            bool playing = GameManager.Instance == null || GameManager.Instance.IsPlaying;
            bool alive = current is Object obj && obj != null;
            bool show = playing && alive;

            if (root != null) root.SetActive(show);
            if (show && label != null) label.text = $"[{KeyName()}] {current.GetPrompt()}";
        }
    }
}
