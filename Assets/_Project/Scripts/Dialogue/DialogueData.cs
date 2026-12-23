using System;
using System.Collections.Generic;
using LastHaven.Quests;
using UnityEngine;

namespace LastHaven.Dialogue
{
    public enum DialogueChoiceAction
    {
        /// <summary>Sadece konuşmayı kapatır (ya da Next Dialogue'a geçer).</summary>
        None,
        /// <summary>Quest alanındaki görevi başlatır. Görev zaten başladıysa seçenek gizlenir.</summary>
        StartQuest,
        /// <summary>Quest alanındaki görevi teslim eder. Teslim edilemiyorsa seçenek gizlenir.</summary>
        TurnInQuest
    }

    [Serializable]
    public class DialogueLine
    {
        [Tooltip("Boş = konuşan NPC'nin adı. Oyuncu konuşuyorsa \"Sen\" yaz.")]
        public string speaker = "";
        [TextArea(2, 4)] public string text = "";
    }

    [Serializable]
    public class DialogueChoice
    {
        public string text = "Tamam";
        public DialogueChoiceAction action = DialogueChoiceAction.None;
        public QuestData quest;
        [Tooltip("Seçimden sonra açılacak konuşma. Boş = konuşma biter.")]
        public DialogueData nextDialogue;
    }

    /// <summary>
    /// Bir konuşma: sırayla gösterilen satırlar ve sonunda (isteğe bağlı) seçenekler.
    /// Yeni konuşma = yeni DialogueData dosyası. Oluşturma: Create > LAST HAVEN > Dialogue Data.
    /// Hangi NPC'nin hangi durumda hangi konuşmayı açacağını NPCController belirler.
    /// </summary>
    [CreateAssetMenu(fileName = "DLG_New", menuName = "LAST HAVEN/Dialogue Data")]
    public class DialogueData : ScriptableObject
    {
        [field: SerializeField] public List<DialogueLine> Lines { get; private set; } = new List<DialogueLine>();
        [field: SerializeField] public List<DialogueChoice> Choices { get; private set; } = new List<DialogueChoice>();
    }
}
