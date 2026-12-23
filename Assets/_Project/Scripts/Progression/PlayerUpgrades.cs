using System;
using System.Collections.Generic;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Player;
using UnityEngine;

namespace LastHaven.Progression
{
    /// <summary>
    /// Oyuncunun satın aldığı geliştirmeler. Seviyeler GameSession'da tutulur (harita değişince kaybolmaz)
    /// ve oyun başında / yeni haritada Health, PlayerStats'a uygulanır.
    /// GEÇİCİ: Oyun kapanınca sıfırlanır (Phase 9 kayıt sistemi).
    ///
    /// Konum: Player prefab'ının KÖK nesnesi ("Create Phase 8 Content" ekler ve listeyi doldurur).
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerUpgrades : MonoBehaviour
    {
        public const string PurchaseSignal = "upgrade_bought";

        [SerializeField] private List<UpgradeData> upgrades = new List<UpgradeData>();

        private readonly Dictionary<string, int> localLevels = new Dictionary<string, int>();
        private Health health;
        private PlayerStats stats;
        private PlayerProgression progression;
        private float baseMaxHealth;
        private float baseMaxStamina;

        public IReadOnlyList<UpgradeData> Upgrades => upgrades;
        public PlayerProgression Progression => progression;

        /// <summary>Bir geliştirme alındı ya da seviyeler uygulandı.</summary>
        public event Action Changed;

        private void Awake()
        {
            health = GetComponent<Health>();
            stats = GetComponent<PlayerStats>();
            progression = GetComponent<PlayerProgression>();
            if (health != null) baseMaxHealth = health.Max;
            if (stats != null) baseMaxStamina = stats.MaxStamina;
        }

        private void Start()
        {
            ApplyAll(false);
        }

        public int GetLevel(UpgradeData upgrade)
        {
            if (upgrade == null) return 0;
            string key = "upgrade:" + upgrade.UpgradeId;
            if (GameSession.Instance != null) return GameSession.Instance.GetInt(key, 0);
            return localLevels.TryGetValue(key, out int level) ? level : 0;
        }

        private void SetLevel(UpgradeData upgrade, int level)
        {
            string key = "upgrade:" + upgrade.UpgradeId;
            if (GameSession.Instance != null) GameSession.Instance.SetInt(key, level);
            else localLevels[key] = level;
        }

        /// <summary>Bir sonraki seviye alınabilir mi; değilse nedeni.</summary>
        public bool CanBuy(UpgradeData upgrade, out string reason)
        {
            reason = "";
            UpgradeLevel next = upgrade != null ? upgrade.GetLevel(GetLevel(upgrade) + 1) : null;
            if (next == null)
            {
                reason = "En yüksek seviyede";
                return false;
            }
            int playerLevel = progression != null ? progression.Level : 1;
            if (playerLevel < next.requiredPlayerLevel)
            {
                reason = $"Seviye {next.requiredPlayerLevel} gerekli";
                return false;
            }
            int gold = progression != null ? progression.Gold : 0;
            if (gold < next.goldCost)
            {
                reason = $"{next.goldCost - gold} altın eksik";
                return false;
            }
            return true;
        }

        /// <summary>Altını öder ve bir seviye yükseltir. Sonuç yazısını döner.</summary>
        public string Buy(UpgradeData upgrade)
        {
            if (!CanBuy(upgrade, out string reason)) return reason;
            int newLevel = GetLevel(upgrade) + 1;
            UpgradeLevel next = upgrade.GetLevel(newLevel);
            if (progression == null || !progression.TrySpendGold(next.goldCost)) return "Altın yetmedi.";

            SetLevel(upgrade, newLevel);
            ApplyAll(true);
            GameEvents.RaiseQuestSignal(PurchaseSignal);
            return $"{upgrade.DisplayName} seviye {newLevel}: {upgrade.FormatBonus(upgrade.BonusAt(newLevel))}";
        }

        /// <summary>Tüm geliştirmeleri karaktere uygular. healNewHealth: alınan can bonusu kadar iyileştir.</summary>
        public void ApplyAll(bool healNewHealth)
        {
            float healthBonus = 0f, staminaBonus = 0f, speedBonus = 0f, damageBonus = 0f;
            foreach (UpgradeData upgrade in upgrades)
            {
                if (upgrade == null) continue;
                float bonus = upgrade.BonusAt(GetLevel(upgrade));
                switch (upgrade.Stat)
                {
                    case UpgradeStat.MaxHealth: healthBonus += bonus; break;
                    case UpgradeStat.MaxStamina: staminaBonus += bonus; break;
                    case UpgradeStat.MoveSpeed: speedBonus += bonus; break;
                    case UpgradeStat.AttackDamage: damageBonus += bonus; break;
                }
            }

            if (health != null && baseMaxHealth > 0f)
            {
                float newMax = baseMaxHealth + healthBonus;
                float gained = newMax - health.Max;
                health.SetMaxHealth(newMax, false);
                if (healNewHealth && gained > 0f) health.Heal(gained);
            }
            if (stats != null)
            {
                if (baseMaxStamina > 0f) stats.SetMaxStamina(baseMaxStamina + staminaBonus);
                stats.MoveSpeedMultiplier = 1f + speedBonus;
                stats.AttackDamageMultiplier = 1f + damageBonus;
            }
            Changed?.Invoke();
        }
    }
}
