namespace LastHaven.Combat
{
    /// <summary>
    /// Hasarın kimden geldiğini ve kime işleyeceğini belirler.
    /// Aynı takımdakiler birbirine hasar veremez. Neutral (açlık, çevre) herkese işler.
    /// </summary>
    public enum Team
    {
        Neutral,
        Player,
        Enemy
    }
}
