using System.Collections.Generic;
using LastHaven.Core;
using LastHaven.Enemies;
using LastHaven.World;
using UnityEngine;

namespace LastHaven.Quests
{
    /// <summary>
    /// Bir görev belirli bir duruma gelince sahnede bir şeyleri açar/kapatır.
    /// Ör. "Ateşi Yak" tamamlanınca hayatta kalan NPC'ler ortaya çıkar;
    /// "İlk Saldırı" başlayınca zombi doğar.
    /// Bir kez tetiklenir. Sahne yeniden açılırsa görevin durumuna bakıp hemen uygular.
    /// Phase 7: Spawner oyun boyunca yalnızca BİR KEZ çalışır; haritaya geri dönünce zombiler yeniden doğmaz.
    ///
    /// Konum: Sahnede HER ZAMAN AÇIK bir nesne (ör. "QuestEvents" altında). Açacağı nesneler kapalı başlar.
    /// </summary>
    public class QuestObjectActivator : MonoBehaviour
    {
        [SerializeField] private QuestData quest;

        [Tooltip("Görev EN AZ bu duruma gelince tetiklenir. Active = görev başlayınca, Completed = bitince.")]
        [SerializeField] private QuestState triggerState = QuestState.Completed;

        [SerializeField] private List<GameObject> activateObjects = new List<GameObject>();
        [SerializeField] private List<GameObject> deactivateObjects = new List<GameObject>();

        [Tooltip("Doluysa bu spawner'ın SpawnAll'u çağrılır (Spawn On Start kapalı olmalı).")]
        [SerializeField] private EnemySpawner spawner;

        private QuestManager manager;
        private bool triggered;

        private void Start()
        {
            manager = QuestManager.Instance;
            if (manager == null)
            {
                Debug.LogWarning("[QuestObjectActivator] Sahnede QuestManager yok (_Systems prefab'ına ekli olmalı).", this);
                return;
            }
            manager.QuestsChanged += Check;
            Check();
        }

        private void OnDestroy()
        {
            if (manager != null) manager.QuestsChanged -= Check;
        }

        private void Check()
        {
            if (triggered || quest == null || manager == null) return;
            if (manager.GetState(quest) < triggerState) return;

            triggered = true;
            foreach (GameObject go in activateObjects)
            {
                if (go != null) go.SetActive(true);
            }
            foreach (GameObject go in deactivateObjects)
            {
                if (go != null) go.SetActive(false);
            }
            if (spawner != null)
            {
                GameSession session = GameSession.Instance;
                string key = "activator:" + WorldKey.Of(this);
                if (session == null || !session.HasFlag(key))
                {
                    spawner.SpawnAll();
                    if (session != null) session.SetFlag(key);
                }
            }
        }
    }
}
