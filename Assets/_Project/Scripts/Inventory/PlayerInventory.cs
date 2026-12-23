using System;
using System.Collections.Generic;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Items;
using LastHaven.Player;
using LastHaven.Weapons;
using UnityEngine;

namespace LastHaven.InventorySystem
{
    /// <summary>
    /// Oyuncunun envanterini oyuna bağlar:
    /// - Eşya toplama (ItemPickup, LootContainer buradan ekler).
    /// - Eşya kullanma: yiyecek açlığı, ilaç canı, su staminayı doldurur; silah eşyası ele alınır.
    /// - Eşya bırakma: yere ItemPickup olarak düşer.
    /// - Mühimmat: WeaponController yedek mermiyi buradan sayar ve harcar.
    /// Eşyaların kendisini aynı nesnedeki Inventory tutar.
    ///
    /// Konum: Player prefab'ının KÖK nesnesi.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Inventory))]
    public class PlayerInventory : MonoBehaviour
    {
        [Tooltip("Oyuna başlarken envanterde olan eşyalar.")]
        [SerializeField] private List<ItemStack> startingItems = new List<ItemStack>();

        [Tooltip("Bırakılan eşyalar için kullanılacak prefab (Prefabs/Items/ItemPickup).")]
        [SerializeField] private ItemPickup pickupPrefab;

        [Tooltip("Bırakılan eşya oyuncunun kaç birim önüne düşer.")]
        [SerializeField, Min(0f)] private float dropDistance = 0.7f;

        [Tooltip("Eşyanın duvarın içine düşmemesi için kontrol edilen katmanlar (Obstacle, Building).")]
        [SerializeField] private LayerMask dropBlockMask;

        private Inventory inventory;
        private Health health;
        private PlayerStats stats;
        private PlayerController controller;
        private WeaponController weapons;

        public Inventory Inventory => inventory;

        /// <summary>Yere eşya düşürmek için kullanılan prefab (güncelleme paketi: zombi ganimeti de bunu kullanır).</summary>
        public ItemPickup PickupPrefab => pickupPrefab;

        /// <summary>Oyuncuya gösterilecek kısa mesaj ("Envanter dolu" gibi). PickupFeedUI dinler.</summary>
        public event Action<string> MessageRaised;

        private void Awake()
        {
            inventory = GetComponent<Inventory>();
            health = GetComponent<Health>();
            stats = GetComponent<PlayerStats>();
            controller = GetComponent<PlayerController>();
            weapons = GetComponent<WeaponController>();

            foreach (ItemStack stack in startingItems)
            {
                if (stack != null && !stack.IsEmpty) inventory.TryAdd(stack.item, stack.amount);
            }
        }

        // ---------------- Toplama ----------------

        /// <summary>
        /// Yerden ya da sandıktan eşya alır. Dönüş: envantere giren miktar.
        /// Sığmayan kısım çağıran tarafta kalır (yerdeki eşya yerde kalır).
        /// </summary>
        public int Collect(ItemData item, int amount)
        {
            if (item == null || amount <= 0) return 0;

            int added = inventory.TryAdd(item, amount);
            if (added > 0) GameEvents.RaiseItemCollected(item, added);
            if (added < amount) Notify("Envanter dolu!");
            return added;
        }

        // ---------------- Kullanma ----------------

        /// <summary>Kutudaki eşyayı kullanır. Dönüş: kullanıldı mı.</summary>
        public bool UseItemInSlot(int slotIndex)
        {
            ItemStack slot = inventory.GetSlot(slotIndex);
            if (slot == null || slot.IsEmpty) return false;
            if (health != null && health.IsDead) return false;

            ItemData item = slot.item;

            if (item.IsWeapon)
            {
                if (weapons == null) return false;
                if (!weapons.IsUnlocked(item.Weapon))
                {
                    Notify($"{item.Weapon.DisplayName} {item.Weapon.RequiredLevel}. seviyede açılır (şu an {weapons.PlayerLevel})");
                    return false;
                }
                weapons.Equip(item.Weapon);
                Notify($"{item.Weapon.DisplayName} eline alındı");
                return true;
            }

            if (!item.HasUseEffect)
            {
                Notify($"{item.DisplayName} kullanılamaz");
                return false;
            }

            bool helpsHealth = item.HealthRestore > 0f && health != null && health.Current < health.Max;
            bool helpsHunger = item.HungerRestore > 0f && stats != null && stats.Hunger < stats.MaxHunger;
            bool helpsStamina = item.StaminaRestore > 0f && stats != null && stats.Stamina < stats.MaxStamina;
            if (!helpsHealth && !helpsHunger && !helpsStamina)
            {
                Notify("Şu an buna ihtiyacın yok");
                return false;
            }

            if (item.HealthRestore > 0f && health != null) health.Heal(item.HealthRestore);
            if (item.HungerRestore > 0f && stats != null) stats.Eat(item.HungerRestore);
            if (item.StaminaRestore > 0f && stats != null) stats.RestoreStamina(item.StaminaRestore);

            inventory.RemoveFromSlot(slotIndex, 1);
            GameEvents.RaiseItemUsed(item);
            Notify($"{item.DisplayName} kullanıldı");
            return true;
        }

        // ---------------- Bırakma ----------------

        /// <summary>Kutudan eşya bırakır; yere ItemPickup olarak düşer. Dönüş: bırakılan miktar.</summary>
        public int DropFromSlot(int slotIndex, int amount)
        {
            ItemStack slot = inventory.GetSlot(slotIndex);
            if (slot == null || slot.IsEmpty || amount <= 0) return 0;

            if (pickupPrefab == null)
            {
                Debug.LogError("[PlayerInventory] 'Pickup Prefab' alanı boş. Prefabs/Items/ItemPickup'ı ata.", this);
                return 0;
            }

            ItemData item = slot.item;
            int removed = inventory.RemoveFromSlot(slotIndex, amount);
            if (removed <= 0) return 0;

            ItemPickup.Spawn(pickupPrefab, item, removed, GetDropPosition());
            Notify($"{item.DisplayName} x{removed} bırakıldı");
            return removed;
        }

        private Vector2 GetDropPosition()
        {
            Vector2 origin = transform.position;
            Vector2 facing = controller != null ? controller.FacingDirection : Vector2.down;
            if (facing.sqrMagnitude < 0.01f) facing = Vector2.down;

            Vector2 target = origin + facing.normalized * dropDistance + UnityEngine.Random.insideUnitCircle * 0.15f;
            if (dropBlockMask.value != 0 && Physics2D.Linecast(origin, target, dropBlockMask))
            {
                target = origin; // Önü duvar: ayağının dibine bırak.
            }
            return target;
        }

        // ---------------- Silah ve mühimmat (WeaponController kullanır) ----------------

        /// <summary>Envanterdeki silah eşyalarının silahları.</summary>
        public List<WeaponData> GetCarriedWeapons()
        {
            List<WeaponData> result = new List<WeaponData>();
            for (int i = 0; i < inventory.Capacity; i++)
            {
                ItemStack slot = inventory.GetSlot(i);
                if (!slot.IsEmpty && slot.item.IsWeapon && !result.Contains(slot.item.Weapon))
                {
                    result.Add(slot.item.Weapon);
                }
            }
            return result;
        }

        public int CountItem(ItemData item) => inventory.Count(item);

        /// <summary>Mermi gibi eşyaları harcar. Dönüş: harcanan miktar.</summary>
        public int Consume(ItemData item, int amount) => inventory.Remove(item, amount);

        public void Notify(string message)
        {
            if (!string.IsNullOrEmpty(message)) MessageRaised?.Invoke(message);
        }
    }
}
