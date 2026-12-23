using UnityEngine;

namespace LastHaven.Enemies.States
{
    /// <summary>
    /// SPIT (sadece Tükürücü): Oyuncu tükürme menzilinde. Durur, ona döner ve asit tükürür.
    /// - Tükürme hazırsa: animasyonu başlatır, AttackWindup süresi sonra asidi fırlatır.
    /// - Tükürme hazır değilse ve oyuncu çok yakındaysa: Retreat (geri çekil).
    /// - Oyuncu uzaklaştıysa ya da araya engel girdiyse: Chase (yaklaş).
    /// </summary>
    public class ZombieSpitState : ZombieState
    {
        private bool spitPending;
        private float spitTime;

        public ZombieSpitState(ZombieController zombie) : base(zombie) { }

        public override string Name => "Spit";

        public override void Enter()
        {
            Zombie.Stop();
            Zombie.ClearPath();
            spitPending = false;
        }

        public override void Tick(float deltaTime)
        {
            if (!Zombie.HasTarget)
            {
                Zombie.ChangeState(Zombie.ReturnState);
                return;
            }

            Zombie.Face((Vector2)Zombie.Target.position - Zombie.Body.position);

            if (spitPending)
            {
                if (Time.time >= spitTime)
                {
                    spitPending = false;
                    Zombie.SpitAtTarget();
                }
                return; // Tükürme bitmeden durum değiştirme.
            }

            // Menzil sınırında Chase ile Spit arasında gidip gelmesin diye çıkış mesafesi biraz daha geniş.
            bool inRange = Zombie.DistanceToTarget <= Data.SpitRange * 1.15f;
            if (!inRange || !Zombie.CanSeeTarget(Data.LoseSightRange) || !Zombie.HasLineOfFire)
            {
                Zombie.ChangeState(Zombie.ChaseState);
                return;
            }

            if (Time.time >= Zombie.NextAttackTime)
            {
                Zombie.PlayAttackAnimation();
                spitPending = true;
                spitTime = Time.time + Data.AttackWindup;
                Zombie.NextAttackTime = Time.time + Data.AttackCooldown;
                return;
            }

            if (Zombie.DistanceToTarget < Data.RetreatRange && Time.time >= Zombie.NextRetreatTime)
            {
                Zombie.ChangeState(Zombie.RetreatState);
            }
        }
    }
}
