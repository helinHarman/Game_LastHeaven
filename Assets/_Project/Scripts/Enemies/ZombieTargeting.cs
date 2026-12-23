using LastHaven.Combat;
using UnityEngine;

namespace LastHaven.Enemies
{
    /// <summary>
    /// Zombinin algısı: oyuncuyu bulur, görüp görmediğine bakar ve en son nerede gördüğünü hatırlar.
    /// Bir nesneye eklenmez; ZombieController oluşturur ve kullanır.
    /// </summary>
    public class ZombieTargeting
    {
        private const float SearchInterval = 1f;

        private readonly Rigidbody2D body;
        private readonly EnemyVision vision;
        private float nextSearchTime;

        public ZombieTargeting(Rigidbody2D body, EnemyVision vision)
        {
            this.body = body;
            this.vision = vision;
        }

        public Transform Target { get; private set; }
        public Health TargetHealth { get; private set; }
        public Vector2 LastKnownPosition { get; private set; }
        public float LastSeenTime { get; private set; } = float.NegativeInfinity;

        public bool HasTarget => Target != null && TargetHealth != null && !TargetHealth.IsDead;
        public Vector2 AimPoint => (Vector2)Target.position + new Vector2(0f, 0.5f);
        public float Distance => Target != null ? Vector2.Distance(body.position, Target.position) : float.PositiveInfinity;

        /// <summary>Hedef yoksa saniyede bir "Player" etiketli nesneyi arar.</summary>
        public void Acquire()
        {
            if (Target != null || Time.time < nextSearchTime) return;
            nextSearchTime = Time.time + SearchInterval;

            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                Target = player.transform;
                TargetHealth = player.GetComponent<Health>();
            }
        }

        /// <summary>Hedefi bu menzilde görüyorsa true. Görürse son görülen konumu günceller.</summary>
        public bool CanSee(float range)
        {
            if (!HasTarget) return false;
            if (!vision.CanSee(AimPoint, range)) return false;

            Remember(Target.position);
            return true;
        }

        /// <summary>Hedefin yerini ve şu anki zamanı hafızaya yazar.</summary>
        public void Remember(Vector2 position)
        {
            LastKnownPosition = position;
            LastSeenTime = Time.time;
        }
    }
}
