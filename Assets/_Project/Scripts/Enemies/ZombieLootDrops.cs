using System;
using System.Collections.Generic;
using LastHaven.AI;
using LastHaven.Core;
using LastHaven.InventorySystem;
using LastHaven.Items;
using LastHaven.SaveSystem;
using UnityEngine;

namespace LastHaven.Enemies
{
    /// <summary>
    /// Güncelleme paketi: zombi ölünce sadece altın değil, yere rastgele kaynak da düşer
    /// (odun, metal hurda, konserve, su, bandaj, mermi...). Yerdeki eşya E ile toplanır.
    /// - Eşyalar kayıt veritabanından (GameDatabase) ItemId ile bulunur; prefab oyuncunun PlayerInventory'sindeki
    ///   "Pickup Prefab"tir. Yeni bir şey bağlamak gerekmez.
    /// - Yerde çok eşya birikmesin diye en eski olanlar silinir; toplanmayan eşya birkaç dakika sonra kaybolur.
    ///
    /// Konum: Kendiliğinden kurulur (UpdatePackBootstrap).
    /// </summary>
    [DisallowMultipleComponent]
    public class ZombieLootDrops : MonoBehaviour
    {
        [Serializable]
        public class DropEntry
        {
            public string itemId;
            [Min(0f)] public float weight = 1f;
            [Min(1)] public int min = 1;
            [Min(1)] public int max = 1;
            [Tooltip("Bu eşya en erken bu oyuncu seviyesinde düşer.")]
            [Min(1)] public int minPlayerLevel = 1;

            public DropEntry(string id, float weight, int min, int max, int minLevel = 1)
            {
                itemId = id;
                this.weight = weight;
                this.min = min;
                this.max = max;
                minPlayerLevel = minLevel;
            }
        }

        [Tooltip("Bir zombinin en az bir eşya düşürme olasılığı.")]
        [SerializeField, Range(0f, 1f)] private float dropChance = 0.8f;
        [Tooltip("İlk eşyadan sonra ikinci bir eşya düşme olasılığı.")]
        [SerializeField, Range(0f, 1f)] private float secondDropChance = 0.25f;
        [SerializeField, Min(10f)] private float despawnSeconds = 180f;
        [SerializeField, Min(5)] private int maxLooseDrops = 40;

        [SerializeField]
        private List<DropEntry> table = new List<DropEntry>
        {
            new DropEntry("wood", 30f, 1, 3),
            new DropEntry("metal", 26f, 1, 2),
            new DropEntry("canned_food", 12f, 1, 1),
            new DropEntry("water_bottle", 10f, 1, 1),
            new DropEntry("bandage", 8f, 1, 1),
            new DropEntry("pistol_ammo", 10f, 2, 5, 3),
            new DropEntry("medicine", 3f, 1, 1, 2)
        };

        private readonly List<(ItemPickup pickup, float time)> drops = new List<(ItemPickup, float)>();
        private PlayerInventory playerInventory;

        private void OnEnable() => GameEvents.EnemyKilled += OnEnemyKilled;
        private void OnDisable() => GameEvents.EnemyKilled -= OnEnemyKilled;

        private void OnEnemyKilled(EnemyData enemy, Vector3 position)
        {
            if (UnityEngine.Random.value > dropChance) return;
            ItemPickup prefab = GetPickupPrefab(out int level);
            GameDatabase database = SaveManager.Instance != null ? SaveManager.Instance.Database : null;
            if (prefab == null || database == null) return;

            Drop(prefab, database, level, position);
            if (UnityEngine.Random.value < secondDropChance) Drop(prefab, database, level, position);
        }

        private void Drop(ItemPickup prefab, GameDatabase database, int level, Vector3 position)
        {
            DropEntry entry = PickEntry(level);
            ItemData item = entry != null ? database.FindItem(entry.itemId) : null;
            if (item == null) return;

            int amount = UnityEngine.Random.Range(entry.min, entry.max + 1);
            Vector2 point = FindDropPoint(position);
            ItemPickup pickup = ItemPickup.Spawn(prefab, item, amount, point);
            if (pickup == null) return;

            drops.Add((pickup, Time.time));
            Cleanup(true);
        }

        private DropEntry PickEntry(int level)
        {
            float total = 0f;
            foreach (DropEntry e in table)
            {
                if (e != null && level >= e.minPlayerLevel) total += e.weight;
            }
            if (total <= 0f) return null;
            float roll = UnityEngine.Random.value * total;
            foreach (DropEntry e in table)
            {
                if (e == null || level < e.minPlayerLevel) continue;
                roll -= e.weight;
                if (roll <= 0f) return e;
            }
            return null;
        }

        private static Vector2 FindDropPoint(Vector3 position)
        {
            Vector2 point = (Vector2)position + UnityEngine.Random.insideUnitCircle * 0.35f;
            PathfindingGrid grid = PathfindingGrid.Instance;
            if (grid != null && grid.IsReady && !grid.IsWalkable(point) &&
                grid.TryGetNearestWalkable(grid.WorldToCell(point), 2, out Vector3Int cell))
            {
                point = grid.CellToWorld(cell);
            }
            return point;
        }

        private ItemPickup GetPickupPrefab(out int level)
        {
            level = 1;
            if (playerInventory == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                playerInventory = player != null ? player.GetComponent<PlayerInventory>() : null;
            }
            if (playerInventory == null) return null;
            Progression.PlayerProgression progression = playerInventory.GetComponent<Progression.PlayerProgression>();
            if (progression != null) level = progression.Level;
            return playerInventory.PickupPrefab;
        }

        private void Update()
        {
            if (drops.Count > 0 && Time.frameCount % 30 == 0) Cleanup(false);
        }

        private void Cleanup(bool enforceLimit)
        {
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                ItemPickup pickup = drops[i].pickup;
                if (pickup == null)
                {
                    drops.RemoveAt(i);
                }
                else if (Time.time - drops[i].time > despawnSeconds)
                {
                    Destroy(pickup.gameObject);
                    drops.RemoveAt(i);
                }
            }
            while (enforceLimit && drops.Count > maxLooseDrops)
            {
                if (drops[0].pickup != null) Destroy(drops[0].pickup.gameObject);
                drops.RemoveAt(0);
            }
        }
    }
}
