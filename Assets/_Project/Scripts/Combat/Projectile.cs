using LastHaven.Effects;
using UnityEngine;

namespace LastHaven.Combat
{
    /// <summary>
    /// Ateşli silah mermisi ve Tükürücü zombinin asidi. Fizik bileşeni gerektirmez: her fizik adımında önündeki
    /// mesafeyi ışınla (Raycast) kontrol eder, bu yüzden hızlı mermiler duvarın içinden geçmez.
    /// Bir düşmana veya engele çarpınca yok olur.
    ///
    /// Konum: Projectile prefab'ının kökü (SpriteRenderer ile birlikte). Sprite sağa bakmalı.
    /// Not: Phase 10'da performans için nesne havuzu (pooling) eklenecek.
    /// </summary>
    [DisallowMultipleComponent]
    public class Projectile : MonoBehaviour
    {
        [Tooltip("Merminin çarpabileceği katmanlar: Enemy, Obstacle, Building.")]
        [SerializeField] private LayerMask hitMask;

        [Tooltip("Mermi ne olursa olsun en fazla bu kadar saniye yaşar.")]
        [SerializeField, Min(0.1f)] private float maxLifetime = 3f;

        [Header("Çarpma efekti (0 parçacık = efekt yok)")]
        [SerializeField, Min(0)] private int impactParticles;
        [SerializeField] private Color impactColor = Color.white;

        private Vector2 direction;
        private float speed;
        private float damage;
        private float knockbackForce;
        private Team team;
        private GameObject source;
        private float dieAt;
        private bool launched;

        public void Launch(Vector2 dir, float projectileSpeed, float projectileDamage, float knockback,
                           Team sourceTeam, GameObject sourceObject, float range)
        {
            direction = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            speed = Mathf.Max(0.1f, projectileSpeed);
            damage = projectileDamage;
            knockbackForce = knockback;
            team = sourceTeam;
            source = sourceObject;
            dieAt = Time.time + Mathf.Min(maxLifetime, range / speed);
            transform.right = direction; // Sprite'ı uçuş yönüne çevir.
            launched = true;
        }

        private void FixedUpdate()
        {
            if (!launched) return;

            Vector2 position = transform.position;
            float distance = speed * Time.fixedDeltaTime;
            RaycastHit2D hit = Physics2D.Raycast(position, direction, distance, hitMask);

            if (hit.collider != null)
            {
                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (target != null && !target.IsDead && target.Team != team)
                {
                    target.TakeDamage(new DamageInfo(damage, team, source, hit.point, direction * knockbackForce));
                }
                if (impactParticles > 0) EffectsManager.Burst(hit.point, impactColor, impactParticles);
                Destroy(gameObject);
                return;
            }

            transform.position = position + direction * distance;

            if (Time.time >= dieAt)
            {
                Destroy(gameObject);
            }
        }
    }
}
