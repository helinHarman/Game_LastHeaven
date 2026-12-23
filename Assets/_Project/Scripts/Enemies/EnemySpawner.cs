using System;
using System.Collections.Generic;
using LastHaven.AI;
using LastHaven.Progression;
using UnityEngine;

namespace LastHaven.Enemies
{
    /// <summary>
    /// Bulunduğu noktanın çevresinde zombi oluşturur. Hepsi ölünce istenirse belli süre sonra yeniden doğurur.
    /// Zombiler doğdukları yeri "ev" kabul eder ve o bölgede devriye gezer.
    /// Phase 8'deki kasaba saldırı dalgaları ayrı bir sistemle (AttackDirector) yapılacak.
    ///
    /// Güncelleme paketi (zorluk dengesi):
    /// - İlk seviyelerde daha az zombi: başlangıç sayısı oyuncu seviyesine göre küçülür
    ///   (Seviye 1'de yaklaşık %40, Full Strength Level'da tam sayı).
    /// - Sürekli üretim: alan boşalmasını beklemeden, canlı zombi sayısı sınırın altındaysa
    ///   belli aralıklarla TEK TEK yeni zombi çıkar. Aralık ilk seviyelerde uzun (yavaş), sonra kısalır.
    ///   Yeni zombi oyuncunun gözü önünde doğmasın diye oyuncuya çok yakınsa beklenir.
    ///
    /// Konum: Sahnede boş bir "EnemySpawner" nesnesi. Birden fazla olabilir.
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemySpawner : MonoBehaviour
    {
        [Serializable]
        public class SpawnEntry
        {
            public ZombieController prefab;
            [Min(0)] public int count = 3;
        }

        [SerializeField] private List<SpawnEntry> entries = new List<SpawnEntry>();

        [Tooltip("Zombilerin rastgele yerleştirileceği yarıçap.")]
        [SerializeField, Min(0f)] private float spawnRadius = 4f;

        [SerializeField] private bool spawnOnStart = true;

        [Tooltip("Hepsi ölünce yeniden doğsunlar mı? (Test ve keşif bölgeleri için)")]
        [SerializeField] private bool respawnWhenCleared = true;
        [SerializeField, Min(0f)] private float respawnDelay = 10f;

        [Tooltip("Pathfinding yoksa kullanılır: zombinin doğamayacağı katmanlar (Obstacle).")]
        [SerializeField] private LayerMask blockingMask;

        [Header("Zorluk dengesi (güncelleme paketi)")]
        [Tooltip("Açıksa zombi sayısı oyuncu seviyesine göre ölçeklenir.")]
        [SerializeField] private bool scaleWithPlayerLevel = true;
        [Tooltip("Seviye 1'de sayıların çarpanı (0.4 = %40).")]
        [SerializeField, Range(0.1f, 1f)] private float levelOneMultiplier = 0.4f;
        [Tooltip("Bu seviyede ve üstünde zombi sayısı tam olur.")]
        [SerializeField, Min(2)] private int fullStrengthLevel = 6;

        [Tooltip("Açıksa alan boşalmasını beklemeden zombiler tek tek, aralıklarla yeniden doğar.")]
        [SerializeField] private bool trickleSpawn = true;
        [Tooltip("Seviye 1'de iki zombi arasındaki süre (saniye).")]
        [SerializeField, Min(1f)] private float trickleIntervalStart = 40f;
        [Tooltip("Full Strength Level'da iki zombi arasındaki süre (saniye).")]
        [SerializeField, Min(1f)] private float trickleIntervalEnd = 16f;
        [Tooltip("Oyuncu bu mesafeden yakınsa yeni zombi doğmaz (gözünün önünde belirmesin).")]
        [SerializeField, Min(0f)] private float minDistanceToPlayer = 7f;

        private readonly List<ZombieController> alive = new List<ZombieController>();
        private float respawnAt = -1f;
        private bool hasSpawned;
        private float nextTrickleTime = -1f;
        private Transform player;
        private PlayerProgression progression;
        private float nextPlayerSearch;

        /// <summary>Oyuncu seviyesine göre 0 (seviye 1) ile 1 (tam güç) arası.</summary>
        private float Difficulty
        {
            get
            {
                if (!scaleWithPlayerLevel) return 1f;
                int level = progression != null ? progression.Level : 1;
                return Mathf.Clamp01((level - 1f) / Mathf.Max(1f, fullStrengthLevel - 1f));
            }
        }

        private int ScaledCount(int count)
        {
            if (!scaleWithPlayerLevel || count <= 0) return count;
            float multiplier = Mathf.Lerp(levelOneMultiplier, 1f, Difficulty);
            return Mathf.Clamp(Mathf.RoundToInt(count * multiplier), 0, count);
        }

        private int MaxAlive
        {
            get
            {
                int total = 0;
                foreach (SpawnEntry entry in entries)
                {
                    if (entry != null && entry.prefab != null) total += ScaledCount(entry.count);
                }
                return Mathf.Max(1, total); // Her alanda en az bir zombi olsun.
            }
        }

        private void Start()
        {
            FindPlayer();
            if (spawnOnStart) SpawnAll();
        }

        private void FindPlayer()
        {
            nextPlayerSearch = Time.time + 2f;
            GameObject go = GameObject.FindWithTag("Player");
            player = go != null ? go.transform : null;
            progression = go != null ? go.GetComponent<PlayerProgression>() : null;
        }

        private void Update()
        {
            if (!hasSpawned) return;
            if (player == null && Time.time >= nextPlayerSearch) FindPlayer();

            alive.RemoveAll(z => z == null || z.Health.IsDead);

            if (trickleSpawn)
            {
                UpdateTrickle();
                return;
            }

            if (!respawnWhenCleared) return;
            if (alive.Count > 0) return;

            if (respawnAt < 0f)
            {
                respawnAt = Time.time + respawnDelay;
            }
            else if (Time.time >= respawnAt)
            {
                respawnAt = -1f;
                SpawnAll();
            }
        }

        public void SpawnAll()
        {
            hasSpawned = true;
            if (progression == null) FindPlayer();
            foreach (SpawnEntry entry in entries)
            {
                if (entry.prefab == null) continue;
                int count = ScaledCount(entry.count);
                for (int i = 0; i < count; i++)
                {
                    if (!TryFindSpawnPoint(out Vector2 point)) continue;
                    ZombieController zombie = Instantiate(entry.prefab, point, Quaternion.identity, transform);
                    alive.Add(zombie);
                }
            }
            nextTrickleTime = Time.time + TrickleInterval;
        }

        private float TrickleInterval => Mathf.Lerp(trickleIntervalStart, trickleIntervalEnd, Difficulty) * UnityEngine.Random.Range(0.8f, 1.2f);

        /// <summary>Sürekli üretim: sınırın altındaysa aralıklarla tek zombi doğurur.</summary>
        private void UpdateTrickle()
        {
            if (alive.Count >= MaxAlive)
            {
                nextTrickleTime = Time.time + TrickleInterval; // Sayaç ancak biri ölünce işlemeye başlasın.
                return;
            }
            if (Time.time < nextTrickleTime) return;

            if (player != null && Vector2.Distance(player.position, transform.position) < minDistanceToPlayer + spawnRadius)
            {
                nextTrickleTime = Time.time + 3f; // Oyuncu çok yakın: biraz sonra tekrar dene.
                return;
            }

            ZombieController prefab = PickTricklePrefab();
            if (prefab != null && TryFindSpawnPoint(out Vector2 point))
            {
                alive.Add(Instantiate(prefab, point, Quaternion.identity, transform));
            }
            nextTrickleTime = Time.time + TrickleInterval;
        }

        /// <summary>Hangi türden eksik varsa ondan seçer.</summary>
        private ZombieController PickTricklePrefab()
        {
            foreach (SpawnEntry entry in entries)
            {
                if (entry == null || entry.prefab == null) continue;
                int wanted = ScaledCount(entry.count);
                int have = 0;
                foreach (ZombieController z in alive)
                {
                    if (z != null && z.Data == entry.prefab.Data) have++;
                }
                if (have < wanted) return entry.prefab;
            }
            foreach (SpawnEntry entry in entries)
            {
                if (entry != null && entry.prefab != null) return entry.prefab; // Hepsi 0'a ölçeklendiyse ilk tür.
            }
            return null;
        }

        private bool TryFindSpawnPoint(out Vector2 point)
        {
            PathfindingGrid grid = PathfindingGrid.Instance;
            if (grid != null && grid.IsReady)
            {
                return grid.TryGetRandomWalkablePoint(transform.position, spawnRadius, out point);
            }

            for (int i = 0; i < 10; i++)
            {
                point = (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * spawnRadius;
                if (Physics2D.OverlapCircle(point, 0.3f, blockingMask) == null) return true;
            }

            point = transform.position;
            return false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.8f, 0.2f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, spawnRadius);
        }
    }
}
