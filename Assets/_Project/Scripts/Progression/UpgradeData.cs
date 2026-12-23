using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastHaven.Progression
{
    public enum UpgradeStat
    {
        /// <summary>Azami can (+değer).</summary>
        MaxHealth,
        /// <summary>Azami stamina (+değer).</summary>
        MaxStamina,
        /// <summary>Hareket hızı (+değer, 0.05 = %5).</summary>
        MoveSpeed,
        /// <summary>Tüm silahların hasarı (+değer, 0.1 = %10).</summary>
        AttackDamage
    }

    [Serializable]
    public class UpgradeLevel
    {
        [Min(0)] public int goldCost = 50;
        [Min(1)] public int requiredPlayerLevel = 1;
        [Tooltip("Bu seviyedeki TOPLAM bonus (öncekilerin üstüne eklenmez). Ör. can: 20, 45, 75.")]
        public float totalBonus = 20f;
    }

    /// <summary>
    /// Altınla alınan karakter geliştirmesi (GDD 8: hareket hızı, saldırı gücü, sağlık ve dayanıklılık).
    /// Seviyeler sırayla alınır. Konum: ScriptableObjects/Upgrades ("Create Phase 8 Content" oluşturur).
    /// </summary>
    [CreateAssetMenu(fileName = "Upgrade_New", menuName = "LAST HAVEN/Upgrade Data", order = 40)]
    public class UpgradeData : ScriptableObject
    {
        [field: SerializeField] public string UpgradeId { get; private set; } = "new_upgrade";
        [field: SerializeField] public string DisplayName { get; private set; } = "Geliştirme";
        [field: SerializeField, TextArea(2, 3)] public string Description { get; private set; } = "";
        [field: SerializeField] public UpgradeStat Stat { get; private set; } = UpgradeStat.MaxHealth;
        [field: SerializeField] public List<UpgradeLevel> Levels { get; private set; } = new List<UpgradeLevel>();

        public int MaxLevel => Levels.Count;

        /// <summary>1'den başlayan seviye; 0 ya da sınır dışıysa null.</summary>
        public UpgradeLevel GetLevel(int level) => level >= 1 && level <= Levels.Count ? Levels[level - 1] : null;

        public float BonusAt(int level) => level <= 0 ? 0f : GetLevel(Mathf.Min(level, Levels.Count))?.totalBonus ?? 0f;

        /// <summary>Ekranda görünen etki, ör. "+20 can" ya da "+%10 hız".</summary>
        public string FormatBonus(float bonus)
        {
            switch (Stat)
            {
                case UpgradeStat.MaxHealth: return $"+{bonus:0} can";
                case UpgradeStat.MaxStamina: return $"+{bonus:0} dayanıklılık";
                case UpgradeStat.MoveSpeed: return $"+%{bonus * 100f:0} hız";
                default: return $"+%{bonus * 100f:0} hasar";
            }
        }
    }
}
