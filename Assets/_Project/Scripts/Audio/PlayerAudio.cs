using LastHaven.Characters;
using LastHaven.Combat;
using LastHaven.Progression;
using UnityEngine;

namespace LastHaven.Audio
{
    /// <summary>
    /// Oyuncu sesleri: ayak sesleri (koşarken daha sık), hasar alınca (zombi vurduysa zombi saldırı sesiyle),
    /// ölüm sesi ve seviye atlama müziği.
    ///
    /// Konum: Player prefab'ının KÖK nesnesi ("Create Phase 10 Content" ekler).
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerAudio : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float walkStepInterval = 0.42f;
        [SerializeField, Min(0.1f)] private float runStepInterval = 0.28f;
        [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.35f;

        private ICharacterMotor motor;
        private Health health;
        private PlayerProgression progression;
        private float stepTimer;
        private int knownLevel = -1;
        private float listenLevelAfter;

        private void Awake()
        {
            motor = GetComponent<ICharacterMotor>();
            health = GetComponent<Health>();
            progression = GetComponent<PlayerProgression>();
        }

        private void OnEnable()
        {
            if (health != null)
            {
                health.Damaged += OnDamaged;
                health.Died += OnDied;
            }
            if (progression != null) progression.LevelChanged += OnLevelChanged;
            // Sahne açılışında ve kayıttan yüklemede gelen seviye bilgisi "seviye atladın" sayılmasın.
            listenLevelAfter = Time.unscaledTime + 1.5f;
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
            if (progression != null) progression.LevelChanged -= OnLevelChanged;
        }

        private void Update()
        {
            if (motor == null || (health != null && health.IsDead) || !motor.IsMoving || Time.timeScale <= 0f)
            {
                stepTimer = 0f;
                return;
            }
            stepTimer -= Time.deltaTime;
            if (stepTimer > 0f) return;
            stepTimer = motor.IsRunning ? runStepInterval : walkStepInterval;
            AudioManager manager = AudioManager.Instance;
            if (manager != null && manager.Library != null)
            {
                manager.PlaySfx(SoundLibrary.Pick(manager.Library.Footsteps), footstepVolume * (motor.IsRunning ? 1.2f : 1f), 0.1f);
            }
        }

        private void OnDamaged(DamageInfo info, float applied)
        {
            AudioManager manager = AudioManager.Instance;
            if (manager == null || manager.Library == null || health.IsDead) return;
            if (info.SourceTeam == Team.Enemy) manager.PlaySfx(manager.Library.ZombieAttack, 0.8f);
            manager.PlaySfx(manager.Library.PlayerHurt, 0.8f);
        }

        private void OnDied(DamageInfo info)
        {
            AudioManager manager = AudioManager.Instance;
            if (manager != null && manager.Library != null) manager.PlaySfx(manager.Library.PlayerDeath, 1f, 0f);
        }

        private void OnLevelChanged(int level)
        {
            bool levelUp = knownLevel > 0 && level > knownLevel && Time.unscaledTime >= listenLevelAfter;
            knownLevel = level;
            if (!levelUp) return;
            AudioManager manager = AudioManager.Instance;
            if (manager != null && manager.Library != null) manager.PlaySfx(manager.Library.LevelUp, 0.9f, 0f);
        }
    }
}
