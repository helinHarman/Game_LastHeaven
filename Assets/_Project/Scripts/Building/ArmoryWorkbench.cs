using System.Collections.Generic;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.ResourceManagement;
using UnityEngine;

namespace LastHaven.Building
{
    /// <summary>
    /// Silah ve mühimmat deposu (Cephanelik). İnşa panelindeki "Mermi üret" düğmesi
    /// metal karşılığında seviyenin Effect Value'su kadar mermi verir (Sv1: 2 Metal = 6 mermi).
    ///
    /// Konum: BuildSlot_Armory prefab'ının KÖK nesnesi (BuildSlot ile birlikte).
    /// </summary>
    [RequireComponent(typeof(BuildSlot))]
    [DisallowMultipleComponent]
    public class ArmoryWorkbench : MonoBehaviour, IBuildingAction
    {
        [Tooltip("Üretilen mermi eşyası (Item_PistolAmmo).")]
        [SerializeField] private ItemData ammoItem;
        [SerializeField, Min(1)] private int metalCost = 2;

        private BuildSlot slot;
        private List<ResourceCost> cost;

        private List<ResourceCost> Cost => cost ??= new List<ResourceCost> { new ResourceCost(ResourceType.Metal, metalCost) };
        private int Output => slot != null && slot.CurrentLevelData != null ? Mathf.Max(1, slot.CurrentLevelData.effectValue) : 0;

        public string ActionLabel => $"Mermi üret ({BuildSystem.Format(Cost)} = {Output} mermi)";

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
            if (ammoItem == null)
            {
                reason = "Ammo Item alanı boş";
                return false;
            }
            if (inventory == null || inventory.Inventory.SpaceFor(ammoItem) < Output)
            {
                reason = "Çantada yer yok";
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
            if (!BuildSystem.Pay(Cost, inventory)) return "Metal yetmedi.";
            int amount = Output;
            inventory.Collect(ammoItem, amount);
            return $"{amount} {ammoItem.DisplayName} üretildi";
        }
    }
}
