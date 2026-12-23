using System.Collections.Generic;
using LastHaven.Combat;
using LastHaven.InventorySystem;
using LastHaven.ResourceManagement;
using UnityEngine;

namespace LastHaven.Building
{
    /// <summary>
    /// Sağlık merkezi (Revir). İnşa panelindeki "Tedavi ol" düğmesi 1 İlaç karşılığında
    /// oyuncuyu seviyenin Effect Value'su kadar iyileştirir (Sv1 = 40, Sv2 = 100 can).
    /// İlaç önce kasaba deposundan, yoksa çantadan alınır.
    ///
    /// Konum: BuildSlot_MedicalTent prefab'ının KÖK nesnesi (BuildSlot ile birlikte).
    /// </summary>
    [RequireComponent(typeof(BuildSlot))]
    [DisallowMultipleComponent]
    public class MedicalStation : MonoBehaviour, IBuildingAction
    {
        [SerializeField, Min(0)] private int medicineCost = 1;

        private BuildSlot slot;
        private List<ResourceCost> cost;

        public string ActionLabel => $"Tedavi ol ({BuildSystem.Format(Cost)})";

        private List<ResourceCost> Cost => cost ??= new List<ResourceCost> { new ResourceCost(ResourceType.Medicine, medicineCost) };

        private void Awake()
        {
            slot = GetComponent<BuildSlot>();
        }

        public bool CanUse(PlayerInventory inventory, out string reason)
        {
            reason = "";
            if (slot == null || !slot.IsBuilt)
            {
                reason = "Önce inşa et";
                return false;
            }
            Health health = inventory != null ? inventory.GetComponent<Health>() : null;
            if (health == null || health.IsDead)
            {
                reason = "Oyuncu bulunamadı";
                return false;
            }
            if (health.Current >= health.Max - 0.01f)
            {
                reason = "Canın zaten dolu";
                return false;
            }
            string missing = BuildSystem.Missing(Cost, inventory);
            if (missing.Length > 0)
            {
                reason = $"Eksik: {missing}";
                return false;
            }
            return true;
        }

        public string Use(PlayerInventory inventory)
        {
            if (!CanUse(inventory, out string reason)) return reason;
            if (!BuildSystem.Pay(Cost, inventory)) return "İlaç yetmedi.";
            Health health = inventory.GetComponent<Health>();
            float amount = slot.CurrentLevelData != null ? slot.CurrentLevelData.effectValue : 40;
            health.Heal(amount);
            return $"Tedavi edildin (+{amount:0} can)";
        }
    }
}
