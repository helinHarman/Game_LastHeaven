using System;
using UnityEngine;

namespace LastHaven.Combat
{
    /// <summary>
    /// Can sistemi. Oyuncu, zombi ve ileride duvarlar aynı scripti kullanır.
    /// Sadece canı tutar ve olay yayınlar; ölünce ne olacağına diğer scriptler karar verir.
    ///
    /// Konum: Hasar alabilen nesnenin KÖK nesnesi.
    /// </summary>
    [DisallowMultipleComponent]
    public class Health : MonoBehaviour, IDamageable
    {
        [Tooltip("Bu nesnenin takımı. Aynı takımdan gelen hasar yok sayılır.")]
        [SerializeField] private Team team = Team.Neutral;

        [SerializeField, Min(1f)] private float maxHealth = 100f;

        [Tooltip("Hasar aldıktan sonra kaç saniye tekrar hasar almaz. Oyuncu için ~0.6, zombi için 0.")]
        [SerializeField, Min(0f)] private float invulnerabilityTime;

        [Tooltip("Her hasarı Console'a yazar. Test için.")]
        [SerializeField] private bool logDamage;

        private float invulnerableUntil;

        public Team Team => team;
        public float Current { get; private set; }
        public float Max => maxHealth;
        public float Normalized => maxHealth > 0f ? Current / maxHealth : 0f;
        public bool IsDead { get; private set; }

        /// <summary>(hasar bilgisi, gerçekte düşen can miktarı)</summary>
        public event Action<DamageInfo, float> Damaged;
        public event Action<float> Healed;
        public event Action<DamageInfo> Died;
        /// <summary>(şimdiki can, maksimum can)</summary>
        public event Action<float, float> Changed;

        private void Awake()
        {
            Current = maxHealth;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead || info.Amount <= 0f) return;
            if (info.SourceTeam != Team.Neutral && info.SourceTeam == team) return;
            if (Time.time < invulnerableUntil) return;

            float before = Current;
            Current = Mathf.Max(0f, Current - info.Amount);
            float applied = before - Current;
            invulnerableUntil = Time.time + invulnerabilityTime;
            IsDead = Current <= 0f;

            if (logDamage)
            {
                Debug.Log($"[Health] {name}: -{applied:0.#} can ({Current:0.#}/{maxHealth:0.#})", this);
            }

            Damaged?.Invoke(info, applied);
            Changed?.Invoke(Current, maxHealth);

            if (IsDead)
            {
                Died?.Invoke(info);
            }
        }

        public void Heal(float amount)
        {
            if (IsDead || amount <= 0f) return;
            Current = Mathf.Min(maxHealth, Current + amount);
            Healed?.Invoke(amount);
            Changed?.Invoke(Current, maxHealth);
        }

        /// <summary>Maksimum canı değiştirir (geliştirmeler, Phase 8).</summary>
        public void SetMaxHealth(float value, bool fillToMax)
        {
            maxHealth = Mathf.Max(1f, value);
            Current = fillToMax ? maxHealth : Mathf.Min(Current, maxHealth);
            Changed?.Invoke(Current, maxHealth);
        }

        /// <summary>Canı doğrudan ayarlar (sahne geçişinde GameSession geri yükler). Phase 7'de eklendi.</summary>
        public void SetCurrent(float value)
        {
            Current = Mathf.Clamp(value, 0f, maxHealth);
            IsDead = Current <= 0f;
            Changed?.Invoke(Current, maxHealth);
        }

        /// <summary>Canı sıfırdan kurar (zombiler EnemyData'dan çağırır).</summary>
        public void Initialize(float max)
        {
            maxHealth = Mathf.Max(1f, max);
            Current = maxHealth;
            IsDead = false;
            Changed?.Invoke(Current, maxHealth);
        }
    }
}
