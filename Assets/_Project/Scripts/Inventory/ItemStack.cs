using System;
using LastHaven.Items;

namespace LastHaven.InventorySystem
{
    /// <summary>
    /// Bir envanter kutusu: hangi eşyadan kaç tane. Item boşsa kutu boştur.
    /// Inspector'da başlangıç eşyası listelerinde de kullanılır.
    /// </summary>
    [Serializable]
    public class ItemStack
    {
        public ItemData item;
        public int amount;

        public ItemStack() { }

        public ItemStack(ItemData item, int amount)
        {
            this.item = item;
            this.amount = amount;
        }

        public bool IsEmpty => item == null || amount <= 0;

        public void Clear()
        {
            item = null;
            amount = 0;
        }
    }
}
