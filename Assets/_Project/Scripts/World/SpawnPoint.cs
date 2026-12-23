using UnityEngine;

namespace LastHaven.World
{
    /// <summary>
    /// Haritaya giriş noktası. Başka haritadan gelen oyuncu, Spawn Id'si eşleşen noktada belirir.
    /// Ör. Ölü Şehir'deki "from_settlement" = sığınaktan gelince başlanan yer.
    ///
    /// Konum: Sahnede boş bir nesne (ör. "Spawn_from_settlement"). Görünmez; Scene penceresinde yeşil daire çizer.
    /// </summary>
    public class SpawnPoint : MonoBehaviour
    {
        [Tooltip("MapTransition'daki Target Spawn Id ile AYNI yazılmalı. Ör. from_settlement")]
        [SerializeField] private string spawnId = "from_settlement";

        public string SpawnId => spawnId;

        /// <summary>Açık sahnelerde bu kimlikteki giriş noktasını bulur (yoksa null).</summary>
        public static SpawnPoint Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            SpawnPoint[] points = FindObjectsByType<SpawnPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (SpawnPoint point in points)
            {
                if (point.spawnId == id) return point;
            }
            return null;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.9f);
            Gizmos.DrawWireSphere(transform.position, 0.4f);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 0.8f);
        }
    }
}
