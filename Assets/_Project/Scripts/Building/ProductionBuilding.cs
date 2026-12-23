using LastHaven.Core;
using LastHaven.ResourceManagement;
using LastHaven.Settlement;
using UnityEngine;

namespace LastHaven.Building
{
    /// <summary>
    /// Kaynak üretim alanı (ör. Bostan). İnşa edildiyse her yeni günün başında kasaba stoklarına
    /// seviyenin Effect Value'su kadar kaynak ekler (Bostan Sv1 = +2 Yiyecek).
    ///
    /// Konum: BuildSlot_Garden prefab'ının KÖK nesnesi (BuildSlot ile birlikte).
    /// </summary>
    [RequireComponent(typeof(BuildSlot))]
    [DisallowMultipleComponent]
    public class ProductionBuilding : MonoBehaviour
    {
        [SerializeField] private ResourceType producedType = ResourceType.Food;

        private BuildSlot slot;

        private void Awake()
        {
            slot = GetComponent<BuildSlot>();
        }

        private void OnEnable()
        {
            GameEvents.SettlementDayStarted += OnDayStarted;
        }

        private void OnDisable()
        {
            GameEvents.SettlementDayStarted -= OnDayStarted;
        }

        /// <summary>Şu anki seviyede günlük üretim miktarı.</summary>
        public int DailyAmount => slot != null && slot.IsBuilt && slot.CurrentLevelData != null ? slot.CurrentLevelData.effectValue : 0;

        public ResourceType ProducedType => producedType;

        private void OnDayStarted(int day)
        {
            int amount = DailyAmount;
            if (amount <= 0 || SettlementStorage.Instance == null) return;
            // Phase 8: moral verimi etkiler (düşük moral yarı, yüksek moral %50 fazla).
            if (SettlementManager.Instance != null) amount = Mathf.Max(1, Mathf.RoundToInt(amount * SettlementManager.Instance.ProductionMultiplier));

            int added = SettlementStorage.Instance.Add(producedType, amount);
            string label = slot.Building != null ? slot.Building.DisplayName : "Üretim";
            if (SettlementManager.Instance != null)
            {
                SettlementManager.Instance.AddToReport(added > 0
                    ? $"{label} +{added} {producedType.ToDisplayName()}"
                    : $"{label}: depo dolu");
            }
        }
    }
}
