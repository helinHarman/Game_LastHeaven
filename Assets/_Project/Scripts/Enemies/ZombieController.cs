using System;
using LastHaven.Characters;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Enemies.States;
using UnityEngine;

namespace LastHaven.Enemies
{
    /// <summary>
    /// Zombinin beyni: durum makinesini (Patrol, Detect, Chase, Attack, Return, Dead) çalıştırır.
    /// İşin kendisi üç yardımcı sınıfta: ZombieTargeting (algı), ZombieMovement (hareket), ZombieCombat (saldırı).
    /// Durumlar bu yardımcılara doğrudan değil, buradaki kısa metotlarla ulaşır.
    ///
    /// Bütün sayısal ayarlar EnemyData'dan gelir; Normal ve Fast zombi aynı script, farklı EnemyData kullanır.
    /// Tükürücü de bu scripti kullanır; EnemyData'sında "Spit Prefab" dolu olduğu için ek olarak
    /// Spit (tükür), Retreat (geri çekil) ve Flee (kaç) durumlarına girebilir.
    ///
    /// Konum: Zombi prefab'ının KÖK nesnesi.
    /// Gerekli: Rigidbody2D, Collider2D, Health (Team = Enemy), EnemyVision, CharacterAnimator.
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

        private ZombieState currentState;
        private CharacterAnimator characterAnimator;
        private Collider2D[] colliders;
        private ZombieTargeting targeting;
        private ZombieMovement movement;
        private ZombieCombat combat;

        // ---- Diğer scriptlerin ve durumların kullandığı bilgiler ----
        public EnemyData Data => data;
        public Health Health { get; private set; }
        public EnemyVision Vision { get; private set; }
        public Rigidbody2D Body { get; private set; }
        public Transform Target => targeting.Target;
        public Vector2 HomePosition { get; private set; }
        public Vector2 LastKnownTargetPosition => targeting.LastKnownPosition;
        public float LastSeenTime => targeting.LastSeenTime;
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
        public Vector2 FacingDirection => movement != null ? movement.FacingDirection : Vector2.down;
        public bool IsMoving => movement != null && movement.DesiredSpeed > 0.1f;
        public bool IsRunning => movement != null && data != null && movement.DesiredSpeed > data.PatrolSpeed + 0.2f;

        private void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Health = GetComponent<Health>();
            Vision = GetComponent<EnemyVision>();
            characterAnimator = GetComponent<CharacterAnimator>();
            colliders = GetComponentsInChildren<Collider2D>();
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            HomePosition = transform.position;

            if (data == null)
            {
                Debug.LogError("[ZombieController] 'Data' alanına EnemyData atanmamış.", this);
                enabled = false;
                return;
            }

            Health.Initialize(data.MaxHealth);

            Collider2D bodyCollider = Array.Find(colliders, col => !col.isTrigger);
            targeting = new ZombieTargeting(Body, Vision);
            movement = new ZombieMovement(Body, bodyCollider, Vision, Health, waypointTolerance, bodyRadius);
            combat = new ZombieCombat(gameObject, data, Body, Vision, targeting);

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
            targeting.Acquire();
            if (IsFighting && ShouldFlee) ChangeState(FleeState);
            currentState?.Tick(Time.deltaTime);
            movement.CheckStuck();
        }

        private void FixedUpdate()
        {
            movement.ApplyVelocity();
        }

        // ---------------- Durum makinesi ----------------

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
            combat.HitStructure(structure);
            Face(direction);
        }

        // ---------------- Algı (ZombieTargeting) ----------------

        public bool HasTarget => targeting.HasTarget;
        public float DistanceToTarget => targeting.Distance;

        /// <summary>Hedefi bu menzilde görüyorsa true. Görürse son görülen konumu günceller.</summary>
        public bool CanSeeTarget(float range) => targeting.CanSee(range);

        /// <summary>Hedefin yerini görmeden öğrenir (ör. vurulunca).</summary>
        public void AlertTo(Vector2 position) => targeting.Remember(position);

        // ---------------- Hareket (ZombieMovement) ----------------

        public bool HasPath => movement.HasPath;
        public void Stop() => movement.Stop();
        public void Face(Vector2 direction) => movement.Face(direction);
        public void MoveDirectlyTowards(Vector2 point, float speed) => movement.MoveDirectlyTowards(point, speed);
        public bool HasDirectPathTo(Vector2 point) => movement.HasDirectPathTo(point);
        public void ClearPath() => movement.ClearPath();

        /// <summary>A* ile hedefe yol hesaplar. Harita ızgarası yoksa düz gider.</summary>
        public bool SetDestination(Vector2 point) => movement.SetDestination(point);

        /// <summary>Hesaplanmış yolu takip eder. Yolun sonuna varınca true döner.</summary>
        public bool FollowPath(float speed) => movement.FollowPath(speed);

        /// <summary>Oyuncudan uzağa giden bir yol kurar. Köşeye sıkıştıysa false döner.</summary>
        public bool TrySetEscapePath(float distance) => movement.TrySetEscapePath(Target.position, distance);

        /// <summary>Zombiyi en yakın boş kareye taşır (duvar içinde kalınca). BuildSlot da çağırır.</summary>
        public void Unstick() => movement.Unstick();

        // ---------------- Kaçma kararı ----------------

        /// <summary>Oyuncuyla savaş hâlinde mi? (kovalıyor, vuruyor, tükürüyor ya da geri çekiliyor)</summary>
        private bool IsFighting => currentState == ChaseState || currentState == AttackState ||
                                   currentState == SpitState || currentState == RetreatState;

        /// <summary>Canı kaçma sınırının altında mı ve kaçma bekleme süresi doldu mu?</summary>
        private bool ShouldFlee => HasTarget && Health.Normalized <= data.FleeHealthRatio && Time.time >= NextFleeTime;

        // ---------------- Savaş (ZombieCombat) ----------------

        public void PlayAttackAnimation()
        {
            if (characterAnimator != null) characterAnimator.PlayAttack();
        }

        /// <summary>Saldırı animasyonunun vuruş anında çağrılır. Hedef hâlâ yakındaysa hasar verir.</summary>
        public void PerformAttackHit() => combat.HitTarget();

        /// <summary>Ağızdan oyuncuya giden yol açık mı?</summary>
        public bool HasLineOfFire => combat.HasLineOfFire;

        /// <summary>Tükürme animasyonunun atış anında çağrılır.</summary>
        public void SpitAtTarget() => combat.Spit();

        private void OnDamaged(DamageInfo info, float applied)
        {
            if (info.SourceTeam == Team.Player)
            {
                GameEvents.RaiseEnemyDamagedByPlayer(data, applied);
            }

            if (Health.IsDead) return;

            if (info.Knockback.sqrMagnitude > 0.0001f)
            {
                movement.Knockback(info.Knockback * (1f - data.KnockbackResistance), knockbackDuration);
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

            if (movement != null) movement.DrawPathGizmos();
        }
    }
}
