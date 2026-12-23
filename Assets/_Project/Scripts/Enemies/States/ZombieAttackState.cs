using UnityEngine;

namespace LastHaven.Enemies.States
{
    /// <summary>
    /// 4. ATTACK: Oyuncuya yakın. Durur, ona döner, saldırı animasyonunu başlatır ve
    /// AttackWindup süresi sonra vurur. Oyuncu uzaklaşırsa Chase'e döner.
    /// </summary>
    public class ZombieAttackState : ZombieState
    {
        private bool hitPending;
        private float hitTime;

        public ZombieAttackState(ZombieController zombie) : base(zombie) { }

        public override string Name => "Attack";

        public override void Enter()
        {
            Zombie.Stop();
            Zombie.ClearPath();
            hitPending = false;
        }

        public override void Tick(float deltaTime)
        {
            if (!Zombie.HasTarget)
            {
                Zombie.ChangeState(Zombie.ReturnState);
                return;
            }

            Zombie.Stop();
            Zombie.Face((Vector2)Zombie.Target.position - Zombie.Body.position);

            if (hitPending)
            {
                if (Time.time >= hitTime)
                {
                    hitPending = false;
                    Zombie.PerformAttackHit();
                }
                return; // Vuruş bitmeden durum değiştirme.
            }

            bool inRange = Zombie.DistanceToTarget <= Data.AttackRange * 1.15f;
            if (!inRange || !Zombie.CanSeeTarget(Data.LoseSightRange))
            {
                Zombie.ChangeState(Zombie.ChaseState);
                return;
            }

            if (Time.time >= Zombie.NextAttackTime)
            {
                Zombie.PlayAttackAnimation();
                hitPending = true;
                hitTime = Time.time + Data.AttackWindup;
                Zombie.NextAttackTime = Time.time + Data.AttackCooldown;
            }
        }

        public override void Exit()
        {
            hitPending = false;
        }
    }
}
