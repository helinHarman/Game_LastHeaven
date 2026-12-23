using System;
using System.Collections.Generic;
using LastHaven.ResourceManagement;
using UnityEngine;

namespace LastHaven.Building
{
    public enum BuildingCategory
    {
        Wall,
        Storage,
        Medical,
        Armory,
        Production,
        Defense
    }

    /// <summary>Bir inşa/yükseltme bedelinin tek satırı: (kaynak türü, miktar). Ör. 6 Odun.</summary>
    [Serializable]
    public class ResourceCost
    {
        public ResourceType type = ResourceType.Wood;
        [Min(1)] public int amount = 1;

        public ResourceCost() { }

        public ResourceCost(ResourceType type, int amount)
        {
            this.type = type;
            this.amount = amount;
        }
    }

    /// <summary>Bir yapının tek seviyesi. Seviye 1 = ilk inşa.</summary>
    [Serializable]
    public class BuildingLevel
    {
        [Tooltip("Ör. 'Basit ahşap duvar'.")]
        public string levelName = "Seviye 1";
        public Sprite sprite;
        [Tooltip("Güncelleme paketi: yan (dikey) çit için yandan görünen sprite. Boşsa normal sprite kullanılır.")]
        public Sprite spriteVertical;
        public List<ResourceCost> cost = new List<ResourceCost>();
        [Tooltip("Bu seviyeyi açmak için gereken oyuncu seviyesi.")]
        [Min(1)] public int requiredPlayerLevel = 1;
        [Tooltip("Duvarlar için dayanıklılık. Diğer yapılarda kullanılmaz.")]
        [Min(1f)] public float maxHealth = 100f;
        [Tooltip("Yapıya göre anlamı değişir: depo = ek kapasite, bostan = günlük yiyecek, revir = iyileştirme, cephanelik = mermi.")]
        public int effectValue;
    }

    /// <summary>
    /// Bir yapının verisi (duvar, depo, revir, cephanelik, bostan...). Seviyeler sırayla açılır.
    /// Oluşturma: Project'te sağ tık > Create > LAST HAVEN > Building Data
    /// (veya "LAST HAVEN > Create Phase 6 Buildings" aracı hazırlarını üretir).
    /// </summary>
    [CreateAssetMenu(fileName = "Building_New", menuName = "LAST HAVEN/Building Data", order = 40)]
    public class BuildingData : ScriptableObject
    {
        [field: SerializeField] public string BuildingId { get; private set; } = "building";
        [field: SerializeField] public string DisplayName { get; private set; } = "Yapı";
        [field: SerializeField, TextArea(2, 4)] public string Description { get; private set; }
        [field: SerializeField] public Sprite Icon { get; private set; }
        [field: SerializeField] public BuildingCategory Category { get; private set; } = BuildingCategory.Wall;
        [field: SerializeField] public List<BuildingLevel> Levels { get; private set; } = new List<BuildingLevel>();

        public int MaxLevel => Levels.Count;

        /// <summary>1'den başlayan seviye numarasıyla seviye verisi; yoksa null.</summary>
        public BuildingLevel GetLevel(int level)
        {
            if (level < 1 || level > Levels.Count) return null;
            return Levels[level - 1];
        }
    }
}
