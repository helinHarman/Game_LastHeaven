namespace LastHaven.Enemies.States
{
    /// <summary>
    /// 5. RETURN: Oyuncuyu kaybetti; başlangıç bölgesine geri yürür, varınca Patrol'e geçer.
    /// Yolda oyuncuyu tekrar görürse Detect.
    /// </summary>
    public class ZombieReturnState : ZombieState
    {
        private const float ArriveDistance = 0.4f;

        public ZombieReturnState(ZombieController zombie) : base(zombie) { }

        public override string Name => "Return";

        public override void Enter()
        {
            if (!Zombie.SetDestination(Zombie.HomePosition))
            {
                Zombie.ClearPath();
            }
        }

        public override void Tick(float deltaTime)
        {
            if (Zombie.CanSeeTarget(Data.DetectionRange))
            {
                Zombie.ChangeState(Zombie.DetectState);
                return;
            }

            bool arrived;
            if (Zombie.HasPath)
            {
                arrived = Zombie.FollowPath(Data.PatrolSpeed);
            }
            else
            {
                Zombie.MoveDirectlyTowards(Zombie.HomePosition, Data.PatrolSpeed);
                arrived = (Zombie.HomePosition - Zombie.Body.position).sqrMagnitude <= ArriveDistance * ArriveDistance;
            }

            if (arrived)
            {
                Zombie.ChangeState(Zombie.PatrolState);
            }
        }
    }
}
