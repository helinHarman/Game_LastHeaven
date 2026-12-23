using System;
using System.Collections.Generic;
using LastHaven.Core;
using LastHaven.Enemies;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.Progression;
using UnityEngine;

namespace LastHaven.Quests
{
    /// <summary>
    /// Bütün görevlerin durumunu tutar ve ilerletir.
    /// - Oyun olaylarını dinler (GameEvents): düşman öldü, NPC ile konuşuldu, sinyal (ör. ateş yandı).
    /// - "Eşya topla" hedeflerini oyuncunun envanterine bakarak sayar.
    /// - Görev bitince ödülü verir (XP, altın, eşya) ve sıradaki görevi başlatır.
    /// Diğer sistemler QuestManager.Instance üzerinden sorar: GetState, StartQuest, TurnIn.
    /// Phase 9: Kayıt/yükleme için AllProgress, RestoreProgress ve yeni oyun için ResetAll.
    ///
    /// Konum: _Systems prefab'ının kök nesnesi (sahneler arası korunur).
    /// </summary>
    [DefaultExecutionOrder(-900)]
    [DisallowMultipleComponent]
    public class QuestManager : MonoBehaviour
    {
        public static QuestManager Instance { get; private set; }

        [Tooltip("Yeni oyunda kendiliğinden başlayan ilk görev (Quest_01_LightTheFire).")]
        [SerializeField] private QuestData startingQuest;

        [Tooltip("Görev olaylarını Console'a yazar. Test için.")]
        [SerializeField] private bool logQuests = true;

        private readonly Dictionary<QuestData, QuestProgress> quests = new Dictionary<QuestData, QuestProgress>();
        private readonly List<QuestProgress> activeBuffer = new List<QuestProgress>();
        private PlayerInventory playerInventory;
        private PlayerProgression playerProgression;
        private float nextSearchTime;
        private int startCounter;

        public event Action<QuestData> QuestStarted;
        public event Action<QuestData> QuestCompleted;
        /// <summary>Herhangi bir görevde herhangi bir değişiklik (UI yenilemesi için).</summary>
        public event Action QuestsChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            GameEvents.EnemyKilled += OnEnemyKilled;
            GameEvents.NpcTalkedTo += OnNpcTalkedTo;
            GameEvents.QuestSignal += OnQuestSignal;
        }

        private void OnDisable()
        {
            GameEvents.EnemyKilled -= OnEnemyKilled;
            GameEvents.NpcTalkedTo -= OnNpcTalkedTo;
            GameEvents.QuestSignal -= OnQuestSignal;
        }

        private void OnDestroy()
        {
            UnbindPlayer();
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            TryBindPlayer();
            if (startingQuest != null && GetState(startingQuest) == QuestState.NotStarted)
            {
                StartQuest(startingQuest);
            }
        }

        private void Update()
        {
            // Sahne değişince oyuncu yeniden oluşur; envantere tekrar bağlan.
            if (playerInventory == null && Time.unscaledTime >= nextSearchTime) TryBindPlayer();
        }

        // ---------------- Sorgular ----------------

        public QuestState GetState(QuestData quest)
        {
            if (quest == null) return QuestState.NotStarted;
            return quests.TryGetValue(quest, out QuestProgress p) ? p.State : QuestState.NotStarted;
        }

        public QuestProgress GetProgress(QuestData quest)
        {
            return quest != null && quests.TryGetValue(quest, out QuestProgress p) ? p : null;
        }

        /// <summary>Devam eden (aktif veya teslime hazır) görevler, başlama sırasına göre.</summary>
        public List<QuestProgress> GetActiveQuests()
        {
            activeBuffer.Clear();
            foreach (QuestProgress p in quests.Values)
            {
                if (p.State == QuestState.Active || p.State == QuestState.ReadyToTurnIn) activeBuffer.Add(p);
            }
            activeBuffer.Sort((a, b) => a.StartOrder.CompareTo(b.StartOrder));
            return activeBuffer;
        }

        /// <summary>HUD'da gösterilen görev: önce ana görevler, sonra yan görevler.</summary>
        public QuestProgress GetTrackedQuest()
        {
            QuestProgress fallback = null;
            foreach (QuestProgress p in GetActiveQuests())
            {
                if (p.Quest.IsMainQuest) return p;
                if (fallback == null) fallback = p;
            }
            return fallback;
        }

        /// <summary>Görev teslim edilebilir mi (hedefler tamam ve gereken eşyalar hâlâ envanterde).</summary>
        public bool CanTurnIn(QuestData quest)
        {
            QuestProgress p = GetProgress(quest);
            if (p == null || p.State != QuestState.ReadyToTurnIn) return false;

            foreach (QuestObjective objective in quest.Objectives)
            {
                if (objective.type != QuestObjectiveType.CollectItem || !objective.consumeOnTurnIn) continue;
                if (playerInventory == null || !playerInventory.Inventory.Has(objective.item, objective.requiredAmount)) return false;
            }
            return true;
        }

        /// <summary>Başlamış bütün görevler (tamamlananlar dahil). Kayıt için.</summary>
        public List<QuestProgress> AllProgress => new List<QuestProgress>(quests.Values);

        /// <summary>Kayıttan yükleme: bütün görev durumlarını verilenlerle değiştirir. Ödül verilmez, olay yayınlanmaz.</summary>
        public void RestoreProgress(IEnumerable<QuestProgress> saved)
        {
            quests.Clear();
            startCounter = 0;
            if (saved != null)
            {
                foreach (QuestProgress progress in saved)
                {
                    if (progress == null || progress.Quest == null) continue;
                    quests[progress.Quest] = progress;
                    startCounter = Mathf.Max(startCounter, progress.StartOrder + 1);
                }
            }
            Log($"Görevler kayıttan yüklendi ({quests.Count}).");
            QuestsChanged?.Invoke();
        }

        /// <summary>Yeni oyun: bütün görevleri siler ve ilk görevi yeniden başlatır.</summary>
        public void ResetAll()
        {
            quests.Clear();
            startCounter = 0;
            QuestsChanged?.Invoke();
            if (startingQuest != null) StartQuest(startingQuest);
        }

        // ---------------- Görev akışı ----------------

        public bool StartQuest(QuestData quest)
        {
            if (quest == null || GetState(quest) != QuestState.NotStarted) return false;

            QuestProgress progress = new QuestProgress(quest, startCounter++);
            quests[quest] = progress;
            Log($"Görev başladı: {quest.Title}");
            QuestStarted?.Invoke(quest);
            Evaluate(progress); // Eşyalar zaten envanterde olabilir.
            QuestsChanged?.Invoke();
            return true;
        }

        /// <summary>NPC diyaloğundaki "Teslim et" seçeneği çağırır.</summary>
        public bool TurnIn(QuestData quest)
        {
            if (!CanTurnIn(quest)) return false;

            foreach (QuestObjective objective in quest.Objectives)
            {
                if (objective.type == QuestObjectiveType.CollectItem && objective.consumeOnTurnIn)
                {
                    playerInventory.Consume(objective.item, objective.requiredAmount);
                }
            }
            Complete(GetProgress(quest));
            return true;
        }

        /// <summary>
        /// SADECE TEST İÇİN: görevi hedeflerine bakmadan tamamlar (ödüller verilir, sıradaki görev başlar).
        /// "LAST HAVEN > Dev > Görev 1-5'i Atla" menüsü kullanır.
        /// </summary>
        public void DebugForceComplete(QuestData quest)
        {
            if (quest == null) return;
            if (GetState(quest) == QuestState.NotStarted) StartQuest(quest);
            QuestProgress progress = GetProgress(quest);
            if (progress != null) Complete(progress);
        }

        private void Complete(QuestProgress progress)
        {
            if (progress.State == QuestState.Completed) return;
            progress.State = QuestState.Completed;
            QuestData quest = progress.Quest;
            Log($"Görev tamamlandı: {quest.Title}");

            GiveRewards(quest);
            QuestCompleted?.Invoke(quest);
            if (playerInventory != null) playerInventory.Notify($"Görev tamamlandı: {quest.Title}");

            if (quest.NextQuest != null && quest.StartNextAutomatically)
            {
                StartQuest(quest.NextQuest);
            }
            QuestsChanged?.Invoke();
        }

        private void GiveRewards(QuestData quest)
        {
            if (playerProgression == null) TryBindPlayer();

            if (playerProgression != null)
            {
                if (quest.XpReward > 0) playerProgression.AddXp(quest.XpReward);
                if (quest.GoldReward > 0) playerProgression.AddGold(quest.GoldReward);
            }
            else if (quest.XpReward > 0 || quest.GoldReward > 0)
            {
                Debug.LogWarning("[QuestManager] Oyuncuda PlayerProgression yok; XP/altın ödülü verilemedi.", this);
            }

            if (playerInventory != null)
            {
                foreach (ItemStack reward in quest.ItemRewards)
                {
                    if (reward != null && !reward.IsEmpty) playerInventory.Collect(reward.item, reward.amount);
                }
            }
        }

        // ---------------- Hedef sayma ----------------

        private void Evaluate(QuestProgress progress)
        {
            if (progress.State != QuestState.Active) return;

            List<QuestObjective> objectives = progress.Quest.Objectives;
            for (int i = 0; i < objectives.Count; i++)
            {
                QuestObjective objective = objectives[i];
                if (objective.type == QuestObjectiveType.CollectItem && objective.item != null && playerInventory != null)
                {
                    // Bir kez ulaşılan sayı geri düşmez (ör. odun ateşte harcanınca hedef bozulmasın).
                    int have = playerInventory.Inventory.Count(objective.item);
                    progress.Counts[i] = Mathf.Max(progress.Counts[i], Mathf.Min(have, objective.requiredAmount));
                }
            }

            if (!progress.AllObjectivesComplete) return;

            if (progress.Quest.NeedsTurnIn)
            {
                progress.State = QuestState.ReadyToTurnIn;
                Log($"Görev teslime hazır: {progress.Quest.Title}");
                if (playerInventory != null) playerInventory.Notify($"Teslim et: {progress.Quest.Title}");
            }
            else
            {
                Complete(progress);
            }
        }

        private void AddToObjectives(Func<QuestObjective, bool> matches)
        {
            bool changed = false;
            foreach (QuestProgress progress in new List<QuestProgress>(GetActiveQuests()))
            {
                if (progress.State != QuestState.Active) continue;
                List<QuestObjective> objectives = progress.Quest.Objectives;
                for (int i = 0; i < objectives.Count; i++)
                {
                    if (progress.IsObjectiveComplete(i) || !matches(objectives[i])) continue;
                    progress.Counts[i]++;
                    changed = true;
                }
                Evaluate(progress);
            }
            if (changed) QuestsChanged?.Invoke();
        }

        private void EvaluateAll()
        {
            foreach (QuestProgress progress in new List<QuestProgress>(GetActiveQuests())) Evaluate(progress);
            QuestsChanged?.Invoke();
        }

        private void OnEnemyKilled(EnemyData enemy, Vector3 position)
        {
            AddToObjectives(o => o.type == QuestObjectiveType.KillEnemy && (o.enemy == null || o.enemy == enemy));
        }

        private void OnNpcTalkedTo(string npcId)
        {
            AddToObjectives(o => o.type == QuestObjectiveType.TalkToNpc && o.targetId == npcId);
        }

        private void OnQuestSignal(string signalId)
        {
            AddToObjectives(o => o.type == QuestObjectiveType.Signal && o.targetId == signalId);
        }

        // ---------------- Oyuncuya bağlanma ----------------

        private void TryBindPlayer()
        {
            nextSearchTime = Time.unscaledTime + 1f;
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) return;

            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory == null) return;

            UnbindPlayer();
            playerInventory = inventory;
            playerProgression = player.GetComponent<PlayerProgression>();
            playerInventory.Inventory.Changed += EvaluateAll;
            EvaluateAll();
        }

        private void UnbindPlayer()
        {
            if (playerInventory != null) playerInventory.Inventory.Changed -= EvaluateAll;
            playerInventory = null;
            playerProgression = null;
        }

        private void Log(string message)
        {
            if (logQuests) Debug.Log($"[QuestManager] {message}", this);
        }
    }
}
