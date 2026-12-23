using LastHaven.AI;
using UnityEngine;

namespace LastHaven.Enemies.States
{
    /// <summary>
    /// 1. PATROL: Başlangıç noktası etrafında rastgele noktalara yürür, biraz bekler, tekrar yürür.
    /// Oyuncuyu görürse Detect durumuna geçer.
    /// </summary>
    public class ZombiePatrolState : ZombieState
    {
        private const float MoveTimeout = 8f; // Takılırsa vazgeç.

        private float waitTimer;
        private float moveTimer;
        private bool hasDestination;

        public ZombiePatrolState(ZombieController zombie) : base(zombie) { }

        public override string Name => "Patrol";

        public override void Enter()
        {
            Zombie.Stop();
            Zombie.ClearPath();
            hasDestination = false;
            waitTimer = Random.Range(Data.PatrolWaitMin, Data.PatrolWaitMax) * 0.5f;
        }

        public override void Tick(float deltaTime)
        {
            if (Zombie.CanSeeTarget(Data.DetectionRange))
            {
                Zombie.ChangeState(Zombie.DetectState);
                return;
            }

            if (!hasDestination)
            {
                waitTimer -= deltaTime;
                if (waitTimer > 0f) return;

                if (TryPickPatrolPoint(out Vector2 point) && Zombie.SetDestination(point))
                {
                    hasDestination = true;
                    moveTimer = 0f;
                }
                else
                {
                    waitTimer = 1f;
                }
                return;
            }

            moveTimer += deltaTime;
            if (Zombie.FollowPath(Data.PatrolSpeed) || moveTimer > MoveTimeout)
            {
                Zombie.Stop();
                hasDestination = false;
                waitTimer = Random.Range(Data.PatrolWaitMin, Data.PatrolWaitMax);
            }
        }

        private bool TryPickPatrolPoint(out Vector2 point)
        {
            PathfindingGrid grid = PathfindingGrid.Instance;
            if (grid != null && grid.IsReady)
            {
                return grid.TryGetRandomWalkablePoint(Zombie.HomePosition, Data.PatrolRadius, out point);
            }

            point = Zombie.HomePosition + Random.insideUnitCircle * Data.PatrolRadius;
            return Zombie.HasDirectPathTo(point);
        }
    }
}
