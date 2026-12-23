using System.Collections.Generic;
using LastHaven.Core;
using LastHaven.Dialogue;
using LastHaven.NPC;
using LastHaven.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// NPC konuşma ekranı (ekranın altında). Satırlar harf harf yazılır.
    /// - E / Boşluk / Enter ya da kutuya tıklama: yazıyı tamamla, sonraki satıra geç.
    /// - Son satırda seçenekler çıkar: tıkla ya da 1-2-3 tuşlarına bas.
    /// - Gamepad: X ilerletir, seçenekler yön tuşlarıyla gezilip X ile seçilir.
    /// - ESC / Yuvarlak konuşmayı kapatır.
    /// Açıkken oyun durumu "Dialogue" olur: hareket ve saldırı kapalı.
    /// Seçenekler görev başlatabilir veya teslim edebilir (QuestManager).
    ///
    /// Konum: GameplayUI Canvas'ı ("LAST HAVEN > Create Dialogue UI" kurar).
    /// </summary>
    [DisallowMultipleComponent]
    public class DialogueUI : MonoBehaviour
    {
        public static DialogueUI Instance { get; private set; }

        [SerializeField] private GameObject panel;
        [Tooltip("Kutunun tamamını kaplayan şeffaf buton: tıklayınca ilerler.")]
        [SerializeField] private Button advanceButton;
        [SerializeField] private Image portrait;
        [SerializeField] private TMP_Text speakerText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private GameObject continueHint;
        [SerializeField] private List<Button> choiceButtons = new List<Button>();
        [SerializeField] private List<TMP_Text> choiceLabels = new List<TMP_Text>();

        [SerializeField, Min(1f)] private float charactersPerSecond = 45f;

        [Tooltip("Oyuncu konuşurken gösterilecek ad.")]
        [SerializeField] private string playerSpeakerName = "Sen";

        private readonly List<DialogueChoice> visibleChoices = new List<DialogueChoice>();
        private NPCController npc;
        private DialogueData dialogue;
        private int lineIndex;
        private bool typing;
        private float visibleCharacters;
        private float inputBlockedUntil;
        private InputReader input;

        public bool IsOpen => panel != null && panel.activeSelf;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            if (panel != null) panel.SetActive(false);
            if (advanceButton != null)
            {
                advanceButton.onClick.AddListener(Advance);
                advanceButton.navigation = new Navigation { mode = Navigation.Mode.None }; // Yön tuşları sadece seçeneklerde gezsin.
            }
            for (int i = 0; i < choiceButtons.Count; i++)
            {
                int index = i;
                if (choiceButtons[i] != null) choiceButtons[i].onClick.AddListener(() => Choose(index));
            }
        }

        private void Start()
        {
            input = GameManager.Instance != null ? GameManager.Instance.Input : null;
            if (input != null) input.PausePressed += OnPausePressed;
            GameManager.StateChanged += OnGameStateChanged;
        }

        private void OnDestroy()
        {
            if (input != null) input.PausePressed -= OnPausePressed;
            GameManager.StateChanged -= OnGameStateChanged;
            if (Instance == this) Instance = null;
        }

        // ---------------- Açma / kapama ----------------

        public void Open(NPCController speaker, DialogueData data)
        {
            if (data == null || data.Lines.Count == 0 || panel == null) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || (gm.CurrentState != GameState.Playing && gm.CurrentState != GameState.Dialogue)) return;

            npc = speaker;
            dialogue = data;
            panel.SetActive(true);
            gm.SetState(GameState.Dialogue);
            inputBlockedUntil = Time.unscaledTime + 0.2f; // Konuşmayı açan E basışı ilk satırı geçmesin.
            ShowLine(0);
        }

        public void Close()
        {
            if (panel != null) panel.SetActive(false);
            dialogue = null;
            if (npc != null) npc.OnDialogueEnded();
            npc = null;

            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState == GameState.Dialogue) gm.SetState(GameState.Playing);
        }

        private void OnPausePressed()
        {
            if (IsOpen) Close();
        }

        private void OnGameStateChanged(GameState oldState, GameState newState)
        {
            if (newState != GameState.Dialogue && IsOpen && panel != null) panel.SetActive(false);
        }

        // ---------------- Satırlar ----------------

        private void ShowLine(int index)
        {
            lineIndex = index;
            DialogueLine line = dialogue.Lines[index];

            bool playerSpeaks = line.speaker == playerSpeakerName;
            string speaker = string.IsNullOrEmpty(line.speaker) ? (npc != null ? npc.DisplayName : "") : line.speaker;
            if (speakerText != null) speakerText.text = speaker;

            if (portrait != null)
            {
                Sprite sprite = !playerSpeaks && npc != null ? npc.Portrait : null;
                portrait.sprite = sprite;
                portrait.enabled = sprite != null;
            }

            if (bodyText != null)
            {
                bodyText.text = line.text;
                bodyText.maxVisibleCharacters = 0;
            }
            visibleCharacters = 0f;
            typing = true;
            SetChoicesVisible(false);
            if (continueHint != null) continueHint.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen || dialogue == null) return;

            if (typing && bodyText != null)
            {
                visibleCharacters += charactersPerSecond * Time.unscaledDeltaTime;
                bodyText.maxVisibleCharacters = Mathf.FloorToInt(visibleCharacters);
                if (visibleCharacters >= bodyText.text.Length) FinishTyping();
            }

            if (Time.unscaledTime < inputBlockedUntil) return;
            if (input != null && input.ConfirmPressedThisFrame)
            {
                Advance();
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)
            {
                Advance();
            }
            else if (keyboard.digit1Key.wasPressedThisFrame) Choose(0);
            else if (keyboard.digit2Key.wasPressedThisFrame) Choose(1);
            else if (keyboard.digit3Key.wasPressedThisFrame) Choose(2);
        }

        private void FinishTyping()
        {
            typing = false;
            if (bodyText != null) bodyText.maxVisibleCharacters = int.MaxValue;

            bool lastLine = lineIndex >= dialogue.Lines.Count - 1;
            if (lastLine) PrepareChoices();

            bool hasChoices = lastLine && visibleChoices.Count > 0;
            SetChoicesVisible(hasChoices);
            if (continueHint != null) continueHint.SetActive(!hasChoices);
        }

        /// <summary>Yazıyı tamamlar ya da sonraki satıra geçer.</summary>
        public void Advance()
        {
            if (!IsOpen || dialogue == null || Time.unscaledTime < inputBlockedUntil) return;
            // Seçenekler ekrandayken X / Enter, seçili seçeneğe basar; ilerletme sayılmaz.
            if (!typing && lineIndex >= dialogue.Lines.Count - 1 && visibleChoices.Count > 0) return;
            inputBlockedUntil = Time.unscaledTime + 0.1f;

            if (typing)
            {
                FinishTyping();
                return;
            }

            if (lineIndex < dialogue.Lines.Count - 1)
            {
                ShowLine(lineIndex + 1);
            }
            else if (visibleChoices.Count == 0)
            {
                Close();
            }
            // Seçenek varsa ilerlemek için seçim yapılmalı.
        }

        // ---------------- Seçenekler ----------------

        private void PrepareChoices()
        {
            visibleChoices.Clear();
            QuestManager manager = QuestManager.Instance;
            foreach (DialogueChoice choice in dialogue.Choices)
            {
                if (choice == null) continue;
                if (choice.action == DialogueChoiceAction.StartQuest &&
                    (manager == null || manager.GetState(choice.quest) != QuestState.NotStarted)) continue;
                if (choice.action == DialogueChoiceAction.TurnInQuest &&
                    (manager == null || !manager.CanTurnIn(choice.quest))) continue;
                visibleChoices.Add(choice);
            }
        }

        private void SetChoicesVisible(bool visible)
        {
            for (int i = 0; i < choiceButtons.Count; i++)
            {
                bool show = visible && i < visibleChoices.Count;
                if (choiceButtons[i] != null) choiceButtons[i].gameObject.SetActive(show);
                if (show && i < choiceLabels.Count && choiceLabels[i] != null)
                {
                    choiceLabels[i].text = $"{i + 1}. {visibleChoices[i].text}";
                }
            }
        }

        private void Choose(int index)
        {
            if (!IsOpen || typing || index < 0 || index >= visibleChoices.Count) return;
            if (Time.unscaledTime < inputBlockedUntil) return;

            DialogueChoice choice = visibleChoices[index];
            QuestManager manager = QuestManager.Instance;
            if (manager != null && choice.quest != null)
            {
                if (choice.action == DialogueChoiceAction.StartQuest) manager.StartQuest(choice.quest);
                else if (choice.action == DialogueChoiceAction.TurnInQuest) manager.TurnIn(choice.quest);
            }

            if (choice.nextDialogue != null && choice.nextDialogue.Lines.Count > 0)
            {
                dialogue = choice.nextDialogue;
                inputBlockedUntil = Time.unscaledTime + 0.15f;
                ShowLine(0);
            }
            else
            {
                Close();
            }
        }
    }
}
