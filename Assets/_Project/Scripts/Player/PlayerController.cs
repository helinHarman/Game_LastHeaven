using LastHaven.Characters;
using LastHaven.Combat;
using LastHaven.Core;
using UnityEngine;

namespace LastHaven.Player
{
    /// <summary>
    /// Oyuncunun hareketi: WASD ile 8 yönlü yürüme, Shift ile koşma (stamina varsa).
    /// Fizik tabanlıdır (Rigidbody2D), bu yüzden duvarlardan geçemez.
    /// Hasar alınca geri itilir, ölünce durur. Saldırırken kısa süre nişan yönüne döner.
    ///
    /// Konum: Player prefab'ının KÖK nesnesi.
    /// Phase 3 değişikliği: stamina kontrolü, geri itilme, ölüm, saldırı yönüne dönme eklendi.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour, ICharacterMotor
    {
        [Header("Hız (birim / saniye)")]
        [SerializeField, Min(0f)] private float walkSpeed = 3.5f;
        [SerializeField, Min(0f)] private float runSpeed = 5.5f;

        [Header("Hissiyat")]
        [Tooltip("Hızlanma/yavaşlama sertliği. Büyük değer = daha keskin kontrol.")]
        [SerializeField, Min(1f)] private float acceleration = 40f;

        [Tooltip("Hasar alınca kontrolün kaç saniye kaybedildiği (geri itilme).")]
        [SerializeField, Min(0f)] private float knockbackDuration = 0.15f;

        private Rigidbody2D body;
        private PlayerStats stats;
        private Health health;
        private bool missingSystemsWarned;
        private Vector2 moveFacing = Vector2.down;
        private Vector2 overrideFacing;
        private float overrideFacingUntil;
        private float knockbackUntil;

        public Vector2 MoveInput { get; private set; }
        public bool IsMoving => MoveInput.sqrMagnitude > 0.01f;
        public bool IsRunning { get; private set; }
        public Vector2 Velocity => body.linearVelocity;

        /// <summary>Animasyonun kullandığı yön: saldırı sırasında nişan yönü, yoksa hareket yönü.</summary>
        public Vector2 FacingDirection => Time.time < overrideFacingUntil ? overrideFacing : moveFacing;

        /// <summary>True iken oyuncu hareket edemez (ölüm, diyalog vb.).</summary>
        public bool MovementLocked { get; set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            stats = GetComponent<PlayerStats>();
            health = GetComponent<Health>();
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.Damaged += OnDamaged;
                health.Died += OnDied;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
        }

        private void Update()
        {
            InputReader input = GameManager.Instance != null ? GameManager.Instance.Input : null;

            if (input == null)
            {
                if (!missingSystemsWarned)
                {
                    Debug.LogWarning("[PlayerController] Sahnede _Systems prefab'ı yok, hareket çalışmaz.", this);
                    missingSystemsWarned = true;
                }
                MoveInput = Vector2.zero;
                IsRunning = false;
                return;
            }

            MoveInput = MovementLocked ? Vector2.zero : input.Move;
            bool canSprint = stats == null || stats.CanSprint;
            IsRunning = IsMoving && input.SprintHeld && canSprint;

            if (IsMoving)
            {
                moveFacing = MoveInput.normalized;
            }
        }

        private void FixedUpdate()
        {
            if (Time.time < knockbackUntil) return; // Geri itilirken kontrol yok.

            float multiplier = stats != null ? stats.MoveSpeedMultiplier : 1f;
            float speed = (IsRunning ? runSpeed : walkSpeed) * multiplier;
            Vector2 targetVelocity = MoveInput * speed;
            body.linearVelocity = Vector2.MoveTowards(body.linearVelocity, targetVelocity, acceleration * Time.fixedDeltaTime);
        }

        /// <summary>Karakteri kısa bir süre belirli bir yöne baktırır (saldırırken nişan yönü).</summary>
        public void FaceDirection(Vector2 direction, float duration)
        {
            if (direction.sqrMagnitude < 0.0001f) return;
            overrideFacing = direction.normalized;
            overrideFacingUntil = Time.time + duration;
            if (!IsMoving) moveFacing = overrideFacing; // Durunca da o yöne baksın.
        }

        /// <summary>Oyuncuyu bir noktaya ışınlar (harita geçişleri ve doğma noktaları için).</summary>
        public void Teleport(Vector2 position)
        {
            body.position = position;
            body.linearVelocity = Vector2.zero;
            transform.position = position;
        }

        private void OnDamaged(DamageInfo info, float applied)
        {
            if (info.Knockback.sqrMagnitude < 0.0001f || health.IsDead) return;
            body.linearVelocity = info.Knockback;
            knockbackUntil = Time.time + knockbackDuration;
        }

        private void OnDied(DamageInfo info)
        {
            MovementLocked = true;
            MoveInput = Vector2.zero;
            IsRunning = false;
            body.linearVelocity = Vector2.zero;
        }
    }
}
