namespace LastHaven.Combat
{
    /// <summary>
    /// Hasar alabilen her şey (oyuncu, zombi, ileride duvarlar ve kasaba sakinleri).
    /// Silahlar hedefin ne olduğunu bilmez, sadece bu arayüzü arar.
    /// </summary>
    public interface IDamageable
    {
        Team Team { get; }
        bool IsDead { get; }
        void TakeDamage(DamageInfo info);
    }
}
