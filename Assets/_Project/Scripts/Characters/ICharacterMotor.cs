using UnityEngine;

namespace LastHaven.Characters
{
    /// <summary>
    /// Hareket eden her karakterin (Player, Zombie, NPC) animasyon sistemine verdiği bilgi.
    /// CharacterAnimator bu arayüzü okur; böylece tek bir animasyon scripti
    /// oyuncu, zombi ve NPC için ortak kullanılır.
    /// </summary>
    public interface ICharacterMotor
    {
        /// <summary>Karakterin baktığı yön (normalize edilmiş). Hiç hareket etmediyse aşağı.</summary>
        Vector2 FacingDirection { get; }

        /// <summary>Karakter şu anda hareket ediyor mu?</summary>
        bool IsMoving { get; }

        /// <summary>Karakter koşuyor mu?</summary>
        bool IsRunning { get; }
    }
}
