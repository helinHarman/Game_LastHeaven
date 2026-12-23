using System.Collections.Generic;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace LastHaven.Effects
{
    /// <summary>
    /// Görsel geri bildirimlerin merkezi (Phase 10 cilalama):
    /// - Burst: vuruşta piksel parçacıkları (kan, kıymık). Havuzdan kullanılır, sürekli nesne yaratılmaz.
    /// - FloatingText: zombinin üstünde yükselip kaybolan hasar sayısı.
    /// - Shake: kamera sarsıntısı (ateş edince, hasar alınca). Kamera sadece çizilirken kaydırılır,
    ///   böylece Cinemachine'in takibi bozulmaz.
    /// - Ekran kenarı: oyuncu hasar alınca kırmızı parlama; can %25'in altındaysa nabız gibi atar.
    /// Diğer scriptler statik kısayolları kullanır: EffectsManager.Burst(...), EffectsManager.Shake(...).
    ///
    /// Konum: _Systems prefab'ı ("Create Phase 10 Content" aracı ekler).
    /// </summary>
    [DisallowMultipleComponent]
    public class EffectsManager : MonoBehaviour
    {
        private class Particle
        {
            public Transform transform;
            public SpriteRenderer renderer;
            public Vector2 velocity;
            public float life;
            public float maxLife;
            public Color color;
        }

        private class FloatingLabel
        {
            public TextMeshPro text;
            public float life;
            public Color color;
        }

        public static EffectsManager Instance { get; private set; }

        [Header("Parçacıklar")]
        [SerializeField, Min(8)] private int maxParticles = 160;
        [SerializeField] private string sortingLayer = "Effects";
        [SerializeField, Min(0.01f)] private float particleSize = 0.09f;

        [Header("Hasar sayıları")]
        [SerializeField] private bool showDamageNumbers = true;
        [SerializeField, Min(1f)] private float numberFontSize = 4f;
        [SerializeField, Min(0.1f)] private float numberLifetime = 0.7f;

        [Header("Kamera")]
        [SerializeField, Range(0f, 2f)] private float shakeMultiplier = 1f;

        [Header("Ekran kenarı")]
        [SerializeField] private Color hurtColor = new Color(0.75f, 0.05f, 0.05f, 1f);
        [SerializeField, Range(0f, 1f)] private float lowHealthThreshold = 0.25f;

        private readonly List<Particle> particles = new List<Particle>();
        private readonly List<FloatingLabel> labels = new List<FloatingLabel>();
        private int nextParticle;
        private Transform particleRoot;
        private Sprite pixel;

        private float shakeStrength;
        private float shakeTime;
        private float shakeDuration;
        private Camera shakenCamera;
        private Vector3 shakeOffset;

        private Image vignette;
        private float flashAlpha;
        private Health playerHealth;
        private float nextPlayerSearch;

        public bool ShowDamageNumbers => showDamageNumbers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) return;
            Instance = this;

            Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            texture.SetPixel(0, 0, Color.white);
            texture.filterMode = FilterMode.Point;
            texture.Apply();
            pixel = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);

            particleRoot = new GameObject("Particles").transform;
            particleRoot.SetParent(transform, false);
            CreateVignette();
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------------- Statik kısayollar ----------------

        public static void Burst(Vector3 position, Color color, int count, float speed = 2.5f)
        {
            if (Instance != null) Instance.SpawnBurst(position, color, count, speed);
        }

        public static void FloatingText(Vector3 position, string text, Color color)
        {
            if (Instance != null) Instance.SpawnText(position, text, color);
        }

        public static void Shake(float strength, float duration)
        {
            if (Instance != null) Instance.StartShake(strength, duration);
        }

        public static void HurtFlash(float strength)
        {
            if (Instance != null) Instance.flashAlpha = Mathf.Max(Instance.flashAlpha, Mathf.Clamp01(strength));
        }

        // ---------------- Parçacıklar ----------------

        private void SpawnBurst(Vector3 position, Color color, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                Particle p = NextParticle();
                p.transform.position = position + (Vector3)(Random.insideUnitCircle * 0.1f);
                float size = particleSize * Random.Range(0.7f, 1.4f);
                p.transform.localScale = new Vector3(size, size, 1f);
                p.velocity = Random.insideUnitCircle.normalized * speed * Random.Range(0.4f, 1f) + Vector2.up * 0.8f;
                p.maxLife = Random.Range(0.35f, 0.65f);
                p.life = p.maxLife;
                p.color = color * Random.Range(0.8f, 1.1f);
                p.color.a = 1f;
                p.renderer.color = p.color;
                p.renderer.enabled = true;
            }
        }

        private Particle NextParticle()
        {
            if (particles.Count < maxParticles)
            {
                GameObject go = new GameObject("p");
                go.transform.SetParent(particleRoot, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = pixel;
                sr.sortingLayerName = sortingLayer;
                Particle created = new Particle { transform = go.transform, renderer = sr };
                particles.Add(created);
                return created;
            }
            Particle reused = particles[nextParticle];
            nextParticle = (nextParticle + 1) % particles.Count;
            return reused;
        }

        private void SpawnText(Vector3 position, string text, Color color)
        {
            if (!showDamageNumbers || TMP_Settings.defaultFontAsset == null) return;
            FloatingLabel label = null;
            foreach (FloatingLabel candidate in labels)
            {
                if (candidate.life <= 0f)
                {
                    label = candidate;
                    break;
                }
            }
            if (label == null)
            {
                if (labels.Count >= 24) label = labels[0];
                else
                {
                    GameObject go = new GameObject("DamageNumber");
                    go.transform.SetParent(particleRoot, false);
                    TextMeshPro tmp = go.AddComponent<TextMeshPro>();
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.rectTransform.sizeDelta = new Vector2(3f, 1f);
                    UIStyle.ApplyFont(tmp, true); // Güncelleme paketi: oyunun fontu.
                    MeshRenderer mr = go.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        mr.sortingLayerName = sortingLayer;
                        mr.sortingOrder = 50;
                    }
                    label = new FloatingLabel { text = tmp };
                    labels.Add(label);
                }
            }
            label.text.fontSize = numberFontSize;
            label.text.text = text;
            label.color = color;
            label.text.color = color;
            label.text.transform.position = position + new Vector3(Random.Range(-0.2f, 0.2f), 0f, 0f);
            label.life = numberLifetime;
            label.text.gameObject.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            foreach (Particle p in particles)
            {
                if (p.life <= 0f) continue;
                p.life -= dt;
                if (p.life <= 0f)
                {
                    p.renderer.enabled = false;
                    continue;
                }
                p.velocity *= 1f - 4f * dt;
                p.velocity += Vector2.down * 3f * dt;
                p.transform.position += (Vector3)(p.velocity * dt);
                Color c = p.color;
                c.a = Mathf.Clamp01(p.life / p.maxLife * 1.5f);
                p.renderer.color = c;
            }

            foreach (FloatingLabel label in labels)
            {
                if (label.life <= 0f) continue;
                label.life -= dt;
                if (label.life <= 0f)
                {
                    label.text.gameObject.SetActive(false);
                    continue;
                }
                label.text.transform.position += Vector3.up * 1.2f * dt;
                Color c = label.color;
                c.a = Mathf.Clamp01(label.life / numberLifetime * 2f);
                label.text.color = c;
            }

            if (shakeTime > 0f) shakeTime -= dt;
            UpdateVignette();
        }

        // ---------------- Kamera sarsıntısı ----------------

        private void StartShake(float strength, float duration)
        {
            float scaled = strength * shakeMultiplier;
            if (scaled <= 0f) return;
            if (shakeTime > 0f && scaled < shakeStrength * (shakeTime / shakeDuration)) return;
            shakeStrength = scaled;
            shakeDuration = Mathf.Max(0.01f, duration);
            shakeTime = shakeDuration;
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (shakeTime <= 0f || cam != Camera.main || Time.timeScale <= 0f) return;
            float amount = shakeStrength * (shakeTime / shakeDuration);
            shakeOffset = (Vector3)(Random.insideUnitCircle * amount);
            shakenCamera = cam;
            cam.transform.position += shakeOffset;
        }

        private void OnEndCamera(ScriptableRenderContext context, Camera cam)
        {
            if (cam != shakenCamera || shakenCamera == null) return;
            cam.transform.position -= shakeOffset;
            shakenCamera = null;
            shakeOffset = Vector3.zero;
        }

        // ---------------- Ekran kenarı (hasar / düşük can) ----------------

        private void CreateVignette()
        {
            const int size = 128;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.41f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);

            Canvas canvas = MenuFactory.CreateCanvas(transform, "HurtVignette", 5);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            vignette = MenuFactory.CreateImage("Vignette", canvas.transform, Color.clear, false);
            vignette.sprite = sprite;
            MenuFactory.Stretch(vignette.rectTransform, 0f);
        }

        private void UpdateVignette()
        {
            if (vignette == null) return;
            if (playerHealth == null && Time.unscaledTime >= nextPlayerSearch)
            {
                nextPlayerSearch = Time.unscaledTime + 1f;
                GameObject player = GameObject.FindWithTag("Player");
                playerHealth = player != null ? player.GetComponent<Health>() : null;
            }

            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.unscaledDeltaTime * 1.8f);
            float lowHealth = 0f;
            GameState state = GameManager.Instance != null ? GameManager.Instance.CurrentState : GameState.Playing;
            bool gameplay = state == GameState.Playing || state == GameState.InGameMenu || state == GameState.Dialogue;
            if (playerHealth != null && !playerHealth.IsDead && gameplay && playerHealth.Normalized < lowHealthThreshold)
            {
                lowHealth = 0.25f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f);
            }
            float alpha = gameplay ? Mathf.Max(flashAlpha, lowHealth) : 0f;
            Color c = hurtColor;
            c.a = alpha;
            vignette.color = c;
        }
    }
}
