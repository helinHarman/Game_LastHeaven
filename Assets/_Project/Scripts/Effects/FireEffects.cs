using LastHaven.Audio;
using LastHaven.Core;
using LastHaven.World;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastHaven.Effects
{
    /// <summary>
    /// Kamp ateşinin ışığı ve sesi: ateş yanıyorsa turuncu ışık titrer ve yaklaştıkça çıtırtı sesi duyulur.
    /// Gece kasaba karardığında ateşin çevresi aydınlık kalır.
    ///
    /// Konum: Campfire prefab'ının KÖK nesnesi. Işık "FireLight" adlı alt nesnededir (Light 2D, Point).
    /// "Create Phase 10 Content" aracı ikisini de ekler ve Campfire'ın Fire Light alanına bağlar.
    /// </summary>
    [RequireComponent(typeof(Campfire))]
    [DisallowMultipleComponent]
    public class FireEffects : MonoBehaviour
    {
        [SerializeField] private Light2D fireLight;
        [SerializeField, Min(0f)] private float baseIntensity = 1.3f;
        [SerializeField, Min(0f)] private float flickerAmount = 0.25f;
        [SerializeField, Min(0.1f)] private float flickerSpeed = 7f;

        [Header("Ses")]
        [SerializeField, Range(0f, 1f)] private float crackleVolume = 0.5f;
        [SerializeField, Min(1f)] private float hearingDistance = 9f;

        private Campfire campfire;
        private AudioSource crackle;
        private float baseRadius;
        private float seed;

        private void Awake()
        {
            campfire = GetComponent<Campfire>();
            if (fireLight == null) fireLight = GetComponentInChildren<Light2D>(true);
            if (fireLight != null) baseRadius = fireLight.pointLightOuterRadius;
            seed = Random.value * 100f;

            crackle = gameObject.AddComponent<AudioSource>();
            crackle.loop = true;
            crackle.playOnAwake = false;
            crackle.spatialBlend = 0f;
            crackle.volume = 0f;
        }

        private void Update()
        {
            bool lit = campfire != null && campfire.IsLit;
            if (fireLight != null && lit)
            {
                float n = Mathf.PerlinNoise(seed, Time.time * flickerSpeed);
                fireLight.intensity = baseIntensity + (n - 0.5f) * 2f * flickerAmount;
                fireLight.pointLightOuterRadius = baseRadius * (0.95f + n * 0.1f);
            }

            AudioManager manager = AudioManager.Instance;
            AudioClip clip = manager != null && manager.Library != null ? manager.Library.CampfireLoop : null;
            if (!lit || clip == null)
            {
                if (crackle.isPlaying) crackle.Stop();
                return;
            }
            if (crackle.clip != clip) crackle.clip = clip;
            if (!crackle.isPlaying) crackle.Play();

            Camera cam = Camera.main;
            float distance = cam != null ? Vector2.Distance(cam.transform.position, transform.position) : 0f;
            float paused = GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Paused ? 0.3f : 1f;
            crackle.volume = crackleVolume * GameSettings.SfxVolume * paused * (1f - Mathf.Clamp01(distance / hearingDistance));
        }
    }
}
