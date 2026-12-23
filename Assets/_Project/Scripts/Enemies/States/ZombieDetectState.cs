namespace LastHaven.Enemies.States
{
    /// <summary>
    /// 2. DETECT: Oyuncuyu fark etti. Kısa bir süre durup ona bakar (oyuncuya tepki süresi verir),
    /// sonra Chase'e geçer. Bu sürede gözden kaybederse Return'e döner.
    /// </summary>
    public class ZombieDetectState : ZombieState
    {
        private float timer;

        public ZombieDetectState(ZombieController zombie) : base(zombie) { }

        public override string Name => "Detect";

        public override void Enter()
        {
            Zombie.Stop();
            timer = Data.DetectDelay;
        }

        public override void Tick(float deltaTime)
        {
            if (!Zombie.CanSeeTarget(Data.LoseSightRange))
            {
                Zombie.ChangeState(Zombie.ReturnState);
                return;
            }

            Zombie.Face(Zombie.LastKnownTargetPosition - Zombie.Body.position);
            timer -= deltaTime;
            if (timer <= 0f)
            {
                Zombie.ChangeState(Zombie.ChaseState);
            }
        }
    }
}
