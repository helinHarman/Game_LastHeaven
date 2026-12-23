using System.Collections;
using LastHaven.Core;
using LastHaven.Defense;
using LastHaven.Progression;
using LastHaven.Quests;
using LastHaven.SaveSystem;
using LastHaven.Settlement;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Oyun sonu ekranları (GDD "Win and Lose Conditions"):
    /// - GAME OVER: Oyuncu ölünce (PlayerStats) ya da kasabanın morali 0'a düşünce ("Kasaba dağıldı").
    ///   Düğmeler: Son Kayıttan Devam Et, Yeni Oyun, Ana Menü.
    /// - ZAFER: "Son Savunma" görevi (büyük sürü püskürtüldü) tamamlanınca.
    ///   Düğmeler: Oynamaya Devam Et, Ana Menü.
    /// Menü kodla kurulur (MenuFactory); Inspector'da bağlanacak alan yok.
    ///
    /// Konum: _Systems prefab'ı ("Create Phase 9 Content" aracı ekler).
    /// </summary>
    [DisallowMultipleComponent]
    public class EndScreenUI : MonoBehaviour
    {
        [SerializeField] private int sortingOrder = 80;
        [Tooltip("Kasaba morali 0'a düşerse oyun kaybedilir.")]
        [SerializeField] private bool loseWhenMoraleZero = true;
        [Tooltip("Son görev bitince Zafer ekranı kaç saniye sonra açılsın.")]
        [SerializeField, Min(0f)] private float victoryDelay = 3f;

        private Canvas canvas;
        private RectTransform gameOverPanel;
        private RectTransform victoryPanel;
        private TMP_Text gameOverReason;
        private TMP_Text gameOverStats;
        private TMP_Text victoryStats;
        private Button continueButton;
        private string pendingReason;
        private float nextMoraleCheck;
        private QuestManager quests;

        private void Awake()
        {
            if (TMP_Settings.defaultFontAsset == null)
            {
                Debug.LogWarning("[EndScreenUI] TextMeshPro dosyaları eksik; ekran kurulamadı.", this);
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

        private void Start()
        {
            quests = QuestManager.Instance;
            if (quests != null) quests.QuestCompleted += OnQuestCompleted;
        }

        private void OnDestroy()
        {
            if (quests != null) quests.QuestCompleted -= OnQuestCompleted;
        }

        private void Update()
        {
            if (!loseWhenMoraleZero || Time.unscaledTime < nextMoraleCheck) return;
            nextMoraleCheck = Time.unscaledTime + 1f;
            GameManager gm = GameManager.Instance;
            SettlementManager settlement = SettlementManager.Instance;
            if (gm == null || settlement == null || gm.CurrentState != GameState.Playing) return;
            if (settlement.Morale > 0) return;

            pendingReason = "Kasaba dağıldı. Moral sıfıra indi ve hayatta kalanlar kasabayı terk etti.";
            gm.SetState(GameState.GameOver);
        }

        private void Build()
        {
            canvas = MenuFactory.CreateCanvas(transform, "EndScreenCanvas", sortingOrder);
            MenuFactory.CreateOverlay(canvas.transform, "Overlay", new Color(0f, 0f, 0f, 0.8f));

            // Game Over
            gameOverPanel = MenuFactory.CreatePanel(canvas.transform, "GameOverPanel", new Vector2(760f, 700f));
            MenuFactory.CreateText(gameOverPanel, "Title", "OYUN BİTTİ", 64, TextAlignmentOptions.Center, MenuFactory.DangerColor, 90f);
            gameOverReason = MenuFactory.CreateText(gameOverPanel, "Reason", "", 28, TextAlignmentOptions.Center, MenuFactory.TextColor, 90f);
            gameOverStats = MenuFactory.CreateText(gameOverPanel, "Stats", "", 24, TextAlignmentOptions.Center, MenuFactory.MutedColor, 60f);
            MenuFactory.CreateSpacer(gameOverPanel, 10f, true);
            continueButton = MenuFactory.CreateButton(gameOverPanel, "Son Kayıttan Devam Et", ContinueFromSave);
            MenuFactory.CreateButton(gameOverPanel, "Yeni Oyun", NewGame);
            MenuFactory.CreateButton(gameOverPanel, "Ana Menü", MainMenu);

            // Zafer
            victoryPanel = MenuFactory.CreatePanel(canvas.transform, "VictoryPanel", new Vector2(900f, 720f));
            MenuFactory.CreateText(victoryPanel, "Title", "KASABA KURTULDU", 64, TextAlignmentOptions.Center, MenuFactory.TitleColor, 90f);
            MenuFactory.CreateText(victoryPanel, "Story",
                "Büyük sürü duvarlarında dağıldı. Ateş hâlâ yanıyor ve hayatta kalanlar güvende.\nKüçük sığınak artık gerçek bir kasaba: LAST HAVEN.",
                28, TextAlignmentOptions.Center, MenuFactory.TextColor, 150f);
            victoryStats = MenuFactory.CreateText(victoryPanel, "Stats", "", 24, TextAlignmentOptions.Center, MenuFactory.MutedColor, 60f);
            MenuFactory.CreateSpacer(victoryPanel, 10f, true);
            MenuFactory.CreateButton(victoryPanel, "Oynamaya Devam Et", KeepPlaying);
            MenuFactory.CreateButton(victoryPanel, "Ana Menü (kaydeder)", MainMenuAfterVictory);
        }

        private void OnStateChanged(GameState oldState, GameState newState)
        {
            if (canvas == null) return;
            if (newState == GameState.GameOver) ShowGameOver();
            else if (newState == GameState.Victory) ShowVictory();
            else canvas.gameObject.SetActive(false);
        }

        private void ShowGameOver()
        {
            MenuFactory.EnsureEventSystem();
            gameOverReason.text = string.IsNullOrEmpty(pendingReason) ? "Öldün. Kasaba en güçlü savunucusunu kaybetti." : pendingReason;
            pendingReason = null;
            gameOverStats.text = StatsLine();
            SaveManager saves = SaveManager.Instance;
            continueButton.interactable = saves != null && saves.HasSave;
            victoryPanel.gameObject.SetActive(false);
            gameOverPanel.gameObject.SetActive(true);
            canvas.gameObject.SetActive(true);
        }

        private void ShowVictory()
        {
            MenuFactory.EnsureEventSystem();
            victoryStats.text = StatsLine();
            gameOverPanel.gameObject.SetActive(false);
            victoryPanel.gameObject.SetActive(true);
            canvas.gameObject.SetActive(true);
        }

        private static string StatsLine()
        {
            int day = SettlementManager.Instance != null ? SettlementManager.Instance.Day : 1;
            GameObject player = GameObject.FindWithTag("Player");
            PlayerProgression progression = player != null ? player.GetComponent<PlayerProgression>() : null;
            int level = progression != null ? progression.Level : 1;
            int waves = GameSession.Instance != null ? GameSession.Instance.GetInt(WaveDirector.WavesDefendedKey, 0) : 0;
            float seconds = SaveManager.Instance != null ? SaveManager.Instance.PlayTime : 0f;
            int minutes = Mathf.FloorToInt(seconds / 60f);
            return $"Gün {day}   ·   Seviye {level}   ·   Püskürtülen dalga {waves}   ·   {minutes} dk";
        }

        // ---------------- Zafer tetikleyici ----------------

        private void OnQuestCompleted(QuestData quest)
        {
            if (quest == null || quest.QuestId != WaveDirector.FinalQuestId) return;
            StartCoroutine(VictoryAfterDelay());
        }

        private IEnumerator VictoryAfterDelay()
        {
            yield return new WaitForSecondsRealtime(victoryDelay);
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.CurrentState == GameState.GameOver || gm.CurrentState == GameState.MainMenu) yield break;
            // Menü/diyalog açıksa kapanmasını bekle.
            while (gm != null && gm.CurrentState != GameState.Playing)
            {
                if (gm.CurrentState == GameState.GameOver || gm.CurrentState == GameState.MainMenu) yield break;
                yield return null;
                gm = GameManager.Instance;
            }
            if (gm == null) yield break;
            gm.SetState(GameState.Victory);
        }

        // ---------------- Düğmeler ----------------

        private void ContinueFromSave()
        {
            if (SaveManager.Instance != null && SaveManager.Instance.Continue()) canvas.gameObject.SetActive(false);
        }

        private void NewGame()
        {
            if (SaveManager.Instance != null && SaveManager.Instance.NewGame()) canvas.gameObject.SetActive(false);
        }

        private void MainMenu()
        {
            if (SaveManager.Instance == null) return;
            canvas.gameObject.SetActive(false);
            SaveManager.Instance.ReturnToMainMenu(false);
        }

        private void KeepPlaying()
        {
            if (GameManager.Instance != null) GameManager.Instance.SetState(GameState.Playing);
        }

        private void MainMenuAfterVictory()
        {
            if (SaveManager.Instance == null) return;
            canvas.gameObject.SetActive(false);
            SaveManager.Instance.ReturnToMainMenu(true);
        }
    }
}
