using LastHaven.Combat;
using LastHaven.Enemies;
using UnityEngine;

namespace LastHaven.Audio
{
    /// <summary>
    /// Zombi sesleri: ara sıra hırlama (oyuncuyu kovalarken ya da kasabaya saldırırken daha sık),
    /// hasar alınca inleme, ölünce ölüm sesi. Sesler AudioManager'daki SoundLibrary'den gelir.
    ///
    /// Konum: Zombie_Normal ve Zombie_Fast prefab'larının KÖK nesnesi ("Create Phase 10 Content" ekler).
    /// </summary>
    [RequireComponent(typeof(ZombieController))]
    [DisallowMultipleComponent]
    public class ZombieVoice : MonoBehaviour
    {
        [SerializeField] private Vector2 growlInterval = new Vector2(3.5f, 8f);
        [Tooltip("Oyuncuyu görmüyorken hırlama ihtimali (0-1).")]
        [SerializeField, Range(0f, 1f)] private float idleGrowlChance = 0.3f;
        [SerializeField, Range(0f, 1f)] private float hurtChance = 0.5f;
        [Tooltip("Hızlı zombiler için perde (1 = normal).")]
        [SerializeField, Range(0.5f, 2f)] private float pitch = 1f;

        private ZombieController zombie;
        private Health health;
        private float nextGrowl;

        private void Awake()
        {
            zombie = GetComponent<ZombieController>();
            health = GetComponent<Health>();
            nextGrowl = Time.time + Random.Range(growlInterval.x, growlInterval.y);
        }

        private void OnEnable()
        {
            if (health == null) return;
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            if (health == null) return;
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        private void Update()
        {
            if (health != null && health.IsDead) return;
            if (Time.time < nextGrowl) return;
            bool aggressive = zombie.HasTarget || zombie.IsSieging;
            nextGrowl = Time.time + Random.Range(growlInterval.x, growlInterval.y) * (aggressive ? 0.6f : 1f);
            if (!aggressive && Random.value > idleGrowlChance) return;
            Play(SoundLibrary.Pick(Library?.ZombieGrowls), aggressive ? 0.8f : 0.5f);
        }

        private void OnDamaged(DamageInfo info, float applied)
        {
            if (health.IsDead || Random.value > hurtChance) return;
            Play(Library?.ZombieHurt, 0.7f);
        }

        private void OnDied(DamageInfo info)
        {
            Play(Library?.ZombieDeath, 0.9f);
        }

        private static SoundLibrary Library => AudioManager.Instance != null ? AudioManager.Instance.Library : null;

        private void Play(AudioClip clip, float volume)
        {
            AudioManager manager = AudioManager.Instance;
            if (manager == null || clip == null) return;
            manager.PlaySfxAtPosition(clip, transform.position, volume, 0.1f * pitch);
        }
    }
}
