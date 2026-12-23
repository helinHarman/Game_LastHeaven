using UnityEngine;

namespace LastHaven.Enemies
{
    /// <summary>
    /// Düşmanın görüşü: mesafe + görüş hattı (arada duvar var mı?) kontrolü.
    /// Duvar kontrolü Raycast2D (Linecast) ile yapılır.
    /// Ayrıca zombinin bir noktaya engelsiz düz yürüyüp yürüyemeyeceğini söyler.
    ///
    /// Konum: Zombi prefab'ının KÖK nesnesi (ZombieController ile birlikte).
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemyVision : MonoBehaviour
    {
        [Tooltip("Görüşü kapatan katmanlar: Obstacle (ileride Building).")]
        [SerializeField] private LayerMask obstacleMask;

        [Tooltip("Gözlerin ayaklara göre yüksekliği.")]
        [SerializeField] private Vector2 eyeOffset = new Vector2(0f, 0.6f);

        public Vector2 EyePosition => (Vector2)transform.position + eyeOffset;

        /// <summary>Görüşü ve yolu kapatan katmanlar (güncelleme paketi: sıkışma kontrolü de kullanır).</summary>
        public LayerMask ObstacleMask => obstacleMask;

        /// <summary>Hedef nokta menzil içinde ve arada engel yoksa true.</summary>
        public bool CanSee(Vector2 targetPoint, float range)
        {
            Vector2 eye = EyePosition;
            if ((targetPoint - eye).sqrMagnitude > range * range) return false;
            return !Physics2D.Linecast(eye, targetPoint, obstacleMask);
        }

        /// <summary>Verilen genişlikteki bir gövde iki nokta arasında engelsiz düz gidebilir mi?</summary>
        public bool HasClearPath(Vector2 from, Vector2 to, float bodyRadius)
        {
            Vector2 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 0.01f) return true;
            return !Physics2D.CircleCast(from, bodyRadius, delta / distance, distance, obstacleMask);
        }
    }
}
