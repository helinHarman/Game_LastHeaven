using LastHaven.Combat;
using UnityEngine;

namespace LastHaven.Characters
{
    /// <summary>
    /// Karakterin hareket bilgisini (ICharacterMotor) ve can olaylarını (Health) Animator'a çevirir.
    /// - 4 yönlü animasyon: aşağı, yukarı, yan. Sola bakarken yan sprite aynalanır (flipX).
    /// - Parametreler: MoveX, MoveY (yön), Speed (0 Idle, 1 Walk, 2 Run),
    ///   Attack (trigger), Hurt (trigger), IsDead (bool).
    /// - Hasar alınca Hurt, ölünce Death animasyonunu kendiliğinden oynatır.
    ///
    /// Konum: Karakterin KÖK nesnesi (Player, Zombie, ileride NPC).
    /// Phase 3 değişikliği: Attack/Hurt/Death desteği eklendi.
    /// </summary>
    [DisallowMultipleComponent]
    public class CharacterAnimator : MonoBehaviour
    {
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveYHash = Animator.StringToHash("MoveY");
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int HurtHash = Animator.StringToHash("Hurt");
        private static readonly int IsDeadHash = Animator.StringToHash("IsDead");

        [Tooltip("Visual alt nesnesindeki Animator. Boşsa otomatik bulunur.")]
        [SerializeField] private Animator animator;

        [Tooltip("Visual alt nesnesindeki SpriteRenderer. Boşsa otomatik bulunur.")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        private ICharacterMotor motor;
        private Health health;
        private bool hasAttack;
        private bool hasHurt;
        private bool hasIsDead;

        private void Awake()
        {
            motor = GetComponent<ICharacterMotor>();
            health = GetComponent<Health>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();

            if (motor == null)
            {
                Debug.LogError("[CharacterAnimator] Aynı nesnede hareket scripti (ör. PlayerController) yok.", this);
                enabled = false;
                return;
            }
            if (animator == null || spriteRenderer == null)
            {
                Debug.LogError("[CharacterAnimator] Alt nesnelerde Animator veya SpriteRenderer bulunamadı.", this);
                enabled = false;
                return;
            }

            // Eski controller'larda bu parametreler yoksa uyarı spam'ı olmasın.
            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.nameHash == AttackHash) hasAttack = true;
                else if (p.nameHash == HurtHash) hasHurt = true;
                else if (p.nameHash == IsDeadHash) hasIsDead = true;
            }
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

        private void LateUpdate()
        {
            Vector2 direction = ToFourDirections(motor.FacingDirection);

            // Yan animasyonlar sağa bakar; sola bakarken aynala.
            spriteRenderer.flipX = direction.x < 0f;

            animator.SetFloat(MoveXHash, Mathf.Abs(direction.x));
            animator.SetFloat(MoveYHash, direction.y);

            float speed = !motor.IsMoving ? 0f : (motor.IsRunning ? 2f : 1f);
            animator.SetFloat(SpeedHash, speed);
        }

        /// <summary>Saldırı animasyonunu başlatır. WeaponController ve zombiler çağırır.</summary>
        public void PlayAttack()
        {
            if (enabled && hasAttack) animator.SetTrigger(AttackHash);
        }

        private void OnDamaged(DamageInfo info, float applied)
        {
            if (enabled && hasHurt && !health.IsDead) animator.SetTrigger(HurtHash);
        }

        private void OnDied(DamageInfo info)
        {
            if (enabled && hasIsDead) animator.SetBool(IsDeadHash, true);
        }

        /// <summary>Herhangi bir yönü en yakın 4 ana yöne yuvarlar. Çaprazda yan görünüm seçilir.</summary>
        public static Vector2 ToFourDirections(Vector2 direction)
        {
            if (direction.sqrMagnitude < 0.0001f) return Vector2.down;

            if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y))
            {
                return new Vector2(Mathf.Sign(direction.x), 0f);
            }

            return new Vector2(0f, Mathf.Sign(direction.y));
        }
    }
}
