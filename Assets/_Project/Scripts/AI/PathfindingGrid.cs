using UnityEngine;
using UnityEngine.Tilemaps;

namespace LastHaven.AI
{
    /// <summary>
    /// Haritayı yürünebilir / yürünemez karelere böler. Zombiler A* yol bulma için bunu kullanır.
    /// Bir kare yürünebilir sayılır: zemin Tilemap'inde karo varsa VE üstünde engel collider'ı yoksa.
    /// Engel kontrolü fizikle yapıldığı için duvar karoları, sandıklar ve ileride inşa edilen
    /// duvarlar otomatik tanınır. Harita değişirse Rebuild() çağrılır (Phase 6).
    ///
    /// Konum: Sahnede "Grid" nesnesi (veya ayrı bir "Pathfinding" nesnesi). Her sahnede bir tane.
    /// </summary>
    [DefaultExecutionOrder(-400)]
    [DisallowMultipleComponent]
    public class PathfindingGrid : MonoBehaviour
    {
        public static PathfindingGrid Instance { get; private set; }

        [Tooltip("Haritanın sınırını ve yürünebilir zemini belirleyen Tilemap (Ground).")]
        [SerializeField] private Tilemap groundTilemap;

        [Tooltip("Yolu kapatan katmanlar: Obstacle (ileride Building).")]
        [SerializeField] private LayerMask blockingMask;

        [Tooltip("Engel kontrolünde kullanılan kare boyutu (1 = tam kare). 0.8 önerilir.")]
        [SerializeField, Range(0.1f, 1f)] private float obstacleCheckSize = 0.8f;

        [Tooltip("Scene penceresinde kapalı kareleri kırmızı gösterir.")]
        [SerializeField] private bool drawGizmos;

        private bool[,] walkable;
        private BoundsInt bounds;

        public bool IsReady { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[PathfindingGrid] Sahnede birden fazla PathfindingGrid var; sadece biri kullanılır.", this);
                return;
            }
            Instance = this;
            FillWallColliders();
        }

        private void Start()
        {
            Rebuild();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// Duvar karolarının birleşik collider'ı "Outlines" ayarındayken sadece çizgidir, içi boştur.
        /// Boş kalan iç kareler yürünebilir sayılıyor, zombiler duvarın içinde doğabiliyordu.
        /// "Polygons" ayarı duvarın içini de dolu yapar.
        /// </summary>
        private void FillWallColliders()
        {
            foreach (CompositeCollider2D wall in FindObjectsByType<CompositeCollider2D>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if ((blockingMask.value & (1 << wall.gameObject.layer)) == 0) continue;
                if (wall.isTrigger || wall.geometryType == CompositeCollider2D.GeometryType.Polygons) continue;
                wall.geometryType = CompositeCollider2D.GeometryType.Polygons;
                wall.GenerateGeometry();
            }
        }

        /// <summary>Bütün kareleri yeniden hesaplar. Duvar inşa edilince/yıkılınca çağrılır.</summary>
        public void Rebuild()
        {
            if (groundTilemap == null)
            {
                Debug.LogError("[PathfindingGrid] 'Ground Tilemap' atanmamış.", this);
                IsReady = false;
                return;
            }

            Physics2D.SyncTransforms();
            groundTilemap.CompressBounds();
            bounds = groundTilemap.cellBounds;
            walkable = new bool[bounds.size.x, bounds.size.y];
            Vector2 checkSize = Vector2.one * obstacleCheckSize;
            int open = 0;

            for (int x = 0; x < bounds.size.x; x++)
            {
                for (int y = 0; y < bounds.size.y; y++)
                {
                    Vector3Int cell = new Vector3Int(bounds.xMin + x, bounds.yMin + y, 0);
                    if (!groundTilemap.HasTile(cell)) continue;

                    Vector2 center = groundTilemap.GetCellCenterWorld(cell);
                    bool blocked = Physics2D.OverlapBox(center, checkSize, 0f, blockingMask) != null;
                    walkable[x, y] = !blocked;
                    if (!blocked) open++;
                }
            }

            IsReady = true;
            Debug.Log($"[PathfindingGrid] Hazır: {bounds.size.x}x{bounds.size.y} kare, {open} tanesi yürünebilir.");
        }

        public Vector3Int WorldToCell(Vector2 worldPosition) => groundTilemap.WorldToCell(worldPosition);

        public Vector2 CellToWorld(Vector3Int cell) => groundTilemap.GetCellCenterWorld(cell);

        public bool IsWalkable(Vector3Int cell)
        {
            if (!IsReady) return false;
            int x = cell.x - bounds.xMin;
            int y = cell.y - bounds.yMin;
            return x >= 0 && y >= 0 && x < bounds.size.x && y < bounds.size.y && walkable[x, y];
        }

        public bool IsWalkable(Vector2 worldPosition) => IsWalkable(WorldToCell(worldPosition));

        /// <summary>Verilen kareye en yakın yürünebilir kareyi bulur (halka halka arar).</summary>
        public bool TryGetNearestWalkable(Vector3Int cell, int maxRadius, out Vector3Int result)
        {
            if (IsWalkable(cell))
            {
                result = cell;
                return true;
            }

            for (int r = 1; r <= maxRadius; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue; // Sadece halkanın kenarı
                        Vector3Int candidate = new Vector3Int(cell.x + dx, cell.y + dy, 0);
                        if (IsWalkable(candidate))
                        {
                            result = candidate;
                            return true;
                        }
                    }
                }
            }

            result = cell;
            return false;
        }

        /// <summary>
        /// Güncelleme paketi: verilen noktaya en yakın, engelsiz yürünebilir karenin ortası.
        /// Duvarın içinde kalan zombiyi (ya da oyuncuyu) dışarı çıkarmak için kullanılır.
        /// </summary>
        public bool TryGetFreePointNear(Vector2 worldPosition, int maxRadius, out Vector2 point)
        {
            point = worldPosition;
            if (!IsReady) return false;
            Vector3Int origin = WorldToCell(worldPosition);
            Vector2 checkSize = Vector2.one * obstacleCheckSize;
            for (int r = 0; r <= maxRadius; r++)
            {
                float best = float.MaxValue;
                bool found = false;
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        Vector3Int cell = new Vector3Int(origin.x + dx, origin.y + dy, 0);
                        if (!IsWalkable(cell)) continue;
                        Vector2 center = CellToWorld(cell);
                        if (Physics2D.OverlapBox(center, checkSize, 0f, blockingMask) != null) continue; // Sonradan yapılan duvar
                        float d = (center - worldPosition).sqrMagnitude;
                        if (d < best)
                        {
                            best = d;
                            point = center;
                            found = true;
                        }
                    }
                }
                if (found) return true;
            }
            return false;
        }

        /// <summary>Bir merkez etrafında rastgele yürünebilir bir nokta seçer (devriye için).</summary>
        public bool TryGetRandomWalkablePoint(Vector2 center, float radius, out Vector2 point)
        {
            for (int i = 0; i < 12; i++)
            {
                Vector2 candidate = center + Random.insideUnitCircle * radius;
                Vector3Int cell = WorldToCell(candidate);
                if (IsWalkable(cell))
                {
                    point = CellToWorld(cell);
                    return true;
                }
            }

            point = center;
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos || !IsReady) return;
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.35f);
            for (int x = 0; x < bounds.size.x; x++)
            {
                for (int y = 0; y < bounds.size.y; y++)
                {
                    if (walkable[x, y]) continue;
                    Vector3Int cell = new Vector3Int(bounds.xMin + x, bounds.yMin + y, 0);
                    Gizmos.DrawCube(groundTilemap.GetCellCenterWorld(cell), Vector3.one * 0.9f);
                }
            }
        }
    }
}
