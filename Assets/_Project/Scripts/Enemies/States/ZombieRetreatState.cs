using UnityEngine;

namespace LastHaven.Enemies.States
{
    /// <summary>
    /// RETREAT (sadece Tükürücü): Oyuncu çok yaklaştı. Yüzü oyuncuya dönük hâlde geri geri yürür.
    /// Mesafe yeterince açılınca, süre dolunca ya da köşeye sıkışınca Spit'e döner ve tükürür.
    /// </summary>
    public class ZombieRetreatState : ZombieState
    {
        private const float MaxDuration = 1.5f;   // Sonsuza kadar geri gitmesin, arada tükürsün.
        private const float RetreatCooldown = 1f; // İki geri çekilme arasındaki en kısa süre.
        private const float RepathInterval = 0.4f;
        private const float StepDistance = 2.5f;
        private const float ExtraDistance = 1.5f; // RetreatRange'in bu kadar ötesine çıkınca yeter.

        private float endTime;
        private float repathTimer;

        public ZombieRetreatState(ZombieController zombie) : base(zombie) { }

        public override string Name => "Retreat";

        public override void Enter()
        {
            endTime = Time.time + MaxDuration;
            repathTimer = 0f;
        }

        public override void Tick(float deltaTime)
        {
            if (!Zombie.HasTarget)
            {
                Zombie.ChangeState(Zombie.ReturnState);
                return;
            }

            bool farEnough = Zombie.DistanceToTarget >= Data.RetreatRange + ExtraDistance;
            if (farEnough || Time.time >= endTime)
            {
                Zombie.ChangeState(Zombie.SpitState);
                return;
            }

            repathTimer -= deltaTime;
            if (repathTimer <= 0f || !Zombie.HasPath)
            {
                repathTimer = RepathInterval;
                if (!Zombie.TrySetEscapePath(StepDistance))
                {
                    Zombie.ChangeState(Zombie.SpitState); // Köşeye sıkıştı: savaş.
                    return;
                }
            }

            Zombie.FollowPath(Data.RetreatSpeed);
            // FollowPath yüzünü yürüdüğü yöne çevirir; biz oyuncuya baksın istiyoruz.
            Zombie.Face((Vector2)Zombie.Target.position - Zombie.Body.position);
        }

        public override void Exit()
        {
            Zombie.NextRetreatTime = Time.time + RetreatCooldown;
        }
    }
}
