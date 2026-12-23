using UnityEngine;

namespace LastHaven.Defense
{
    /// <summary>
    /// Gece dalgalarındaki zombilerin geldiği nokta (haritanın kenarı).
    /// Konum: Sığınak sahnesinde "WaveDefense" altında boş nesneler. Scene penceresinde kırmızı daire çizer.
    /// </summary>
    public class WaveSpawnPoint : MonoBehaviour
    {
        [Tooltip("Zombiler bu yarıçap içinde rastgele bir yerde belirir.")]
        [SerializeField, Min(0f)] private float radius = 1.5f;

        public Vector2 GetPoint() => (Vector2)transform.position + Random.insideUnitCircle * radius;

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.25f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(transform.position, Mathf.Max(0.3f, radius));
        }
    }
}
