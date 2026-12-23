using System.Collections.Generic;
using LastHaven.Audio;
using LastHaven.Combat;
using UnityEngine;

namespace LastHaven.Effects
{
    /// <summary>
    /// Hasar alınca görsel ve işitsel geri bildirim: sprite kısa süre kırmızıya döner, parçacık saçılır,
    /// (zombilerde) hasar sayısı çıkar, vuruş sesi çalar. Oyuncuda ayrıca kamera sarsılır ve ekran kenarı kızarır.
    /// Ölünce daha büyük bir parçacık patlaması.
    ///
    /// Konum: Player, Zombie_Normal, Zombie_Fast ve BuildSlot_Wall prefab'larının KÖK nesnesi
    /// ("Create Phase 10 Content" ekler ve ayarlar). Health component'i gerekir.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [DisallowMultipleComponent]
    public class DamageFeedback : MonoBehaviour
    {
        public enum HitSound { None, Flesh, Structure }

        [Header("Renk parlaması")]
        [SerializeField] private Color flashColor = new Color(1f, 0.35f, 0.35f, 1f);
        [SerializeField, Min(0.01f)] private float flashDuration = 0.1f;

        [Header("Parçacık")]
        [SerializeField] private Color burstColor = new Color(0.55f, 0.06f, 0.06f, 1f);
        [SerializeField, Min(0)] private int hitParticles = 6;
        [SerializeField, Min(0)] private int deathParticles = 16;
        [SerializeField] private float effectHeight = 0.5f;

        [Header("Diğer")]
        [SerializeField] private bool showDamageNumbers = true;
        [SerializeField] private Color numberColor = new Color(1f, 0.92f, 0.6f, 1f);
        [SerializeField] private HitSound hitSound = HitSound.Flesh;
        [Tooltip("0 = sarsıntı yok. Oyuncu için ~0.12.")]
        [SerializeField, Min(0f)] private float cameraShake;
        [Tooltip("Ekran kenarını kızart (sadece oyuncu).")]
        [SerializeField] private bool hurtVignette;

        private Health health;
        private SpriteRenderer[] renderers = new SpriteRenderer[0];
        private readonly Dictionary<SpriteRenderer, Color> originalColors = new Dictionary<SpriteRenderer, Color>();
        private float flashUntil;
        private bool flashing;

        private void Awake()
        {
            health = GetComponent<Health>();
            renderers = GetComponentsInChildren<SpriteRenderer>(true);
        }

        private void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
            EndFlash();
        }

        private void Update()
        {
            if (flashing && Time.time >= flashUntil) EndFlash();
        }

        private Vector3 EffectPoint(DamageInfo info)
        {
            if (info.HitPoint.sqrMagnitude > 0.0001f && ((Vector3)info.HitPoint - transform.position).sqrMagnitude < 4f)
            {
                return info.HitPoint;
            }
            return transform.position + Vector3.up * effectHeight;
        }

        private void OnDamaged(DamageInfo info, float applied)
        {
            if (applied <= 0f) return;
            StartFlash();
            Vector3 point = EffectPoint(info);
            EffectsManager.Burst(point, burstColor, hitParticles);
            if (showDamageNumbers && EffectsManager.Instance != null && EffectsManager.Instance.ShowDamageNumbers)
            {
                EffectsManager.FloatingText(transform.position + Vector3.up * (effectHeight + 0.6f), Mathf.RoundToInt(applied).ToString(), numberColor);
            }
            if (cameraShake > 0f) EffectsManager.Shake(cameraShake, 0.18f);
            if (hurtVignette) EffectsManager.HurtFlash(0.55f);

            AudioManager manager = AudioManager.Instance;
            if (manager != null && manager.Library != null)
            {
                AudioClip clip = hitSound == HitSound.Flesh ? manager.Library.Hit : hitSound == HitSound.Structure ? manager.Library.WallHit : null;
                manager.PlaySfxAtPosition(clip, transform.position, 0.8f);
            }
        }

        private void OnDied(DamageInfo info)
        {
            EffectsManager.Burst(transform.position + Vector3.up * effectHeight, burstColor, deathParticles, 3.5f);
            if (cameraShake > 0f) EffectsManager.Shake(cameraShake * 2f, 0.35f);
        }

        private void StartFlash()
        {
            if (!flashing)
            {
                originalColors.Clear();
                foreach (SpriteRenderer sr in renderers)
                {
                    if (sr == null) continue;
                    originalColors[sr] = sr.color;
                    Color c = flashColor;
                    c.a = sr.color.a;
                    sr.color = c;
                }
                flashing = true;
            }
            flashUntil = Time.time + flashDuration;
        }

        private void EndFlash()
        {
            if (!flashing) return;
            foreach (KeyValuePair<SpriteRenderer, Color> pair in originalColors)
            {
                if (pair.Key != null) pair.Key.color = pair.Value;
            }
            originalColors.Clear();
            flashing = false;
        }
    }
}
