using System.Collections.Generic;
using LastHaven.InventorySystem;
using LastHaven.ResourceManagement;
using LastHaven.Settlement;
using UnityEngine;

namespace LastHaven.Building
{
    /// <summary>
    /// Depo yapısı. İnşa edilince kasaba stoklarının kapasitesini artırır (seviye > Effect Value, ör. +50).
    /// Ayrıca İnşa panelindeki "Depoya bırak" düğmesiyle çantadaki malzemeleri buraya aktarabilirsin.
    ///
    /// Konum: BuildSlot_Storage prefab'ının KÖK nesnesi (BuildSlot ile birlikte).
    /// </summary>
    [RequireComponent(typeof(BuildSlot))]
    [DisallowMultipleComponent]
    public class StorageBuilding : MonoBehaviour, IBuildingAction
    {
        [Tooltip("Depoya bırakılabilen kaynak türleri (mermi hariç).")]
        [SerializeField] private List<ResourceType> acceptedTypes = new List<ResourceType>
        {
            ResourceType.Wood, ResourceType.Metal, ResourceType.Food, ResourceType.Water, ResourceType.Medicine
        };

        private BuildSlot slot;

        public string ActionLabel => "Depoya bırak";

        private void Awake()
        {
            slot = GetComponent<BuildSlot>();
            slot.LevelChanged += OnLevelChanged;
        }

        private void OnDestroy()
        {
            if (slot != null) slot.LevelChanged -= OnLevelChanged;
        }

        private void OnLevelChanged(BuildSlot changed, int oldLevel, int newLevel)
        {
            if (SettlementStorage.Instance == null) return;
            BuildingLevel data = changed.CurrentLevelData;
            int bonus = newLevel > 0 && data != null ? data.effectValue : 0;
            SettlementStorage.Instance.SetCapacityBonus(changed.SlotKey, bonus);
        }

        public bool CanUse(PlayerInventory inventory, out string reason)
        {
            reason = "";
            if (slot == null || !slot.IsBuilt)
            {
                reason = "Önce inşa et";
                return false;
            }
            if (SettlementStorage.Instance == null)
            {
                reason = "Kasaba deposu yok";
                return false;
            }
            return true;
        }

        public string Use(PlayerInventory inventory) => StorageDepot.Deposit(inventory, acceptedTypes);
    }
}
