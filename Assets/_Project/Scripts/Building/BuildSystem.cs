using System.Collections.Generic;
using System.Text;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.ResourceManagement;
using LastHaven.Settlement;
using UnityEngine;

namespace LastHaven.Building
{
    /// <summary>
    /// İnşaat bedeli hesapları. Bir yapının bedeli önce kasaba stoklarından, yetmezse
    /// oyuncunun üstündeki eşyalardan karşılanır (ör. 6 Odun: depoda 4 + çantada 2).
    /// Sahneye eklenmez; BuildSlot, Wall ve yapı scriptleri doğrudan kullanır.
    /// </summary>
    public static class BuildSystem
    {
        private static readonly StringBuilder Builder = new StringBuilder();

        /// <summary>Depo + çanta toplamı.</summary>
        public static int Available(ResourceType type, PlayerInventory inventory)
        {
            int total = SettlementStorage.Instance != null ? SettlementStorage.Instance.Get(type) : 0;
            return total + CarriedUnits(type, inventory);
        }

        public static int CarriedUnits(ResourceType type, PlayerInventory inventory)
        {
            if (inventory == null) return 0;
            int total = 0;
            foreach (ItemData item in inventory.Inventory.GetDistinctItems())
            {
                if (item != null && item.ResourceType == type && item.ResourceValue > 0)
                {
                    total += inventory.CountItem(item) * item.ResourceValue;
                }
            }
            return total;
        }

        /// <summary>Eksik kalanları "3 Odun, 1 Metal" şeklinde döner; hepsi varsa boş yazı.</summary>
        public static string Missing(IList<ResourceCost> costs, PlayerInventory inventory)
        {
            Builder.Clear();
            if (costs == null) return "";
            foreach (ResourceCost cost in costs)
            {
                if (cost == null || cost.amount <= 0) continue;
                int missing = cost.amount - Available(cost.type, inventory);
                if (missing <= 0) continue;
                if (Builder.Length > 0) Builder.Append(", ");
                Builder.Append($"{missing} {cost.type.ToDisplayName()}");
            }
            return Builder.ToString();
        }

        public static bool CanAfford(IList<ResourceCost> costs, PlayerInventory inventory) => Missing(costs, inventory).Length == 0;

        /// <summary>Bedeli öder. Yetmiyorsa hiçbir şey harcamaz ve false döner.</summary>
        public static bool Pay(IList<ResourceCost> costs, PlayerInventory inventory)
        {
            if (!CanAfford(costs, inventory)) return false;
            if (costs == null) return true;

            SettlementStorage storage = SettlementStorage.Instance;
            foreach (ResourceCost cost in costs)
            {
                if (cost == null || cost.amount <= 0) continue;
                int remaining = cost.amount;
                if (storage != null) remaining -= storage.RemoveUpTo(cost.type, remaining);
                if (remaining > 0) TakeFromInventory(cost.type, remaining, inventory);
            }
            return true;
        }

        private static void TakeFromInventory(ResourceType type, int units, PlayerInventory inventory)
        {
            if (inventory == null) return;
            foreach (ItemData item in inventory.Inventory.GetDistinctItems())
            {
                if (units <= 0) return;
                if (item == null || item.ResourceType != type || item.ResourceValue <= 0) continue;
                int itemsNeeded = Mathf.CeilToInt(units / (float)item.ResourceValue);
                int taken = inventory.Consume(item, itemsNeeded);
                units -= taken * item.ResourceValue;
            }
        }

        /// <summary>"6 Odun, 2 Metal" gibi yazı.</summary>
        public static string Format(IList<ResourceCost> costs)
        {
            Builder.Clear();
            if (costs == null) return "";
            foreach (ResourceCost cost in costs)
            {
                if (cost == null || cost.amount <= 0) continue;
                if (Builder.Length > 0) Builder.Append(", ");
                Builder.Append($"{cost.amount} {cost.type.ToDisplayName()}");
            }
            return Builder.Length > 0 ? Builder.ToString() : "Bedava";
        }

        /// <summary>Oyuncunun seviyesi (PlayerProgression yoksa 1).</summary>
        public static int PlayerLevel(PlayerInventory inventory)
        {
            if (inventory == null) return 1;
            LastHaven.Progression.PlayerProgression progression = inventory.GetComponent<LastHaven.Progression.PlayerProgression>();
            return progression != null ? progression.Level : 1;
        }
    }
}
