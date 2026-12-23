using UnityEngine;

namespace LastHaven.Combat
{
    /// <summary>
    /// Bir hasar olayının bütün bilgisi. Silahlar, zombiler, açlık hepsi bunu kullanır.
    /// </summary>
    public readonly struct DamageInfo
    {
        public readonly float Amount;
        public readonly Team SourceTeam;
        public readonly GameObject Source;
        public readonly Vector2 HitPoint;
        public readonly Vector2 Knockback; // Hedefe uygulanacak itme hızı (yön * güç)

        public DamageInfo(float amount, Team sourceTeam, GameObject source, Vector2 hitPoint, Vector2 knockback)
        {
            Amount = amount;
            SourceTeam = sourceTeam;
            Source = source;
            HitPoint = hitPoint;
            Knockback = knockback;
        }

        /// <summary>Kaynağı ve itmesi olmayan basit hasar (açlık gibi).</summary>
        public static DamageInfo Simple(float amount, Team sourceTeam = Team.Neutral)
        {
            return new DamageInfo(amount, sourceTeam, null, Vector2.zero, Vector2.zero);
        }
    }
}
