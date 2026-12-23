using UnityEngine;
using UnityEngine.Tilemaps;

namespace LastHaven.World
{
    /// <summary>
    /// Haritanın sınırını, zemin Tilemap'inin boyutuna göre otomatik çizer.
    /// Cinemachine Confiner 2D bu sınırı kullanarak kameranın harita dışını göstermesini engeller.
    /// Harita büyüyünce elle bir şey yapmana gerek yok: Play'de kendini yeniden hesaplar.
    /// Editörde görmek için component'in üç noktasından "Fit To Tilemap" seç.
    ///
    /// Konum: Sahnede "MapBounds" adlı boş bir nesne (PolygonCollider2D ile).
    /// </summary>
    [DefaultExecutionOrder(-500)] // Kamera ilk kez hesaplamadan önce çalışsın.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PolygonCollider2D))]
    public class MapBounds : MonoBehaviour
    {
        [Tooltip("Sınırı belirleyen zemin Tilemap'i (genelde 'Ground').")]
        [SerializeField] private Tilemap sourceTilemap;

        [Tooltip("Sınırı içeri (+) veya dışarı (-) kaydırır. Birim cinsinden.")]
        [SerializeField] private float inset;

        private void Reset()
        {
            PrepareCollider();
        }

        private void Awake()
        {
            FitToTilemap();
        }

        [ContextMenu("Fit To Tilemap")]
        public void FitToTilemap()
        {
            PolygonCollider2D polygon = PrepareCollider();

            if (sourceTilemap == null)
            {
                Debug.LogWarning("[MapBounds] 'Source Tilemap' boş. Ground Tilemap'ini ata.", this);
                return;
            }

            sourceTilemap.CompressBounds();
            Bounds local = sourceTilemap.localBounds;
            if (local.size.x <= 0f || local.size.y <= 0f)
            {
                Debug.LogWarning("[MapBounds] Tilemap boş görünüyor; önce zemini boya.", this);
                return;
            }

            Vector3 worldMin = sourceTilemap.transform.TransformPoint(local.min);
            Vector3 worldMax = sourceTilemap.transform.TransformPoint(local.max);
            Vector2 min = transform.InverseTransformPoint(worldMin);
            Vector2 max = transform.InverseTransformPoint(worldMax);
            min += Vector2.one * inset;
            max -= Vector2.one * inset;

            polygon.pathCount = 1;
            polygon.SetPath(0, new[]
            {
                new Vector2(min.x, min.y),
                new Vector2(max.x, min.y),
                new Vector2(max.x, max.y),
                new Vector2(min.x, max.y)
            });

#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorUtility.SetDirty(polygon);
            }
#endif
        }

        private PolygonCollider2D PrepareCollider()
        {
            PolygonCollider2D polygon = GetComponent<PolygonCollider2D>();
            polygon.isTrigger = true; // Kimseyi engellemesin, sadece kamera sınırı.
            return polygon;
        }
    }
}
