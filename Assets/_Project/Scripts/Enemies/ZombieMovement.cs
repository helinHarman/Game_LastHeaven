using System.Collections.Generic;
using LastHaven.AI;
using LastHaven.Combat;
using UnityEngine;

namespace LastHaven.Enemies
{
    /// <summary>
    /// Zombinin hareketi: istenen hız, A* yol takibi, kaçış yolu ve duvara sıkışınca kurtulma.
    /// Bir nesneye eklenmez; ZombieController oluşturur ve kullanır.
    ///
    /// Duvara sıkışma iki aşamada çözülür:
    /// - Zombi bir engelin İÇİNDE kalırsa en yakın boş kareye çıkarılır (Unstick).
    /// - Yürümeye çalıştığı halde 2 saniye ilerleyemezse önce düz yürümeyi bırakıp A* yolunu kullanır,
    ///   yine olmazsa boş kareye çıkarılır.
    /// </summary>
    public class ZombieMovement
    {
        private const float StuckCheckInterval = 0.5f;
        private const float NoProgressSeconds = 2f;

        private readonly Rigidbody2D body;
        private readonly Collider2D bodyCollider;
        private readonly EnemyVision vision;
        private readonly Health health;
        private readonly float waypointTolerance;
        private readonly float bodyRadius;

        private readonly List<Vector2> path = new List<Vector2>();
        private int pathIndex;
        private Vector2 desiredVelocity;
        private float knockbackUntil;

        private readonly Collider2D[] overlapBuffer = new Collider2D[4];
        private float nextStuckCheck;
        private Vector2 progressAnchor;
        private float noProgressTime;
        private int noProgressStrikes;
        private float forcePathUntil;

        public ZombieMovement(Rigidbody2D body, Collider2D bodyCollider, EnemyVision vision, Health health,
                              float waypointTolerance, float bodyRadius)
        {
            this.body = body;
            this.bodyCollider = bodyCollider;
            this.vision = vision;
            this.health = health;
            this.waypointTolerance = waypointTolerance;
            this.bodyRadius = bodyRadius;
        }

        public Vector2 FacingDirection { get; private set; } = Vector2.down;
        /// <summary>İstenen yürüme hızı (birim / saniye). 0 = duruyor.</summary>
        public float DesiredSpeed => desiredVelocity.magnitude;

        /// <summary>FixedUpdate'te çağrılır: istenen hızı Rigidbody'ye uygular. Geri itilirken karışmaz.</summary>
        public void ApplyVelocity()
        {
            if (health.IsDead || Time.time < knockbackUntil) return;
            body.linearVelocity = desiredVelocity;
        }

        /// <summary>Zombiyi iter; 'duration' boyunca kendi yürüyüşü durur.</summary>
        public void Knockback(Vector2 velocity, float duration)
        {
            body.linearVelocity = velocity;
            knockbackUntil = Time.time + duration;
        }

        // ---------------- Sıkışma ----------------

        /// <summary>Yarım saniyede bir: duvarın içinde kaldıysa ya da ilerleyemiyorsa zombiyi kurtarır.</summary>
        public void CheckStuck()
        {
            if (health.IsDead || Time.time < nextStuckCheck) return;
            float elapsed = StuckCheckInterval;
            nextStuckCheck = Time.time + StuckCheckInterval;
            if (Time.time < knockbackUntil) return;

            // 1) Bir engelin içinde mi?
            if (IsInsideObstacle())
            {
                Unstick();
                return;
            }

            // 2) Yürümeye çalışıyor ama ilerleyemiyor mu?
            bool trying = desiredVelocity.sqrMagnitude > 0.09f;
            if (!trying)
            {
                noProgressTime = 0f;
                noProgressStrikes = 0;
                progressAnchor = body.position;
                return;
            }
            if ((body.position - progressAnchor).sqrMagnitude > 0.09f)
            {
                noProgressTime = 0f;
                noProgressStrikes = 0;
                progressAnchor = body.position;
                return;
            }

            noProgressTime += elapsed;
            if (noProgressTime < NoProgressSeconds) return;
            noProgressTime = 0f;
            progressAnchor = body.position;
            noProgressStrikes++;

            if (noProgressStrikes == 1)
            {
                // Önce düz yürümeyi bırakıp ızgara yolunu kullansın (duvar köşesine sürtünme).
                forcePathUntil = Time.time + 3f;
                ClearPath();
            }
            else
            {
                Unstick();
                noProgressStrikes = 0;
            }
        }

        private bool IsInsideObstacle()
        {
            if (bodyCollider == null || !bodyCollider.enabled || vision == null) return false;
            ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(vision.ObstacleMask);
            int count = bodyCollider.Overlap(filter, overlapBuffer);
            for (int i = 0; i < count; i++)
            {
                Collider2D other = overlapBuffer[i];
                if (other == null || other.attachedRigidbody == body) continue;
                ColliderDistance2D distance = bodyCollider.Distance(other);
                if (distance.isOverlapped && distance.distance < -0.08f) return true; // Gerçekten içine girmiş.
            }
            return false;
        }

        /// <summary>Zombiyi en yakın boş kareye taşır ve yolunu sıfırlar (duvar içinde kalınca).</summary>
        public void Unstick()
        {
            if (health.IsDead) return;
            PathfindingGrid grid = PathfindingGrid.Instance;
            if (grid != null && grid.IsReady && grid.TryGetFreePointNear(body.position, 4, out Vector2 free))
            {
                body.position = free;
                body.transform.position = free;
                body.linearVelocity = Vector2.zero;
            }
            ClearPath();
            forcePathUntil = Time.time + 3f;
            progressAnchor = body.position;
            noProgressTime = 0f;
        }

        // ---------------- Yürüme ve yol takibi ----------------

        public void Stop()
        {
            desiredVelocity = Vector2.zero;
        }

        public void Face(Vector2 direction)
        {
            if (direction.sqrMagnitude > 0.0001f) FacingDirection = direction.normalized;
        }

        public void MoveDirectlyTowards(Vector2 point, float speed)
        {
            Vector2 toPoint = point - body.position;
            if (toPoint.sqrMagnitude < 0.0001f)
            {
                Stop();
                return;
            }
            desiredVelocity = toPoint.normalized * speed;
            Face(toPoint);
        }

        public bool HasDirectPathTo(Vector2 point) =>
            Time.time >= forcePathUntil && vision.HasClearPath(body.position, point, bodyRadius);

        /// <summary>A* ile hedefe yol hesaplar. Harita ızgarası yoksa düz gider.</summary>
        public bool SetDestination(Vector2 point)
        {
            pathIndex = 0;
            PathfindingGrid grid = PathfindingGrid.Instance;
            if (grid == null || !grid.IsReady)
            {
                path.Clear();
                path.Add(point);
                return true;
            }
            return GridPathfinder.FindPath(grid, body.position, point, path);
        }

        public bool HasPath => pathIndex < path.Count;

        public void ClearPath()
        {
            path.Clear();
            pathIndex = 0;
        }

        /// <summary>Hesaplanmış yolu takip eder. Yolun sonuna varınca true döner.</summary>
        public bool FollowPath(float speed)
        {
            while (pathIndex < path.Count &&
                   (path[pathIndex] - body.position).sqrMagnitude <= waypointTolerance * waypointTolerance)
            {
                pathIndex++;
            }

            if (pathIndex >= path.Count)
            {
                Stop();
                return true;
            }

            MoveDirectlyTowards(path[pathIndex], speed);
            return false;
        }

        // ---------------- Kaçış yolu ----------------

        // Önce oyuncunun tam tersi yön denenir, orası kapalıysa giderek yana açılır.
        private static readonly float[] EscapeAngles = { 0f, 30f, -30f, 60f, -60f, 90f, -90f };

        /// <summary>
        /// Tehditten (oyuncudan) uzağa giden bir yol kurar (sonra FollowPath ile yürünür).
        /// Hiçbir yön açık değilse, yani köşeye sıkıştıysa false döner.
        /// </summary>
        public bool TrySetEscapePath(Vector2 threat, float distance)
        {
            Vector2 away = body.position - threat;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : -FacingDirection;
            PathfindingGrid grid = PathfindingGrid.Instance;
            bool hasGrid = grid != null && grid.IsReady;

            foreach (float angle in EscapeAngles)
            {
                Vector2 direction = Quaternion.Euler(0f, 0f, angle) * away;
                Vector2 point = body.position + direction * distance;

                bool isOpen = hasGrid ? grid.IsWalkable(point) : HasDirectPathTo(point);
                if (!isOpen || !SetDestination(point) || !HasPath) continue;

                // Yol bir engelin etrafından dolaşıp oyuncunun üstüne gidiyorsa bu yönü seçme.
                Vector2 firstStep = (path[0] - body.position).normalized;
                if (Vector2.Dot(firstStep, away) > -0.3f) return true;
            }

            ClearPath();
            return false;
        }

        /// <summary>Hesaplanan yolu Scene penceresinde çizer.</summary>
        public void DrawPathGizmos()
        {
            Gizmos.color = Color.cyan;
            Vector3 previous = body.transform.position;
            for (int i = pathIndex; i < path.Count; i++)
            {
                Gizmos.DrawLine(previous, path[i]);
                previous = path[i];
            }
        }
    }
}
