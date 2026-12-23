using System;
using System.Collections.Generic;
using LastHaven.Items;
using UnityEngine;

namespace LastHaven.InventorySystem
{
    /// <summary>
    /// Genel amaçlı envanter: sabit sayıda kutu, her kutuda bir eşya yığını (stack).
    /// Sadece eşyaları tutar; eşyanın ne işe yaradığını bilmez (onu PlayerInventory yapar).
    /// Aynı script ileride kasaba deposu ve sandıklar için de kullanılabilir.
    ///
    /// Konum: Player prefab'ının KÖK nesnesi (PlayerInventory ile birlikte).
    /// </summary>
    [DisallowMultipleComponent]
    public class Inventory : MonoBehaviour
    {
        [Tooltip("Envanterdeki kutu sayısı (kapasite).")]
        [SerializeField, Min(1)] private int capacity = 20;

        [Tooltip("Eklenen/çıkarılan her eşyayı Console'a yazar. Test için.")]
        [SerializeField] private bool logChanges;

        private ItemStack[] slots;

        /// <summary>Herhangi bir kutu değiştiğinde.</summary>
        public event Action Changed;
        /// <summary>(eşya, eklenen miktar)</summary>
        public event Action<ItemData, int> ItemAdded;
        /// <summary>(eşya, çıkarılan miktar)</summary>
        public event Action<ItemData, int> ItemRemoved;

        public int Capacity
        {
            get { EnsureSlots(); return slots.Length; }
        }

        /// <summary>Dolu kutu sayısı.</summary>
        public int UsedSlots
        {
            get
            {
                EnsureSlots();
                int used = 0;
                foreach (ItemStack slot in slots)
                {
                    if (!slot.IsEmpty) used++;
                }
                return used;
            }
        }

        private void Awake()
        {
            EnsureSlots();
        }

        // Başka bir script Awake sırasında envantere erişirse diye kutular ilk kullanımda da kurulur.
        private void EnsureSlots()
        {
            if (slots != null) return;
            slots = new ItemStack[capacity];
            for (int i = 0; i < slots.Length; i++) slots[i] = new ItemStack();
        }

        /// <summary>Kutudaki yığın. Değiştirmek için bu sınıfın metotlarını kullan.</summary>
        public ItemStack GetSlot(int index)
        {
            EnsureSlots();
            return index >= 0 && index < slots.Length ? slots[index] : null;
        }

        /// <summary>Bu eşyadan envanterde toplam kaç tane var.</summary>
        public int Count(ItemData item)
        {
            if (item == null) return 0;
            EnsureSlots();
            int total = 0;
            foreach (ItemStack slot in slots)
            {
                if (slot.item == item) total += slot.amount;
            }
            return total;
        }

        public bool Has(ItemData item, int amount = 1) => Count(item) >= amount;

        /// <summary>Bu eşyadan en fazla kaç tane daha sığar.</summary>
        public int SpaceFor(ItemData item)
        {
            if (item == null) return 0;
            EnsureSlots();
            int space = 0;
            foreach (ItemStack slot in slots)
            {
                if (slot.IsEmpty) space += item.MaxStack;
                else if (slot.item == item) space += Mathf.Max(0, item.MaxStack - slot.amount);
            }
            return space;
        }

        /// <summary>
        /// Eşya ekler. Önce aynı eşyanın yarım yığınlarını doldurur, sonra boş kutulara koyar.
        /// Dönüş: gerçekten eklenen miktar (envanter doluysa istenenden az olabilir).
        /// </summary>
        public int TryAdd(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return 0;
            EnsureSlots();
            int remaining = amount;

            for (int i = 0; i < slots.Length && remaining > 0; i++)
            {
                ItemStack slot = slots[i];
                if (slot.item != item || slot.amount >= item.MaxStack) continue;
                int put = Mathf.Min(remaining, item.MaxStack - slot.amount);
                slot.amount += put;
                remaining -= put;
            }

            for (int i = 0; i < slots.Length && remaining > 0; i++)
            {
                ItemStack slot = slots[i];
                if (!slot.IsEmpty) continue;
                int put = Mathf.Min(remaining, item.MaxStack);
                slot.item = item;
                slot.amount = put;
                remaining -= put;
            }

            int added = amount - remaining;
            if (added > 0)
            {
                if (logChanges) Debug.Log($"[Inventory] +{added} {item.DisplayName} (toplam {Count(item)})", this);
                ItemAdded?.Invoke(item, added);
                Changed?.Invoke();
            }
            return added;
        }

        /// <summary>Bu eşyadan istenen kadar çıkarır (sondaki kutulardan başlayarak). Dönüş: çıkarılan miktar.</summary>
        public int Remove(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return 0;
            EnsureSlots();
            int remaining = amount;

            for (int i = slots.Length - 1; i >= 0 && remaining > 0; i--)
            {
                ItemStack slot = slots[i];
                if (slot.item != item) continue;
                int take = Mathf.Min(remaining, slot.amount);
                slot.amount -= take;
                remaining -= take;
                if (slot.amount <= 0) slot.Clear();
            }

            int removed = amount - remaining;
            if (removed > 0) NotifyRemoved(item, removed);
            return removed;
        }

        /// <summary>Belirli bir kutudan çıkarır. Dönüş: çıkarılan miktar.</summary>
        public int RemoveFromSlot(int index, int amount)
        {
            ItemStack slot = GetSlot(index);
            if (slot == null || slot.IsEmpty || amount <= 0) return 0;

            ItemData item = slot.item;
            int take = Mathf.Min(amount, slot.amount);
            slot.amount -= take;
            if (slot.amount <= 0) slot.Clear();

            NotifyRemoved(item, take);
            return take;
        }

        /// <summary>İki kutunun yerini değiştirir (ileride sürükle-bırak için).</summary>
        public void SwapSlots(int a, int b)
        {
            EnsureSlots();
            if (a == b || a < 0 || b < 0 || a >= slots.Length || b >= slots.Length) return;
            (slots[a], slots[b]) = (slots[b], slots[a]);
            Changed?.Invoke();
        }

        /// <summary>Envanterdeki farklı eşyaların listesi (her eşya bir kez).</summary>
        public List<ItemData> GetDistinctItems()
        {
            EnsureSlots();
            List<ItemData> result = new List<ItemData>();
            foreach (ItemStack slot in slots)
            {
                if (!slot.IsEmpty && !result.Contains(slot.item)) result.Add(slot.item);
            }
            return result;
        }

        private void NotifyRemoved(ItemData item, int amount)
        {
            if (logChanges) Debug.Log($"[Inventory] -{amount} {item.DisplayName} (kalan {Count(item)})", this);
            ItemRemoved?.Invoke(item, amount);
            Changed?.Invoke();
        }
    }
}
