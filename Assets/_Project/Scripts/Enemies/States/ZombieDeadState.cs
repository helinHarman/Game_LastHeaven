namespace LastHaven.Enemies.States
{
    /// <summary>
    /// 6. DEAD: Zombi öldü. Fizik kapanır, XP/altın ödülü yayınlanır,
    /// ölüm animasyonu oynar (CharacterAnimator) ve ceset bir süre sonra silinir.
    /// Bu durumdan çıkış yoktur.
    /// </summary>
    public class ZombieDeadState : ZombieState
    {
        public ZombieDeadState(ZombieController zombie) : base(zombie) { }

        public override string Name => "Dead";

        public override void Enter()
        {
            Zombie.HandleDeath();
        }
    }
}
