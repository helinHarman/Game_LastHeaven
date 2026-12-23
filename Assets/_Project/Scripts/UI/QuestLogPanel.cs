using System;
using System.Collections.Generic;
using System.Text;
using LastHaven.Core;
using LastHaven.Quests;
using LastHaven.Settlement;
using TMPro;
using UnityEngine;

namespace LastHaven.UI
{
    /// <summary>
    /// Görev günlüğü (duraklatma menüsündeki "Görevler"): aktif görevler ve hedefleri, tamamlanan görevler,
    /// keşfedilen bölgeler ve kasaba özeti. Bir nesneye eklenmez; PauseMenuUI kodla kurar.
    /// </summary>
    public class QuestLogPanel
    {
        private static readonly (string scene, string name)[] Regions =
        {
            ("DeadCity", "Ölü Şehir"),
            ("Forest", "Orman")
        };

        private readonly RectTransform root;
        private readonly TMP_Text activeText;
        private readonly TMP_Text completedText;
        private readonly TMP_Text infoText;

        public GameObject GameObject => root.gameObject;

        public QuestLogPanel(Transform parent, Action onBack)
        {
            root = MenuFactory.CreatePanel(parent, "QuestLogPanel", new Vector2(1300f, 860f));
            MenuFactory.CreateText(root, "Title", "GÖREVLER", 46, TextAlignmentOptions.Center, MenuFactory.TitleColor, 64f);

            RectTransform columns = MenuFactory.CreateRect("Columns", root);
            UnityEngine.UI.HorizontalLayoutGroup layout = columns.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = 30f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            MenuFactory.SetHeight(columns.gameObject, 560f).flexibleHeight = 1f;

            activeText = MenuFactory.CreateText(columns, "Active", "", 24, TextAlignmentOptions.TopLeft, MenuFactory.TextColor, 0f);
            completedText = MenuFactory.CreateText(columns, "Completed", "", 24, TextAlignmentOptions.TopLeft, MenuFactory.TextColor, 0f);

            infoText = MenuFactory.CreateText(root, "Info", "", 22, TextAlignmentOptions.Left, MenuFactory.MutedColor, 70f);
            MenuFactory.CreateButton(root, "Geri", () => onBack?.Invoke());
            root.gameObject.SetActive(false);
        }

        public void Show()
        {
            Refresh();
            root.gameObject.SetActive(true);
        }

        public void Hide() => root.gameObject.SetActive(false);

        private void Refresh()
        {
            QuestManager manager = QuestManager.Instance;
            StringBuilder active = new StringBuilder();
            StringBuilder done = new StringBuilder();
            active.Append("<color=#FFCC66><b>AKTİF</b></color>\n");
            done.Append("<color=#FFCC66><b>TAMAMLANAN</b></color>\n");

            if (manager == null)
            {
                active.Append("Görev sistemi yok.");
            }
            else
            {
                List<QuestProgress> list = manager.GetActiveQuests();
                if (list.Count == 0) active.Append("<color=#B3AD9E>Şu an aktif görev yok.</color>\n");
                foreach (QuestProgress progress in list)
                {
                    QuestData quest = progress.Quest;
                    string tag = quest.IsMainQuest ? "Ana görev" : "Yan görev";
                    active.Append($"\n<b>{quest.Title}</b> <size=18><color=#B3AD9E>({tag})</color></size>\n");
                    if (progress.State == QuestState.ReadyToTurnIn) active.Append("<color=#99E68C>Teslim etmeye hazır!</color>\n");
                    for (int i = 0; i < quest.Objectives.Count; i++)
                    {
                        bool complete = progress.IsObjectiveComplete(i);
                        string mark = complete ? "<color=#99E68C>[x]</color>" : "[  ]";
                        active.Append($"  {mark} {progress.GetObjectiveText(i)}\n");
                    }
                }

                List<QuestProgress> completed = manager.AllProgress;
                completed.RemoveAll(p => p.State != QuestState.Completed);
                completed.Sort((a, b) => a.StartOrder.CompareTo(b.StartOrder));
                if (completed.Count == 0) done.Append("<color=#B3AD9E>Henüz yok.</color>\n");
                foreach (QuestProgress progress in completed) done.Append($"<color=#99E68C>[x]</color> {progress.Quest.Title}\n");
            }

            activeText.text = active.ToString();
            completedText.text = done.ToString();

            // Keşfedilen bölgeler ve kasaba özeti
            List<string> regions = new List<string> { "Kasaba" };
            GameSession session = GameSession.Instance;
            foreach ((string scene, string name) in Regions)
            {
                bool visited = session != null && session.HasSignal("arrived_" + scene);
                regions.Add(visited ? name : "???");
            }
            string settlementInfo = "";
            SettlementManager settlement = SettlementManager.Instance;
            if (settlement != null) settlementInfo = $"   |   Gün {settlement.Day}, moral {settlement.Morale}, {settlement.Residents} sakin";
            infoText.text = "Keşfedilen bölgeler: " + string.Join(", ", regions) + settlementInfo;
        }
    }
}
