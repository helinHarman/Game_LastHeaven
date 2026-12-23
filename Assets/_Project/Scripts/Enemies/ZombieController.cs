using System;
using System.Collections.Generic;
using LastHaven.AI;
using LastHaven.Audio;
using LastHaven.Characters;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Enemies.States;
using UnityEngine;

namespace LastHaven.Enemies
{
    /// <summary>
    /// Zombinin beyni: durum makinesini (Patrol, Detect, Chase, Attack, Return, Dead) çalıştırır,
    /// hareketi, yol takibini, saldırıyı ve ölümü yönetir. Bütün sayısal ayarlar EnemyData'dan gelir;
    /// Normal ve Fast zombi aynı script, farklı EnemyData kullanır.
    /// Tükürücü de bu scripti kullanır; EnemyData'sında "Spit Prefab" dolu olduğu için ek olarak
    /// Spit (tükür), Retreat (geri çekil) ve Flee (kaç) durumlarına girebilir.
    ///
    /// Konum: Zombi prefab'ının KÖK nesnesi.
    /// Gerekli: Rigidbody2D, Collider2D, Health (Team = Enemy), EnemyVision, CharacterAnimator.
    ///
    /// Güncelleme paketi (duvara sıkışma düzeltmesi):
    /// - Rigidbody "Continuous" çarpışma kullanır: geri itilince ince duvarın içine giremez.
    /// - Zombi bir duvarın/engelin İÇİNDE kalırsa en yakın boş kareye çıkarılır.
    /// - Yürümeye çalıştığı halde 2 saniye yerinden kıpırdamazsa (duvara sürtünüyorsa) düz yürümeyi bırakıp
    ///   A* yolunu kullanır; yine olmazsa boş kareye çıkarılır.
    /// - Üstüne duvar inşa edilirse BuildSlot zombiyi dışarı iter (Unstick).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(EnemyVision))]
    public class ZombieController : MonoBehaviour, ICharacterMotor
    {
        [SerializeField] private EnemyData data;

        [Header("Hareket ayarları")]
        [Tooltip("Yol noktasına bu kadar yaklaşınca sıradakine geçer.")]
        [SerializeField, Min(0.01f)] private float waypointTolerance = 0.15f;
        [Tooltip("Gövde yarıçapı (düz yol kontrolü için). Collider genişliğinin yarısı.")]
        [SerializeField, Min(0.05f)] private float bodyRadius = 0.25f;
        [SerializeField, Min(0f)] private float knockbackDuration = 0.15f;

        [Header("Hata ayıklama")]
        [SerializeField] private bool logStateChanges;
        [SerializeField] private bool drawGizmos = true;

        private readonly List<Vector2> path = new List<Vector2>();
        private int pathIndex;
        private Vector2 desiredVelocity;
        private float knockbackUntil;
        private float nextTargetSearchTime;
        private Health targetHealth;
        private ZombieState currentState;
        private CharacterAnimator characterAnimator;
        private Collider2D[] colliders;

        // ---- Sıkışma kontrolü (güncelleme paketi) ----
        private const float StuckCheckInterval = 0.5f;
        private const float NoProgressSeconds = 2f;
        private Collider2D bodyCollider;
        private readonly Collider2D[] overlapBuffer = new Collider2D[4];
        private float nextStuckCheck;
        private Vector2 progressAnchor;
        private float noProgressTime;
        private int noProgressStrikes;
        private float forcePathUntil;

        // ---- Diğer scriptlerin ve durumların kullandığı bilgiler ----
        public EnemyData Data => data;
        public Health Health { get; private set; }
        public EnemyVision Vision { get; private set; }
        public Rigidbody2D Body { get; private set; }
        public Transform Target { get; private set; }
        public Vector2 HomePosition { get; private set; }
        public Vector2 LastKnownTargetPosition { get; private set; }
        public float LastSeenTime { get; private set; } = float.NegativeInfinity;
        public float NextAttackTime { get; set; }
        public string CurrentStateName => currentState != null ? currentState.Name : "-";

        // ---- Durumlar ----
        public ZombiePatrolState PatrolState { get; private set; }
        public ZombieDetectState DetectState { get; private set; }
        public ZombieChaseState ChaseState { get; private set; }
        public ZombieAttackState AttackState { get; private set; }
        public ZombieReturnState ReturnState { get; private set; }
        public ZombieDeadState DeadState { get; private set; }
        public ZombieSiegeState SiegeState { get; private set; }
        public ZombieSpitState SpitState { get; private set; }
        public ZombieRetreatState RetreatState { get; private set; }
        public ZombieFleeState FleeState { get; private set; }

        // ---- Tükürücü ----
        /// <summary>Uzaktan asit tüküren zombi mi? (EnemyData'da Spit Prefab dolu)</summary>
        public bool IsSpitter => data != null && data.SpitPrefab != null;
        /// <summary>Bu zamandan önce tekrar geri çekilmez (Retreat ile Spit arasında titremesin).</summary>
        public float NextRetreatTime { get; set; }
        /// <summary>Bu zamandan önce tekrar kaçmaz.</summary>
        public float NextFleeTime { get; set; }

        // ---- Kuşatma (Phase 8: gece dalgaları) ----
        /// <summary>Kasabaya saldıran dalga zombisi mi? Devriye/geri dönüş yerine hedefe yürür, yolu kapalıysa duvar kırar.</summary>
        public bool IsSieging { get; private set; }
        public Vector2 SiegeGoal { get; private set; }

        /// <summary>Kuşatma zombisi kasabanın içine (hedef noktaya) ulaştı.</summary>
        public event Action<ZombieController> ReachedSiegeGoal;

        // ---- ICharacterMotor (animasyon için) ----
        public Vector2 FacingDirection { get; private set; } = Vector2.down;
        public bool IsMoving => desiredVelocity.sqrMagnitude > 0.01f;
        public bool IsRunning => data != null && desiredVelocity.magnitude > data.PatrolSpeed + 0.2f;

        public bool HasTarget => Target != null && targetHealth != null && !targetHealth.IsDead;
        public Vector2 TargetAimPoint => (Vector2)Target.position + new Vector2(0f, 0.5f);
        /// <summary>Asidin nişan noktası: oyuncunun gövdesi.</summary>
        private Vector2 SpitAimPoint => (Vector2)Target.position + new Vector2(0f, 0.25f);
        public float DistanceToTarget => Target != null ? Vector2.Distance(Body.position, Target.position) : float.PositiveInfinity;

        private void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Health = GetComponent<Health>();
            Vision = GetComponent<EnemyVision>();
            characterAnimator = GetComponent<CharacterAnimator>();
            colliders = GetComponentsInChildren<Collider2D>();
            foreach (Collider2D col in colliders)
            {
                if (col != null && !col.isTrigger)
                {
                    bodyCollider = col;
                    break;
                }
            }
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            HomePosition = transform.position;

            if (data == null)
            {
                Debug.LogError("[ZombieController] 'Data' alanına EnemyData atanmamış.", this);
                enabled = false;
                return;
            }

            Health.Initialize(data.MaxHealth);

            PatrolState = new ZombiePatrolState(this);
            DetectState = new ZombieDetectState(this);
            ChaseState = new ZombieChaseState(this);
            AttackState = new ZombieAttackState(this);
            ReturnState = new ZombieReturnState(this);
            DeadState = new ZombieDeadState(this);
            SiegeState = new ZombieSiegeState(this);
            SpitState = new ZombieSpitState(this);
            RetreatState = new ZombieRetreatState(this);
            FleeState = new ZombieFleeState(this);
        }

        private void OnEnable()
        {
            Health.Damaged += OnDamaged;
            Health.Died += OnDied;
        }

        private void OnDisable()
        {
            Health.Damaged -= OnDamaged;
            Health.Died -= OnDied;
        }

        private void Start()
        {
            ChangeState(PatrolState);
        }

        private void Update()
        {
            AcquireTarget();
            if (IsFighting && ShouldFlee) ChangeState(FleeState);
            currentState?.Tick(Time.deltaTime);
            CheckStuck();
        }

        // ---------------- Sıkışma (güncelleme paketi) ----------------

        private void CheckStuck()
        {
            if (Health.IsDead || Time.time < nextStuckCheck) return;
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
                progressAnchor = Body.position;
                return;
            }
            if ((Body.position - progressAnchor).sqrMagnitude > 0.09f)
            {
                noProgressTime = 0f;
                noProgressStrikes = 0;
                progressAnchor = Body.position;
                return;
            }

            noProgressTime += elapsed;
            if (noProgressTime < NoProgressSeconds) return;
            noProgressTime = 0f;
            progressAnchor = Body.position;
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
            if (bodyCollider == null || !bodyCollider.enabled || Vision == null) return false;
            ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(Vision.ObstacleMask);
            int count = bodyCollider.Overlap(filter, overlapBuffer);
            for (int i = 0; i < count; i++)
            {
                Collider2D other = overlapBuffer[i];
                if (other == null || other.attachedRigidbody == Body) continue;
                ColliderDistance2D distance = bodyCollider.Distance(other);
                if (distance.isOverlapped && distance.distance < -0.08f) return true; // Gerçekten içine girmiş.
            }
            return false;
        }

        /// <summary>Zombiyi en yakın boş kareye taşır ve yolunu sıfırlar (duvar içinde kalınca).</summary>
        public void Unstick()
        {
            if (Health.IsDead) return;
            PathfindingGrid grid = PathfindingGrid.Instance;
            if (grid != null && grid.IsReady && grid.TryGetFreePointNear(Body.position, 4, out Vector2 free))
            {
                Body.position = free;
                transform.position = free;
                Body.linearVelocity = Vector2.zero;
            }
            ClearPath();
            forcePathUntil = Time.time + 3f;
            progressAnchor = Body.position;
            noProgressTime = 0f;
        }

        private void FixedUpdate()
        {
            if (Health.IsDead || Time.time < knockbackUntil) return;
            Body.linearVelocity = desiredVelocity;
        }

        public void ChangeState(ZombieState next)
        {
            // Kuşatmadaki zombi devriye gezmez, evine dönmez: hedefe yürümeye devam eder.
            if (IsSieging && (next == PatrolState || next == ReturnState)) next = SiegeState;
            if (next == null || next == currentState) return;
            currentState?.Exit();
            if (logStateChanges) Debug.Log($"[Zombie] {name}: {CurrentStateName} -> {next.Name}", this);
            currentState = next;
            currentState.Enter();
        }

        // ---------------- Kuşatma ----------------

        /// <summary>Dalga zombisi yapar: hedef noktaya (kamp ateşi) yürür, yol kapalıysa duvarlara saldırır.</summary>
        public void StartSiege(Vector2 goal)
        {
            IsSieging = true;
            SiegeGoal = goal;
            HomePosition = goal;
            if (currentState != null && currentState != DeadState) ChangeState(SiegeState);
        }

        /// <summary>Hedefe ulaştı: artık normal zombi gibi kasabanın içinde dolaşır.</summary>
        public void EndSiege(bool reachedGoal)
        {
            if (!IsSieging) return;
            IsSieging = false;
            HomePosition = Body.position;
            if (reachedGoal) ReachedSiegeGoal?.Invoke(this);
            if (currentState == SiegeState) ChangeState(PatrolState);
        }

        /// <summary>Bir yapıya (duvar) vurur. Kuşatma durumu çağırır.</summary>
        public void HitStructure(Health structure)
        {
            if (structure == null || structure.IsDead || data == null) return;
            Vector2 direction = ((Vector2)structure.transform.position - Body.position).normalized;
            structure.TakeDamage(new DamageInfo(data.AttackDamage, Team.Enemy, gameObject, structure.transform.position, Vector2.zero));
            Face(direction);
        }

        // ---------------- Hedef ve görüş ----------------

        private void AcquireTarget()
        {
            if (Target != null || Time.time < nextTargetSearchTime) return;
            nextTargetSearchTime = Time.time + 1f;

            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                Target = player.transform;
                targetHealth = player.GetComponent<Health>();
            }
        }

        /// <summary>Hedefi bu menzilde görüyorsa true. Görürse son görülen konumu günceller.</summary>
        public bool CanSeeTarget(float range)
        {
            if (!HasTarget) return false;
            if (!Vision.CanSee(TargetAimPoint, range)) return false;

            LastKnownTargetPosition = Target.position;
            LastSeenTime = Time.time;
            return true;
        }

        /// <summary>Hedefin yerini görmeden öğrenir (ör. vurulunca).</summary>
        public void AlertTo(Vector2 position)
        {
            LastKnownTargetPosition = position;
            LastSeenTime = Time.time;
        }

        // ---------------- Hareket ----------------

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
            Vector2 toPoint = point - Body.position;
            if (toPoint.sqrMagnitude < 0.0001f)
            {
                Stop();
                return;
            }
            desiredVelocity = toPoint.normalized * speed;
            Face(toPoint);
        }

        public bool HasDirectPathTo(Vector2 point) =>
            Time.time >= forcePathUntil && Vision.HasClearPath(Body.position, point, bodyRadius);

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
            return GridPathfinder.FindPath(grid, Body.position, point, path);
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
                   (path[pathIndex] - Body.position).sqrMagnitude <= waypointTolerance * waypointTolerance)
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

        // ---------------- Geri çekilme ve kaçma ----------------

        /// <summary>Oyuncuyla savaş hâlinde mi? (kovalıyor, vuruyor, tükürüyor ya da geri çekiliyor)</summary>
        private bool IsFighting => currentState == ChaseState || currentState == AttackState ||
                                   currentState == SpitState || currentState == RetreatState;

        /// <summary>Canı kaçma sınırının altında mı ve kaçma bekleme süresi doldu mu?</summary>
        private bool ShouldFlee => HasTarget && Health.Normalized <= data.FleeHealthRatio && Time.time >= NextFleeTime;

        // Önce oyuncunun tam tersi yön denenir, orası kapalıysa giderek yana açılır.
        private static readonly float[] EscapeAngles = { 0f, 30f, -30f, 60f, -60f, 90f, -90f };

        /// <summary>
        /// Oyuncudan uzağa giden bir yol kurar (sonra FollowPath ile yürünür).
        /// Hiçbir yön açık değilse, yani köşeye sıkıştıysa false döner.
        /// </summary>
        public bool TrySetEscapePath(float distance)
        {
            Vector2 away = Body.position - (Vector2)Target.position;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : -FacingDirection;
            PathfindingGrid grid = PathfindingGrid.Instance;
            bool hasGrid = grid != null && grid.IsReady;

            foreach (float angle in EscapeAngles)
            {
                Vector2 direction = Quaternion.Euler(0f, 0f, angle) * away;
                Vector2 point = Body.position + direction * distance;

                bool isOpen = hasGrid ? grid.IsWalkable(point) : HasDirectPathTo(point);
                if (!isOpen || !SetDestination(point) || !HasPath) continue;

                // Yol bir engelin etrafından dolaşıp oyuncunun üstüne gidiyorsa bu yönü seçme.
                Vector2 firstStep = (path[0] - Body.position).normalized;
                if (Vector2.Dot(firstStep, away) > -0.3f) return true;
            }

            ClearPath();
            return false;
        }

        // ---------------- Savaş ----------------

        public void PlayAttackAnimation()
        {
            if (characterAnimator != null) characterAnimator.PlayAttack();
        }

        /// <summary>Saldırı animasyonunun vuruş anında çağrılır. Hedef hâlâ yakındaysa hasar verir.</summary>
        public void PerformAttackHit()
        {
            if (!HasTarget) return;
            if (DistanceToTarget > data.AttackRange * 1.25f) return;
            if (!Vision.CanSee(TargetAimPoint, data.AttackRange * 1.5f)) return;

            Vector2 direction = ((Vector2)Target.position - Body.position).normalized;
            targetHealth.TakeDamage(new DamageInfo(data.AttackDamage, Team.Enemy, gameObject,
                                                   Target.position, direction * data.AttackKnockback));
        }

        /// <summary>Ağızdan oyuncuya giden yol açık mı? (asit duvar köşesine çarpmasın)</summary>
        public bool HasLineOfFire => HasTarget && Vision.HasClearPath(Vision.EyePosition, SpitAimPoint, 0.15f);

        /// <summary>Tükürme animasyonunun atış anında çağrılır: oyuncunun o anki yerine asit fırlatır.</summary>
        public void SpitAtTarget()
        {
            if (!HasTarget) return;
            Vector2 mouth = Vision.EyePosition;
            Vector2 direction = SpitAimPoint - mouth;

            Projectile acid = Instantiate(data.SpitPrefab, mouth, Quaternion.identity);
            acid.Launch(direction, data.SpitSpeed, data.AttackDamage, data.AttackKnockback,
                        Team.Enemy, gameObject, data.SpitRange * 1.5f);

            AudioManager sounds = AudioManager.Instance;
            if (sounds != null && sounds.Library != null)
            {
                sounds.PlaySfxAtPosition(sounds.Library.ZombieAttack, mouth, 0.8f);
            }
        }

        private void OnDamaged(DamageInfo info, float applied)
        {
            if (info.SourceTeam == Team.Player)
            {
                GameEvents.RaiseEnemyDamagedByPlayer(data, applied);
            }

            if (Health.IsDead) return;

            if (info.Knockback.sqrMagnitude > 0.0001f)
            {
                Body.linearVelocity = info.Knockback * (1f - data.KnockbackResistance);
                knockbackUntil = Time.time + knockbackDuration;
            }

            // Vurulan zombi saldırganın peşine düşer.
            if (info.Source != null && !IsFighting && currentState != FleeState)
            {
                AlertTo(info.Source.transform.position);
                ChangeState(ChaseState);
            }
        }

        private void OnDied(DamageInfo info)
        {
            ChangeState(DeadState);
        }

        /// <summary>Ölüm anında DeadState çağırır: fiziği kapatır, ödülü yayınlar, cesedi siler.</summary>
        public void HandleDeath()
        {
            Stop();
            ClearPath();
            Body.linearVelocity = Vector2.zero;
            Body.simulated = false;
            foreach (Collider2D col in colliders) col.enabled = false;

            GameEvents.RaiseEnemyKilled(data, transform.position);
            Destroy(gameObject, data.CorpseDuration);
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos || data == null) return;
            Vector3 home = Application.isPlaying ? (Vector3)HomePosition : transform.position;

            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, data.DetectionRange);
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(transform.position, data.AttackRange);
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.5f);
            Gizmos.DrawWireSphere(home, data.PatrolRadius);

            if (!Application.isPlaying) return;
            Gizmos.color = Color.cyan;
            Vector3 previous = transform.position;
            for (int i = pathIndex; i < path.Count; i++)
            {
                Gizmos.DrawLine(previous, path[i]);
                previous = path[i];
            }
        }
    }
}
