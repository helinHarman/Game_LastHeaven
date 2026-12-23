using LastHaven.Building;
using LastHaven.Combat;
using UnityEngine;

namespace LastHaven.Enemies.States
{
    /// <summary>
    /// Kuşatma (Phase 8, gece dalgaları): zombi kasabanın ortasına (SiegeGoal) yürür.
    /// - Yol açıksa yürür; hedefe varınca kasabaya girmiş sayılır (EndSiege).
    /// - Yol duvarlarla kapalıysa en yakın inşa edilmiş duvara gider ve onu kırmaya çalışır.
    ///   Duvar yıkılınca yol hesaplaması yeniden yapılır ve zombi içeri girer.
    /// - Oyuncuyu görürse normal kovalamaya geçer; oyuncuyu kaybedince kuşatmaya döner.
    /// </summary>
    public class ZombieSiegeState : ZombieState
    {
        private const float RepathInterval = 1f;
        private const float GoalReachedDistance = 1.5f;
        private const float StuckCheckInterval = 1.5f;

        private float repathTimer;
        private bool pathToGoal;
        private Vector2 destination;
        private Health structureTarget;
        private bool hitPending;
        private float hitTime;
        private float stuckTimer;
        private Vector2 lastPosition;
        private readonly Collider2D[] nearby = new Collider2D[8];

        public ZombieSiegeState(ZombieController zombie) : base(zombie) { }

        public override string Name => "Siege";

        public override void Enter()
        {
            Zombie.ClearPath();
            repathTimer = 0f;
            structureTarget = null;
            hitPending = false;
            stuckTimer = 0f;
            lastPosition = Zombie.Body.position;
        }

        public override void Tick(float deltaTime)
        {
            // Oyuncuyu görürse (duvar görüşü kapatır) kovala.
            if (Zombie.CanSeeTarget(Data.DetectionRange))
            {
                Zombie.ChangeState(Zombie.ChaseState);
                return;
            }

            if (Vector2.Distance(Zombie.Body.position, Zombie.SiegeGoal) <= GoalReachedDistance)
            {
                Zombie.Stop();
                Zombie.EndSiege(true);
                return;
            }

            if (structureTarget != null)
            {
                TickAttackStructure();
                return;
            }

            repathTimer -= deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = RepathInterval;
                ChooseRoute();
            }

            // Yol kapalıysa yanındaki duvara saldır.
            if (!pathToGoal && TryFindStructure(out Health wall))
            {
                structureTarget = wall;
                Zombie.Stop();
                Zombie.ClearPath();
                return;
            }

            if (Zombie.HasPath) Zombie.FollowPath(Data.ChaseSpeed * 0.75f);
            else Zombie.MoveDirectlyTowards(destination, Data.ChaseSpeed * 0.75f);

            // Bir yere sıkıştıysa (ör. köşeye) yanındaki duvarı yine de dene.
            stuckTimer += deltaTime;
            if (stuckTimer >= StuckCheckInterval)
            {
                stuckTimer = 0f;
                if ((Zombie.Body.position - lastPosition).sqrMagnitude < 0.04f && TryFindStructure(out Health blocking))
                {
                    structureTarget = blocking;
                    Zombie.Stop();
                    Zombie.ClearPath();
                }
                lastPosition = Zombie.Body.position;
            }
        }

        public override void Exit()
        {
            structureTarget = null;
            hitPending = false;
        }

        private void ChooseRoute()
        {
            pathToGoal = Zombie.SetDestination(Zombie.SiegeGoal);
            if (pathToGoal)
            {
                destination = Zombie.SiegeGoal;
                return;
            }

            // Kasaba duvarlarla kapalı: en yakın duvara git.
            Health wall = FindNearestStructure();
            destination = wall != null ? (Vector2)wall.transform.position : Zombie.SiegeGoal;
            if (!Zombie.SetDestination(destination)) Zombie.ClearPath();
        }

        private void TickAttackStructure()
        {
            Zombie.Stop();
            if (structureTarget == null || structureTarget.IsDead || !structureTarget.isActiveAndEnabled)
            {
                structureTarget = null;
                hitPending = false;
                repathTimer = 0f; // Duvar yıkıldı: yolu yeniden hesapla.
                return;
            }

            Zombie.Face((Vector2)structureTarget.transform.position - Zombie.Body.position);

            if (hitPending)
            {
                if (Time.time >= hitTime)
                {
                    hitPending = false;
                    Zombie.HitStructure(structureTarget);
                }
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

        /// <summary>Yakındaki (vuruş menzilindeki) sağlam oyuncu yapısı.</summary>
        private bool TryFindStructure(out Health structure)
        {
            structure = null;
            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(LayerMask.GetMask("Building"));
            filter.useTriggers = false;
            int count = Physics2D.OverlapCircle(Zombie.Body.position, Data.AttackRange + 0.45f, filter, nearby);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider2D col = nearby[i];
                if (col == null || col.isTrigger) continue;
                Health health = col.GetComponentInParent<Health>();
                if (health == null || health.IsDead || health.Team != Team.Player) continue;
                float d = ((Vector2)col.transform.position - Zombie.Body.position).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    structure = health;
                }
            }
            return structure != null;
        }

        private Health FindNearestStructure()
        {
            Health best = null;
            float bestDistance = float.MaxValue;
            foreach (Health health in Object.FindObjectsByType<Health>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (health.IsDead || health.Team != Team.Player || health.CompareTag("Player")) continue;
                if (health.gameObject.layer != LayerMask.NameToLayer("Building")) continue;
                BuildSlot slot = health.GetComponent<BuildSlot>();
                if (slot != null && !slot.IsBuilt) continue; // Henüz yapılmamış (hayalet) duvar.
                float d = ((Vector2)health.transform.position - Zombie.Body.position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = health;
                }
            }
            return best;
        }
    }
}
