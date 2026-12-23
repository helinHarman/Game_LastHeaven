using System;
using UnityEngine;

namespace LastHaven.Core
{
    /// <summary>
    /// Oyunun genel durumunu (oynanıyor, duraklatıldı, diyalog...) yöneten merkez.
    /// - ESC ile Pause aç/kapa.
    /// - Duruma göre zamanı (Time.timeScale) ve oynanış tuşlarını ayarlar.
    /// - Diğer sistemlere InputReader erişimi verir: GameManager.Instance.Input
    ///
    /// Konum: _Systems prefab'ının kök nesnesi (PersistentSystems ve InputReader ile birlikte).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(InputReader))]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        /// <summary>Durum değiştiğinde (eski, yeni) ile tetiklenir. UI vb. buna abone olur.</summary>
        public static event Action<GameState, GameState> StateChanged;

        [Tooltip("Sahne açıldığında oyunun başlayacağı durum. MainMenu sahnesinde 'MainMenu' seçilecek (Phase 9).")]
        [SerializeField] private GameState startingState = GameState.Playing;

        [Tooltip("Durum değişikliklerini Console'a yazar. Test için.")]
        [SerializeField] private bool logStateChanges = true;

        public GameState CurrentState { get; private set; }
        public InputReader Input { get; private set; }
        public bool IsPlaying => CurrentState == GameState.Playing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            StateChanged = null;
        }

        private void Awake()
        {
            Instance = this;
            Input = GetComponent<InputReader>();
            CurrentState = startingState;
            ApplyState(CurrentState);

            if (logStateChanges)
            {
                Debug.Log($"[GameManager] Hazır. Başlangıç durumu: {CurrentState}");
            }
        }

        private void OnEnable()
        {
            if (Input != null) Input.PausePressed += TogglePause;
        }

        private void OnDisable()
        {
            if (Input != null) Input.PausePressed -= TogglePause;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Time.timeScale = 1f;
            }
        }

        /// <summary>Oyunun durumunu değiştirir. Aynı duruma geçiş yok sayılır.</summary>
        public void SetState(GameState newState)
        {
            if (newState == CurrentState) return;

            GameState oldState = CurrentState;
            CurrentState = newState;
            ApplyState(newState);

            if (logStateChanges)
            {
                Debug.Log($"[GameManager] Durum: {oldState} -> {newState} (timeScale = {Time.timeScale})");
            }

            StateChanged?.Invoke(oldState, newState);
        }

        /// <summary>
        /// Duraklatma menüsünün alt penceresini kapatır (PauseMenuUI atar). Alt pencere kapandıysa true döner;
        /// o zaman ESC / Yuvarlak oyuna dönmek yerine bir önceki menüye dönmüş olur.
        /// </summary>
        public System.Func<bool> PauseBackHandler { get; set; }

        /// <summary>ESC / Yuvarlak: Oynanıyorsa duraklat, duraklatılmışsa geri dön ya da devam et. Diğer durumlarda bir şey yapmaz.</summary>
        public void TogglePause()
        {
            if (CurrentState == GameState.Playing)
            {
                SetState(GameState.Paused);
            }
            else if (CurrentState == GameState.Paused)
            {
                if (PauseBackHandler != null && PauseBackHandler()) return;
                SetState(GameState.Playing);
            }
        }

        private void ApplyState(GameState state)
        {
            bool freezeTime = state == GameState.Paused
                              || state == GameState.GameOver
                              || state == GameState.Victory;
            Time.timeScale = freezeTime ? 0f : 1f;

            // Hareket/saldırı tuşları sadece normal oynanışta açık.
            Input.SetGameplayEnabled(state == GameState.Playing);
        }
    }
}
