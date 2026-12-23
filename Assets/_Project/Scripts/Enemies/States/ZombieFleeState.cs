using UnityEngine;

namespace LastHaven.Enemies.States
{
    /// <summary>
    /// FLEE: Canı azaldı (FleeHealthRatio). Arkasını dönüp oyuncudan koşarak kaçar, bu sırada saldırmaz.
    /// - Yeterince uzaklaşınca Return (bölgesine döner).
    /// - Süre dolunca ya da köşeye sıkışınca Chase (dönüp son gücüyle savaşır).
    /// Bu duruma ZombieController.Update geçirir. Çıkınca FleeCooldown boyunca tekrar kaçamaz.
    /// </summary>
    public class ZombieFleeState : ZombieState
    {
        private const float RepathInterval = 0.5f;
        private const float StepDistance = 4f;

        private float endTime;
        private float repathTimer;

        public ZombieFleeState(ZombieController zombie) : base(zombie) { }

        public override string Name => "Flee";

        public override void Enter()
        {
            endTime = Time.time + Data.FleeDuration;
            repathTimer = 0f;
        }

        public override void Tick(float deltaTime)
        {
            if (!Zombie.HasTarget || Zombie.DistanceToTarget >= Data.FleeSafeDistance)
            {
                Zombie.ChangeState(Zombie.ReturnState);
                return;
            }

            if (Time.time >= endTime)
            {
                FightBack();
                return;
            }

            repathTimer -= deltaTime;
            if (repathTimer <= 0f || !Zombie.HasPath)
            {
                repathTimer = RepathInterval;
                if (!Zombie.TrySetEscapePath(StepDistance))
                {
                    FightBack(); // Köşeye sıkıştı.
                    return;
                }
            }

            Zombie.FollowPath(Data.FleeSpeed);
        }

        public override void Exit()
        {
            Zombie.NextFleeTime = Time.time + Data.FleeCooldown;
        }

        private void FightBack()
        {
            Zombie.AlertTo(Zombie.Target.position);
            Zombie.ChangeState(Zombie.ChaseState);
        }
    }
}
