using LastHaven.Core;
using LastHaven.SaveSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Duraklatma menüsü (ESC): Devam Et, Görevler, Nasıl Oynanır, Kontroller, Ayarlar, Kaydet, Ana Menü, Oyundan Çık.
    /// GameManager durumu "Paused" olunca açılır, başka duruma geçince kapanır. ESC tekrar basılınca oyun devam eder;
    /// alt pencere (Ayarlar, Görevler...) açıksa önce o kapanır.
    /// Menü kodla kurulur (MenuFactory); Inspector'da bağlanacak alan yok.
    ///
    /// Konum: _Systems prefab'ı ("Create Phase 9 Content" aracı ekler). Her sahnede çalışır.
    /// </summary>
    [DisallowMultipleComponent]
    public class PauseMenuUI : MonoBehaviour
    {
        [SerializeField] private int sortingOrder = 60;

        private Canvas canvas;
        private RectTransform mainPanel;
        private TMP_Text messageText;
        private Button saveButton;
        private SettingsPanel settings;
        private QuestLogPanel questLog;
        private HowToPlayPanel howToPlay;
        private ControlsPanel controls;

        private void Awake()
        {
            if (TMP_Settings.defaultFontAsset == null)
            {
                Debug.LogWarning("[PauseMenuUI] TextMeshPro dosyaları eksik; menü kurulamadı.", this);
                enabled = false;
                return;
            }
            Build();
            canvas.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            GameManager.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            GameManager.StateChanged -= OnStateChanged;
        }

        private void Build()
        {
            canvas = MenuFactory.CreateCanvas(transform, "PauseMenuCanvas", sortingOrder);
            MenuFactory.CreateOverlay(canvas.transform, "Overlay", MenuFactory.OverlayColor);

            mainPanel = MenuFactory.CreatePanel(canvas.transform, "PausePanel", new Vector2(560f, 880f));
            MenuFactory.CreateText(mainPanel, "Title", "DURAKLATILDI", 48, TextAlignmentOptions.Center, MenuFactory.TitleColor, 70f);
            MenuFactory.CreateButton(mainPanel, "Devam Et", Resume);
            MenuFactory.CreateButton(mainPanel, "Görevler", ShowQuests);
            MenuFactory.CreateButton(mainPanel, "Nasıl Oynanır", ShowHowToPlay);
            MenuFactory.CreateButton(mainPanel, "Kontroller", ShowControls);
            MenuFactory.CreateButton(mainPanel, "Ayarlar", ShowSettings);
            saveButton = MenuFactory.CreateButton(mainPanel, "Kaydet", SaveGame);
            MenuFactory.CreateButton(mainPanel, "Ana Menü (kaydeder)", GoToMainMenu);
            MenuFactory.CreateButton(mainPanel, "Oyundan Çık (kaydeder)", QuitGame);
            messageText = MenuFactory.CreateText(mainPanel, "Message", "", 22, TextAlignmentOptions.Center, MenuFactory.MutedColor, 60f);

            settings = new SettingsPanel(canvas.transform, ShowMain);
            questLog = new QuestLogPanel(canvas.transform, ShowMain);
            howToPlay = new HowToPlayPanel(canvas.transform, ShowMain);
            controls = new ControlsPanel(canvas.transform, ShowMain);
        }

        private void OnStateChanged(GameState oldState, GameState newState)
        {
            if (canvas == null) return;
            if (newState == GameState.Paused) Open();
            else canvas.gameObject.SetActive(false);
        }

        private void Open()
        {
            MenuFactory.EnsureEventSystem();
            canvas.gameObject.SetActive(true);
            messageText.color = MenuFactory.MutedColor;
            messageText.text = "";
            GameManager.Instance.PauseBackHandler = CloseSubPanel;
            ShowMain();
        }

        /// <summary>Alt pencere açıksa ana panele döner. Zaten ana paneldeysek false.</summary>
        private bool CloseSubPanel()
        {
            if (mainPanel.gameObject.activeSelf) return false;
            ShowMain();
            return true;
        }

        private void ShowMain()
        {
            settings.Hide();
            questLog.Hide();
            howToPlay.Hide();
            controls.Hide();
            mainPanel.gameObject.SetActive(true);

            SaveManager saves = SaveManager.Instance;
            string reason = "Kayıt sistemi yok.";
            bool canSave = saves != null && saves.CanSave(out reason);
            saveButton.interactable = canSave;
            if (!canSave && string.IsNullOrEmpty(messageText.text)) messageText.text = reason;
        }

        private void ShowSettings()
        {
            mainPanel.gameObject.SetActive(false);
            settings.Show();
        }

        private void ShowQuests()
        {
            mainPanel.gameObject.SetActive(false);
            questLog.Show();
        }

        private void ShowHowToPlay()
        {
            mainPanel.gameObject.SetActive(false);
            howToPlay.Show();
        }

        private void ShowControls()
        {
            mainPanel.gameObject.SetActive(false);
            controls.Show();
        }

        private void Resume()
        {
            if (GameManager.Instance != null) GameManager.Instance.SetState(GameState.Playing);
        }

        private void SaveGame()
        {
            SaveManager saves = SaveManager.Instance;
            if (saves == null) return;
            bool ok = saves.Save(false, out string message);
            messageText.color = ok ? MenuFactory.GoodColor : MenuFactory.DangerColor;
            messageText.text = message;
        }

        private void GoToMainMenu()
        {
            if (SaveManager.Instance == null) return;
            canvas.gameObject.SetActive(false);
            SaveManager.Instance.ReturnToMainMenu(true);
        }

        private void QuitGame()
        {
            if (SaveManager.Instance != null) SaveManager.Instance.QuitGame(true);
        }
    }
}
