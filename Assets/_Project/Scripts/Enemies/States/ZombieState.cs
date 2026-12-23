namespace LastHaven.Enemies.States
{
    /// <summary>
    /// Zombi durumlarının ortak temeli. Her durum kendi dosyasında, tek bir davranışı yönetir.
    /// Enter: duruma girerken bir kez, Tick: her karede, Exit: durumdan çıkarken bir kez çalışır.
    /// Bunlar MonoBehaviour değildir; ZombieController tarafından oluşturulur. Bir nesneye eklenmez.
    /// </summary>
    public abstract class ZombieState
    {
        protected readonly ZombieController Zombie;

        protected ZombieState(ZombieController zombie)
        {
            Zombie = zombie;
        }

        protected EnemyData Data => Zombie.Data;

        public abstract string Name { get; }

        public virtual void Enter() { }
        public virtual void Tick(float deltaTime) { }
        public virtual void Exit() { }
    }
}
