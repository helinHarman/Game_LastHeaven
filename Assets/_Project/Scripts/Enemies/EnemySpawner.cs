using System;
using System.Collections;
using System.Collections.Generic;
using LastHaven.AI;
using LastHaven.Core;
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
    /// - Yeni türler sırayla: EnemyData'daki Min Player Level'dan önce o tür hiç çıkmaz, o seviyede az sayıda
    ///   başlar ve Full Strength Level'a kadar çoğalır.
    /// - Haritaya girince zombilerin bir kısmı (Initial Fill) hazırdır, kalanı zamanla gelir.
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

        [Tooltip("Haritaya girince zombilerin ne kadarı hazır olsun (0.6 = %60). Kalanı Trickle Spawn ile gelir.")]
        [SerializeField, Range(0.1f, 1f)] private float initialFill = 0.6f;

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

        private int PlayerLevel => progression != null ? progression.Level : 1;

        /// <summary>'fromLevel' seviyesinde 0, Full Strength Level'da 1.</summary>
        private float Difficulty(int fromLevel)
        {
            if (!scaleWithPlayerLevel) return 1f;
            return Mathf.Clamp01((PlayerLevel - fromLevel) / Mathf.Max(1f, fullStrengthLevel - fromLevel));
        }

        /// <summary>Bu türden, oyuncunun şu anki seviyesinde en fazla kaç zombi olmalı.</summary>
        private int ScaledCount(SpawnEntry entry)
        {
            if (!scaleWithPlayerLevel || entry.count <= 0) return entry.count;
            int minLevel = entry.prefab.Data != null ? entry.prefab.Data.MinPlayerLevel : 1;
            if (PlayerLevel < minLevel) return 0;
            float multiplier = Mathf.Lerp(levelOneMultiplier, 1f, Difficulty(minLevel));
            return Mathf.Clamp(Mathf.RoundToInt(entry.count * multiplier), 0, entry.count);
        }

        private int MaxAlive
        {
            get
            {
                int total = 0;
                foreach (SpawnEntry entry in entries)
                {
                    if (entry != null && entry.prefab != null) total += ScaledCount(entry);
                }
                return Mathf.Max(1, total); // Her alanda en az bir zombi olsun.
            }
        }

        private IEnumerator Start()
        {
            // Yolculukta ve kayıttan yüklemede oyuncunun seviyesi Start'tan bir kare SONRA geri gelir.
            // Beklemezsek zombi sayısı hep Seviye 1'e göre hesaplanır.
            while (IsPlayerLoading) yield return null;

            FindPlayer();
            if (spawnOnStart) Spawn(trickleSpawn ? initialFill : 1f);
        }

        /// <summary>Harita açılıyor ama oyuncunun verisi henüz yüklenmedi mi? (GameSession yükleyince Playing'e geçer)</summary>
        private static bool IsPlayerLoading =>
            GameSession.Instance != null && GameSession.Instance.IsTraveling &&
            GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing;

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

        /// <summary>Şu anki seviyeye göre olması gereken bütün zombileri doğurur (görev saldırısı da bunu kullanır).</summary>
        public void SpawnAll() => Spawn(1f);

        private void Spawn(float fill)
        {
            hasSpawned = true;
            if (progression == null) FindPlayer();
            foreach (SpawnEntry entry in entries)
            {
                if (entry.prefab == null) continue;
                int count = Mathf.CeilToInt(ScaledCount(entry) * fill - 0.001f);
                for (int i = 0; i < count; i++)
                {
                    if (!TryFindSpawnPoint(out Vector2 point)) continue;
                    ZombieController zombie = Instantiate(entry.prefab, point, Quaternion.identity, transform);
                    alive.Add(zombie);
                }
            }
            nextTrickleTime = Time.time + TrickleInterval;
        }

        private float TrickleInterval => Mathf.Lerp(trickleIntervalStart, trickleIntervalEnd, Difficulty(1)) * UnityEngine.Random.Range(0.8f, 1.2f);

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
                int wanted = ScaledCount(entry);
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
                // Dolu kareye denk gelirse birkaç kez başka kare dene; alan çok kalabalıksa son bulunan kare kullanılır.
                bool found = false;
                point = transform.position;
                for (int i = 0; i < 10; i++)
                {
                    if (!grid.TryGetRandomWalkablePoint(transform.position, spawnRadius, out Vector2 candidate)) continue;
                    point = candidate;
                    found = true;
                    if (!IsOccupied(candidate)) break;
                }
                return found;
            }

            for (int i = 0; i < 10; i++)
            {
                point = (Vector2)transform.position + UnityEngine.Random.insideUnitCircle * spawnRadius;
                if (Physics2D.OverlapCircle(point, 0.3f, blockingMask) == null) return true;
            }

            point = transform.position;
            return false;
        }

        /// <summary>Bu noktada bu spawner'ın başka bir zombisi duruyor mu? (Üst üste doğmasınlar.)</summary>
        private bool IsOccupied(Vector2 point)
        {
            foreach (ZombieController zombie in alive)
            {
                if (zombie != null && ((Vector2)zombie.transform.position - point).sqrMagnitude < 0.5f) return true;
            }
            return false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.8f, 0.2f, 1f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, spawnRadius);
        }
    }
}
