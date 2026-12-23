using LastHaven.Core;
using UnityEngine;

namespace LastHaven.World
{
    /// <summary>
    /// Oyuncu bu alana girince bir görev sinyali yayınlar (ör. "reach_city_gate").
    /// "Bir yere git" türü görev hedefleri için (QuestObjective tipi Signal).
    ///
    /// Konum: Sahnede boş bir nesne + Is Trigger işaretli Box Collider 2D.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class QuestTriggerZone : MonoBehaviour
    {
        [SerializeField] private string signalId = "reached_area";
        [SerializeField] private bool triggerOnce = true;

        private bool triggered;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (triggered && triggerOnce) return;
            if (!other.CompareTag("Player")) return;

            triggered = true;
            GameEvents.RaiseQuestSignal(signalId);
        }
    }
}
