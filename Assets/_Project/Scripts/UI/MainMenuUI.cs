using LastHaven.Core;
using LastHaven.SaveSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Ana menü: Devam Et (kayıt varsa), Yeni Oyun, Ayarlar, Çıkış.
    /// Kayıt varken Yeni Oyun'a basılırsa onay sorar (ilk kayıtta eski kaydın üstüne yazılır).
    /// Açılınca oyunu "MainMenu" durumuna alır (zaman ve kasaba günü işlemez).
    /// Menü kodla kurulur (MenuFactory). İstersen Background alanına bir resim koyabilirsin.
    ///
    /// Konum: MainMenu sahnesindeki "MainMenu" nesnesi ("Create Phase 9 Content" aracı kurar).
    /// </summary>
    [DisallowMultipleComponent]
    public class MainMenuUI : MonoBehaviour
    {
        [Tooltip("İsteğe bağlı arka plan resmi (boşsa koyu renk).")]
        [SerializeField] private Sprite background;
        [SerializeField] private Color backgroundColor = new Color(0.05f, 0.06f, 0.06f, 1f);
        [SerializeField] private string subtitle = "Kıyametten sonra, son sığınak.";

        private RectTransform mainPanel;
        private RectTransform confirmPanel;
        private Button continueButton;
        private TMP_Text saveInfoText;
        private TMP_Text messageText;
        private SettingsPanel settings;

        private void Start()
        {
            if (GameManager.Instance != null) GameManager.Instance.SetState(GameState.MainMenu);
            if (TMP_Settings.defaultFontAsset == null)
            {
                Debug.LogError("[MainMenuUI] TextMeshPro dosyaları eksik: Window > TextMeshPro > Import TMP Essential Resources", this);
                return;
            }
            if (SaveManager.Instance == null)
            {
                Debug.LogError("[MainMenuUI] SaveManager yok. Bu sahnede _Systems prefab'ı olmalı ('Create Phase 9 Content').", this);
            }
            MenuFactory.EnsureEventSystem();
            Build();
            ShowMain();
        }

        private void Build()
        {
            Canvas canvas = MenuFactory.CreateCanvas(transform, "MainMenuCanvas", 10);
            Image bg = MenuFactory.CreateOverlay(canvas.transform, "Background", backgroundColor);
            if (background != null)
            {
                bg.sprite = background;
                bg.color = Color.white;
                bg.preserveAspect = false;
            }

            TMP_Text title = MenuFactory.CreateText(canvas.transform, "Title", "LAST HAVEN", 120, TextAlignmentOptions.Center, MenuFactory.TitleColor, 0f);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 12f;
            PlaceTop(title.rectTransform, -150f, 160f);
            TMP_Text sub = MenuFactory.CreateText(canvas.transform, "Subtitle", subtitle, 32, TextAlignmentOptions.Center, MenuFactory.MutedColor, 0f);
            PlaceTop(sub.rectTransform, -300f, 50f);

            mainPanel = MenuFactory.CreatePanel(canvas.transform, "MenuPanel", new Vector2(560f, 560f));
            mainPanel.anchoredPosition = new Vector2(0f, -120f);
            continueButton = MenuFactory.CreateButton(mainPanel, "Devam Et", ContinueGame, 70f);
            saveInfoText = MenuFactory.CreateText(mainPanel, "SaveInfo", "", 20, TextAlignmentOptions.Center, MenuFactory.MutedColor, 30f);
            MenuFactory.CreateButton(mainPanel, "Yeni Oyun", NewGamePressed, 70f);
            MenuFactory.CreateButton(mainPanel, "Ayarlar", ShowSettings, 70f);
            MenuFactory.CreateButton(mainPanel, "Çıkış", Quit, 70f);
            messageText = MenuFactory.CreateText(mainPanel, "Message", "", 22, TextAlignmentOptions.Center, MenuFactory.DangerColor, 40f);

            confirmPanel = MenuFactory.CreatePanel(canvas.transform, "ConfirmPanel", new Vector2(720f, 380f));
            confirmPanel.anchoredPosition = new Vector2(0f, -120f);
            MenuFactory.CreateText(confirmPanel, "Question",
                "Yeni oyun başlasın mı?\nİlk kayıtta eski kaydın üstüne yazılır.",
                30, TextAlignmentOptions.Center, MenuFactory.TextColor, 120f);
            MenuFactory.CreateButton(confirmPanel, "Evet, yeni oyun", StartNewGame);
            MenuFactory.CreateButton(confirmPanel, "Vazgeç", ShowMain);

            settings = new SettingsPanel(canvas.transform, ShowMain);
            settings.GameObject.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -120f);

            TMP_Text footer = MenuFactory.CreateText(canvas.transform, "Footer", "Phase 9 · Görseller ve sesler geçici (placeholder)", 18,
                TextAlignmentOptions.Center, MenuFactory.MutedColor, 0f);
            footer.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            footer.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            footer.rectTransform.pivot = new Vector2(0.5f, 0f);
            footer.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            footer.rectTransform.sizeDelta = new Vector2(1200f, 30f);
        }

        private static void PlaceTop(RectTransform rect, float y, float height)
        {
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(1400f, height);
        }

        private void ShowMain()
        {
            settings.Hide();
            confirmPanel.gameObject.SetActive(false);
            mainPanel.gameObject.SetActive(true);
            messageText.text = "";

            SaveManager saves = SaveManager.Instance;
            SaveSummary summary = saves != null ? saves.PeekSave() : new SaveSummary();
            continueButton.interactable = summary.exists;
            saveInfoText.text = summary.exists
                ? $"Gün {summary.day} · Seviye {summary.level} · {RegionName(summary.sceneName)} · {summary.savedAt}"
                : "Kayıt yok";
        }

        private static string RegionName(string scene)
        {
            switch (scene)
            {
                case "DeadCity": return "Ölü Şehir";
                case "Forest": return "Orman";
                default: return "Kasaba";
            }
        }

        private void ShowSettings()
        {
            mainPanel.gameObject.SetActive(false);
            settings.Show();
        }

        private void ContinueGame()
        {
            SaveManager saves = SaveManager.Instance;
            if (saves == null || !saves.Continue()) messageText.text = "Kayıt yüklenemedi (Console'a bak).";
        }

        private void NewGamePressed()
        {
            SaveManager saves = SaveManager.Instance;
            if (saves != null && saves.HasSave)
            {
                mainPanel.gameObject.SetActive(false);
                confirmPanel.gameObject.SetActive(true);
                return;
            }
            StartNewGame();
        }

        private void StartNewGame()
        {
            SaveManager saves = SaveManager.Instance;
            if (saves != null && saves.NewGame()) return;
            ShowMain();
            messageText.text = "Yeni oyun başlatılamadı (Console'a bak).";
        }

        private void Quit()
        {
            if (SaveManager.Instance != null) SaveManager.Instance.QuitGame(false);
            else Application.Quit();
        }
    }
}
