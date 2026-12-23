namespace LastHaven.Core
{
    /// <summary>
    /// Oyunun genel durumu. GameManager tek kaynak olarak bu değeri tutar.
    /// Diğer sistemler (UI, Player, Enemy) bu duruma bakarak davranışını ayarlar.
    /// </summary>
    public enum GameState
    {
        MainMenu,   // Ana menüdeyiz, oynanış yok
        Playing,    // Normal oynanış
        Paused,     // ESC menüsü açık, zaman durdu
        InGameMenu, // Envanter / inşa / kasaba paneli açık (Phase 4+)
        Dialogue,   // NPC ile konuşma (Phase 5+)
        GameOver,   // Oyuncu öldü veya kasaba düştü (Phase 9)
        Victory     // Final saldırısı püskürtüldü (Phase 9)
    }
}
