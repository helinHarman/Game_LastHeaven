using LastHaven.Audio;
using LastHaven.Combat;
using UnityEngine;

namespace LastHaven.Enemies
{
    /// <summary>
    /// Zombinin saldırıları: oyuncuya yakından vurma, duvara vurma ve asit tükürme.
    /// Ne zaman saldırılacağına durumlar (Attack, Siege, Spit) karar verir; burası sadece hasarı uygular.
    /// Bir nesneye eklenmez; ZombieController oluşturur ve kullanır.
    /// </summary>
    public class ZombieCombat
    {
        private readonly GameObject owner;
        private readonly EnemyData data;
        private readonly Rigidbody2D body;
        private readonly EnemyVision vision;
        private readonly ZombieTargeting targeting;

        public ZombieCombat(GameObject owner, EnemyData data, Rigidbody2D body, EnemyVision vision, ZombieTargeting targeting)
        {
            this.owner = owner;
            this.data = data;
            this.body = body;
            this.vision = vision;
            this.targeting = targeting;
        }

        /// <summary>Asidin nişan noktası: oyuncunun gövdesi.</summary>
        private Vector2 SpitAimPoint => (Vector2)targeting.Target.position + new Vector2(0f, 0.25f);

        /// <summary>Ağızdan oyuncuya giden yol açık mı? (asit duvar köşesine çarpmasın)</summary>
        public bool HasLineOfFire => targeting.HasTarget && vision.HasClearPath(vision.EyePosition, SpitAimPoint, 0.15f);

        /// <summary>Hedef hâlâ yakındaysa ve arada duvar yoksa hasar verir.</summary>
        public void HitTarget()
        {
            if (!targeting.HasTarget) return;
            if (targeting.Distance > data.AttackRange * 1.25f) return;
            if (!vision.CanSee(targeting.AimPoint, data.AttackRange * 1.5f)) return;

            Vector2 targetPosition = targeting.Target.position;
            Vector2 direction = (targetPosition - body.position).normalized;
            targeting.TargetHealth.TakeDamage(new DamageInfo(data.AttackDamage, Team.Enemy, owner,
                                                             targetPosition, direction * data.AttackKnockback));
        }

        /// <summary>Bir yapıya (duvar) hasar verir.</summary>
        public void HitStructure(Health structure)
        {
            structure.TakeDamage(new DamageInfo(data.AttackDamage, Team.Enemy, owner, structure.transform.position, Vector2.zero));
        }

        /// <summary>Oyuncunun o anki yerine asit fırlatır.</summary>
        public void Spit()
        {
            if (!targeting.HasTarget) return;
            Vector2 mouth = vision.EyePosition;
            Vector2 direction = SpitAimPoint - mouth;

            Projectile acid = Object.Instantiate(data.SpitPrefab, mouth, Quaternion.identity);
            acid.Launch(direction, data.SpitSpeed, data.AttackDamage, data.AttackKnockback,
                        Team.Enemy, owner, data.SpitRange * 1.5f);

            AudioManager sounds = AudioManager.Instance;
            if (sounds != null && sounds.Library != null)
            {
                sounds.PlaySfxAtPosition(sounds.Library.ZombieAttack, mouth, 0.8f);
            }
        }
    }
}
