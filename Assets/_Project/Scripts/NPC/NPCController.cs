using System;
using System.Collections.Generic;
using LastHaven.Characters;
using LastHaven.Core;
using LastHaven.Dialogue;
using LastHaven.Interaction;
using LastHaven.Player;
using LastHaven.Quests;
using LastHaven.UI;
using UnityEngine;

namespace LastHaven.NPC
{
    /// <summary>
    /// Kasabadaki konuşulabilir karakter. E ile konuşulur.
    /// Hangi konuşmanın açılacağını görev durumuna göre seçer (Dialogue Rules, yukarıdan aşağı ilk uyan).
    /// Uyan kural yoksa Default Dialogue açılır.
    /// Konuşma başlayınca GameEvents.NpcTalkedTo yayınlar ("X ile konuş" görev hedefleri için).
    /// Verecek görevi ya da teslim alacağı görev varsa başının üstünde "!" görünür.
    /// Şimdilik yerinde durur (yürüme Phase 6'da kasaba hayatıyla birlikte).
    ///
    /// Konum: NPC prefab'ının KÖK nesnesi (CharacterAnimator ile birlikte).
    /// </summary>
    [DisallowMultipleComponent]
    public class NPCController : MonoBehaviour, IInteractable, ICharacterMotor
    {
        [Serializable]
        public class DialogueRule
        {
            public QuestData quest;
            public QuestState state = QuestState.Active;
            public DialogueData dialogue;
            [Tooltip("Bu kural geçerliyken başın üstünde \"!\" göster.")]
            public bool showMarker;
        }

        [SerializeField] private NPCData data;
        [SerializeField] private DialogueData defaultDialogue;
        [SerializeField] private List<DialogueRule> dialogueRules = new List<DialogueRule>();

        [Tooltip("Başın üstündeki \"!\" nesnesi (alt nesne QuestMarker).")]
        [SerializeField] private GameObject questMarker;

        [SerializeField] private Vector2 idleFacing = Vector2.down;

        private Vector2 facing;
        private float nextMarkerCheck;

        public NPCData Data => data;
        public string DisplayName => data != null ? data.DisplayName : name;
        public Sprite Portrait => data != null ? data.Portrait : null;

        // ICharacterMotor: NPC şimdilik yürümüyor.
        public Vector2 FacingDirection => facing;
        public bool IsMoving => false;
        public bool IsRunning => false;

        private void Awake()
        {
            facing = idleFacing.sqrMagnitude > 0.01f ? idleFacing.normalized : Vector2.down;
            if (questMarker != null) questMarker.SetActive(false);
        }

        private void Update()
        {
            if (Time.time < nextMarkerCheck) return;
            nextMarkerCheck = Time.time + 0.5f;
            if (questMarker != null)
            {
                DialogueRule rule = FindRule();
                questMarker.SetActive(rule != null && rule.showMarker);
            }
        }

        private DialogueRule FindRule()
        {
            QuestManager manager = QuestManager.Instance;
            if (manager == null) return null;
            foreach (DialogueRule rule in dialogueRules)
            {
                if (rule == null || rule.quest == null || rule.dialogue == null) continue;
                if (manager.GetState(rule.quest) == rule.state) return rule;
            }
            return null;
        }

        public DialogueData SelectDialogue()
        {
            DialogueRule rule = FindRule();
            return rule != null ? rule.dialogue : defaultDialogue;
        }

        // ---------------- IInteractable ----------------

        public string GetPrompt() => $"Konuş: {DisplayName}";

        public bool CanInteract(PlayerInteractor interactor)
        {
            return data != null && DialogueUI.Instance != null && !DialogueUI.Instance.IsOpen;
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (DialogueUI.Instance == null)
            {
                Debug.LogWarning("[NPCController] Sahnede DialogueUI yok. 'LAST HAVEN > Create Dialogue UI' menüsünü çalıştır.", this);
                return;
            }

            // Oyuncuya dön.
            Vector2 toPlayer = interactor.transform.position - transform.position;
            if (toPlayer.sqrMagnitude > 0.01f) facing = CharacterAnimator.ToFourDirections(toPlayer);

            DialogueData dialogue = SelectDialogue();
            if (dialogue != null) DialogueUI.Instance.Open(this, dialogue);

            if (data != null) GameEvents.RaiseNpcTalkedTo(data.NpcId);
            nextMarkerCheck = 0f;
        }

        /// <summary>Konuşma bitince eski yönüne döner (DialogueUI çağırır).</summary>
        public void OnDialogueEnded()
        {
            facing = idleFacing.sqrMagnitude > 0.01f ? idleFacing.normalized : Vector2.down;
            nextMarkerCheck = 0f;
        }
    }
}
