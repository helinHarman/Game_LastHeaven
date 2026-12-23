using System;
using LastHaven.Core;
using LastHaven.Enemies;
using UnityEngine;

namespace LastHaven.Progression
{
    /// <summary>Kaydedilecek ilerleme verisi (Phase 9'da Save sistemi bunu saklayacak).</summary>
    [Serializable]
    public class ProgressionData
    {
        public int level = 1;
        public int xp;
        public int gold;
    }

    /// <summary>
    /// XP, seviye ve altın. Zombi öldürmek ve zombilere hasar vermek otomatik ödül verir
    /// (GameEvents üzerinden). Görevler, keşif ve inşa ödülleri ileride AddXp/AddGold ile eklenecek.
    /// Her seviye atlamada (goldPerLevel × yeni seviye) altın verilir.
    ///
    /// Konum: Player prefab'ının KÖK nesnesi.
    /// Not: Sahneler arası taşıma Phase 7'de GameSession ile yapılacak; veri ayrı bir sınıfta tutuluyor.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerProgression : MonoBehaviour
    {
        [Header("Seviye eğrisi")]
        [Tooltip("1. seviyeden 2. seviyeye geçmek için gereken XP.")]
        [SerializeField, Min(1)] private int baseXpToLevel = 100;
        [Tooltip("Her seviyede gereken XP'nin büyüme hızı. 1.5 = seviye^1.5 oranında artar.")]
        [SerializeField, Min(1f)] private float xpGrowth = 1.5f;
        [SerializeField, Min(1)] private int maxLevel = 30;

        [Header("Altın")]
        [Tooltip("Seviye atlayınca verilen altın = bu sayı × yeni seviye.")]
        [SerializeField, Min(0)] private int goldPerLevel = 25;

        [Header("Veri")]
        [SerializeField] private ProgressionData data = new ProgressionData();
        [SerializeField] private bool logRewards = true;

        private float pendingDamageGold;

        public int Level => data.level;
        public int Xp => data.xp;
        public int Gold => data.gold;
        public int XpToNextLevel => Mathf.RoundToInt(baseXpToLevel * Mathf.Pow(data.level, xpGrowth));
        public bool IsMaxLevel => data.level >= maxLevel;
        public ProgressionData Data => data;

        /// <summary>(şimdiki XP, sonraki seviye için gereken XP)</summary>
        public event Action<int, int> XpChanged;
        public event Action<int> LevelChanged;
        public event Action<int> GoldChanged;

        // ---- Güncelleme paketi: görsel geri bildirim için statik olaylar ----
        /// <summary>Altın kazanıldı: (miktar, dünyadaki çıkış noktası). Coin ikonlarını CoinEffects çizer.</summary>
        public static event Action<int, Vector3> GoldGainedAt;
        /// <summary>XP kazanıldı: (miktar, dünyadaki çıkış noktası).</summary>
        public static event Action<int, Vector3> XpGainedAt;
        /// <summary>Oyuncu seviye atladı: (yeni seviye). Kayıttan yüklemede ÇAĞRILMAZ.</summary>
        public static event Action<int> LeveledUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            GoldGainedAt = null;
            XpGainedAt = null;
            LeveledUp = null;
        }

        private void OnEnable()
        {
            GameEvents.EnemyKilled += OnEnemyKilled;
            GameEvents.EnemyDamagedByPlayer += OnEnemyDamaged;
        }

        private void OnDisable()
        {
            GameEvents.EnemyKilled -= OnEnemyKilled;
            GameEvents.EnemyDamagedByPlayer -= OnEnemyDamaged;
        }

        private void Start()
        {
            XpChanged?.Invoke(data.xp, XpToNextLevel);
            LevelChanged?.Invoke(data.level);
            GoldChanged?.Invoke(data.gold);
        }

        public void AddXp(int amount) => AddXp(amount, transform.position);

        /// <summary>XP ekler; 'origin' noktasında "+XP" yazısı çıkar (güncelleme paketi).</summary>
        public void AddXp(int amount, Vector3 origin)
        {
            if (amount <= 0 || IsMaxLevel) return;
            data.xp += amount;
            XpGainedAt?.Invoke(amount, origin);

            while (!IsMaxLevel && data.xp >= XpToNextLevel)
            {
                data.xp -= XpToNextLevel;
                data.level++;
                int reward = goldPerLevel * data.level;
                if (logRewards) Debug.Log($"[Progression] SEVİYE ATLADIN! Seviye {data.level}, +{reward} altın");
                LevelChanged?.Invoke(data.level);
                LeveledUp?.Invoke(data.level);
                AddGold(reward);
            }

            if (IsMaxLevel) data.xp = 0;
            XpChanged?.Invoke(data.xp, XpToNextLevel);
        }

        public void AddGold(int amount) => AddGold(amount, transform.position, true);

        /// <summary>Altın ekler. showCoins: 'origin' noktasından coin ikonları fırlar (güncelleme paketi).</summary>
        public void AddGold(int amount, Vector3 origin, bool showCoins = true)
        {
            if (amount <= 0) return;
            data.gold += amount;
            GoldChanged?.Invoke(data.gold);
            if (showCoins) GoldGainedAt?.Invoke(amount, origin);
        }

        /// <summary>Seviye, XP ve altını doğrudan ayarlar (sahne geçişinde GameSession geri yükler). Phase 7'de eklendi.</summary>
        public void Restore(int level, int xp, int gold)
        {
            data.level = Mathf.Clamp(level, 1, maxLevel);
            data.xp = Mathf.Max(0, xp);
            data.gold = Mathf.Max(0, gold);
            LevelChanged?.Invoke(data.level);
            XpChanged?.Invoke(data.xp, XpToNextLevel);
            GoldChanged?.Invoke(data.gold);
        }

        /// <summary>Altın harcar. Yetmiyorsa false döner ve hiçbir şey değişmez.</summary>
        public bool TrySpendGold(int amount)
        {
            if (amount < 0 || data.gold < amount) return false;
            data.gold -= amount;
            GoldChanged?.Invoke(data.gold);
            return true;
        }

        private void OnEnemyKilled(EnemyData enemy, Vector3 position)
        {
            if (enemy == null) return;
            if (logRewards) Debug.Log($"[Progression] {enemy.DisplayName} öldü: +{enemy.XpReward} XP, +{enemy.GoldReward} altın");
            AddGold(enemy.GoldReward, position + new Vector3(0f, 0.5f, 0f));
            AddXp(enemy.XpReward, position + new Vector3(0f, 1f, 0f));
        }

        private void OnEnemyDamaged(EnemyData enemy, float amount)
        {
            if (enemy == null || enemy.GoldPerDamage <= 0f) return;
            pendingDamageGold += amount * enemy.GoldPerDamage;
            int whole = Mathf.FloorToInt(pendingDamageGold);
            if (whole > 0)
            {
                pendingDamageGold -= whole;
                AddGold(whole, transform.position, false); // Vuruş başına küçük altın: ikon yağmuru olmasın.
            }
        }
    }
}
