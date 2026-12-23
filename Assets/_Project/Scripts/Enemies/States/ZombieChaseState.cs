using UnityEngine;

namespace LastHaven.Enemies.States
{
    /// <summary>
    /// 3. CHASE: Oyuncuyu takip eder.
    /// - Görüyor ve arada engel yoksa düz koşar; engel varsa A* yolu kullanır.
    /// - Saldırı menziline girince Attack (Tükürücü ise tükürme menziline girince Spit).
    /// - Gözden kaybederse son görüldüğü yere gider; hafıza süresi dolarsa Return.
    /// </summary>
    public class ZombieChaseState : ZombieState
    {
        private const float RepathInterval = 0.4f;

        private float repathTimer;
        private bool searchingLastKnown;

        public ZombieChaseState(ZombieController zombie) : base(zombie) { }

        public override string Name => "Chase";

        public override void Enter()
        {
            repathTimer = 0f;
            searchingLastKnown = false;
            Zombie.ClearPath();
        }

        public override void Tick(float deltaTime)
        {
            if (!Zombie.HasTarget)
            {
                Zombie.ChangeState(Zombie.ReturnState);
                return;
            }

            bool visible = Zombie.CanSeeTarget(Data.LoseSightRange);
            repathTimer -= deltaTime;

            if (visible)
            {
                searchingLastKnown = false;

                if (Zombie.IsSpitter && Zombie.DistanceToTarget <= Data.SpitRange && Zombie.HasLineOfFire)
                {
                    Zombie.ChangeState(Zombie.SpitState);
                    return;
                }

                if (Zombie.DistanceToTarget <= Data.AttackRange)
                {
                    Zombie.ChangeState(Zombie.AttackState);
                    return;
                }

                Vector2 targetPosition = Zombie.Target.position;
                if (Zombie.HasDirectPathTo(targetPosition))
                {
                    Zombie.ClearPath();
                    Zombie.MoveDirectlyTowards(targetPosition, Data.ChaseSpeed);
                }
                else
                {
                    if (repathTimer <= 0f || !Zombie.HasPath)
                    {
                        Zombie.SetDestination(targetPosition);
                        repathTimer = RepathInterval;
                    }
                    Zombie.FollowPath(Data.ChaseSpeed);
                }
                return;
            }

            // Gözden kaybetti.
            if (Time.time - Zombie.LastSeenTime > Data.MemoryDuration)
            {
                Zombie.ChangeState(Zombie.ReturnState);
                return;
            }

            if (!searchingLastKnown)
            {
                searchingLastKnown = true;
                Zombie.SetDestination(Zombie.LastKnownTargetPosition);
            }

            if (Zombie.FollowPath(Data.ChaseSpeed))
            {
                // Son görülen yere vardı, kimse yok.
                Zombie.ChangeState(Zombie.ReturnState);
            }
        }
    }
}
