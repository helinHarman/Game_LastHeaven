using UnityEngine;

namespace LastHaven.Quests
{
    /// <summary>Oyun sırasında bir görevin durumu ve hedef sayaçları. QuestManager tutar.</summary>
    public class QuestProgress
    {
        public QuestData Quest { get; }
        public QuestState State { get; set; }
        public int[] Counts { get; }
        /// <summary>Görevin başladığı sıra (takip edilen görevi seçmek için).</summary>
        public int StartOrder { get; }

        public QuestProgress(QuestData quest, int startOrder)
        {
            Quest = quest;
            StartOrder = startOrder;
            Counts = new int[quest.Objectives.Count];
            State = QuestState.Active;
        }

        public bool IsObjectiveComplete(int index)
        {
            return Counts[index] >= Mathf.Max(1, Quest.Objectives[index].requiredAmount);
        }

        public bool AllObjectivesComplete
        {
            get
            {
                for (int i = 0; i < Counts.Length; i++)
                {
                    if (!IsObjectiveComplete(i)) return false;
                }
                return true;
            }
        }

        /// <summary>Ör. "Odun topla 3/5". Tek seferlik hedeflerde sayı yazılmaz.</summary>
        public string GetObjectiveText(int index)
        {
            QuestObjective objective = Quest.Objectives[index];
            int required = Mathf.Max(1, objective.requiredAmount);
            return required > 1
                ? $"{objective.description} {Mathf.Min(Counts[index], required)}/{required}"
                : objective.description;
        }
    }
}
