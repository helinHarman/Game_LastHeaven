using System;
using System.Collections.Generic;
using LastHaven.ResourceManagement;
using UnityEngine;

namespace LastHaven.Settlement
{
    /// <summary>
    /// Kasaba stokları: Odun, Metal, Yiyecek, Su, İlaç.
    /// Oyuncu malzemeleri depoya bırakır (StorageDepot); inşaat ve gün sonu tüketimi buradan düşer.
    /// Her kaynağın bir kapasitesi vardır (temel + Depo yapısının verdiği ek kapasite).
    ///
    /// Phase 9: Stoklar kayda yazılır (ExportStock / RestoreStock), yeni oyunda başlangıç stoğuna döner.
    ///
    /// Konum: _Systems prefab'ı (sahneler arası kalıcı). "Create Phase 6 Buildings" aracı ekler.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    [DisallowMultipleComponent]
    public class SettlementStorage : MonoBehaviour
    {
        [Serializable]
        public class StockEntry
        {
            public ResourceType type;
            [Min(0)] public int amount;
        }

        public static SettlementStorage Instance { get; private set; }

        [Tooltip("Oyun başındaki kasaba stokları.")]
        [SerializeField] private List<StockEntry> startingStock = new List<StockEntry>();

        [Tooltip("Depo yapısı yokken her kaynak için en fazla tutulabilecek miktar.")]
        [SerializeField, Min(1)] private int baseCapacity = 50;

        private readonly Dictionary<ResourceType, int> stock = new Dictionary<ResourceType, int>();
        private readonly Dictionary<string, int> capacityBonuses = new Dictionary<string, int>();

        /// <summary>Herhangi bir stok ya da kapasite değişti.</summary>
        public event Action Changed;

        /// <summary>Kasabada tutulan kaynaklar (HUD bu sırayla gösterir).</summary>
        public static readonly ResourceType[] TrackedTypes =
        {
            ResourceType.Wood, ResourceType.Metal, ResourceType.Food,
            ResourceType.Water, ResourceType.Medicine
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) return;
            Instance = this;
            ApplyStartingStock();
        }

        private void ApplyStartingStock()
        {
            stock.Clear();
            foreach (StockEntry entry in startingStock)
            {
                if (entry == null || entry.type == ResourceType.None) continue;
                stock[entry.type] = Mathf.Max(0, entry.amount);
            }
        }

        /// <summary>Yeni oyun: stokları başlangıç değerlerine döndürür, depo ek kapasitelerini siler.</summary>
        public void ResetToStartingStock()
        {
            ApplyStartingStock();
            capacityBonuses.Clear();
            Changed?.Invoke();
        }

        /// <summary>Kayıt için: sıfırdan büyük bütün stoklar.</summary>
        public Dictionary<ResourceType, int> ExportStock() => new Dictionary<ResourceType, int>(stock);

        /// <summary>Kayıttan yükleme: stokları aynen ayarlar (kapasiteye bakılmaz; yapılar kapasiteyi sonra ekler).</summary>
        public void RestoreStock(Dictionary<ResourceType, int> saved)
        {
            stock.Clear();
            if (saved != null)
            {
                foreach (KeyValuePair<ResourceType, int> pair in saved)
                {
                    if (pair.Key != ResourceType.None) stock[pair.Key] = Mathf.Max(0, pair.Value);
                }
            }
            capacityBonuses.Clear();
            Changed?.Invoke();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public int Get(ResourceType type) => stock.TryGetValue(type, out int value) ? value : 0;

        public int GetCapacity(ResourceType type)
        {
            int bonus = 0;
            foreach (int value in capacityBonuses.Values) bonus += value;
            return baseCapacity + bonus;
        }

        public int SpaceFor(ResourceType type) => Mathf.Max(0, GetCapacity(type) - Get(type));

        public bool Has(ResourceType type, int amount) => Get(type) >= amount;

        /// <summary>Kapasite kadarını ekler; eklenen miktarı döner.</summary>
        public int Add(ResourceType type, int amount)
        {
            if (type == ResourceType.None || amount <= 0) return 0;
            int added = Mathf.Min(amount, SpaceFor(type));
            if (added <= 0) return 0;
            stock[type] = Get(type) + added;
            Changed?.Invoke();
            return added;
        }

        /// <summary>Yeterince varsa düşer ve true döner; yoksa hiçbir şey düşmez.</summary>
        public bool Remove(ResourceType type, int amount)
        {
            if (amount <= 0) return true;
            if (!Has(type, amount)) return false;
            stock[type] = Get(type) - amount;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Olabildiğince düşer (yetmezse kalanı kadar); düşülen miktarı döner.</summary>
        public int RemoveUpTo(ResourceType type, int amount)
        {
            int removed = Mathf.Min(Get(type), Mathf.Max(0, amount));
            if (removed <= 0) return 0;
            stock[type] = Get(type) - removed;
            Changed?.Invoke();
            return removed;
        }

        /// <summary>Bir yapının verdiği ek kapasiteyi ayarlar (0 = kaldır). sourceId her yapı için benzersiz olmalı.</summary>
        public void SetCapacityBonus(string sourceId, int bonus)
        {
            if (string.IsNullOrEmpty(sourceId)) return;
            if (bonus <= 0) capacityBonuses.Remove(sourceId);
            else capacityBonuses[sourceId] = bonus;
            Changed?.Invoke();
        }
    }
}
