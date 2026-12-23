using System.Collections.Generic;
using LastHaven.Audio;
using LastHaven.Progression;
using LastHaven.UI;
using UnityEngine;

namespace LastHaven.Effects
{
    /// <summary>
    /// Güncelleme paketi: altın kazanınca coin ikonları çıkar.
    /// - Zombi ölünce cesedin üstünden birkaç para fırlar, havada sekip HUD'daki altın ikonuna uçar.
    /// - Görev ödülü gibi diğer kazançlarda paralar oyuncunun üstünden çıkar.
    /// - Yanında "+5" (altın rengi) ve XP kazanınca "+20 XP" (mavi) yazısı yükselir.
    /// Paralar havuzdan kullanılır; sürekli nesne yaratılmaz. Sprite dosyası gerekmez (UIStyle.Coin).
    ///
    /// Konum: Kendiliğinden kurulur (UpdatePackBootstrap, kalıcı "_UpdatePack" nesnesi).
    /// </summary>
    [DisallowMultipleComponent]
    public class CoinEffects : MonoBehaviour
    {
        private class Coin
        {
            public Transform transform;
            public SpriteRenderer renderer;
            public Vector2 velocity;
            public float age;
            public float burstTime;
            public bool active;
            public bool lastOfBatch;
        }

        [SerializeField, Min(1)] private int maxCoinsPerGain = 6;
        [SerializeField, Min(0.1f)] private float flySpeed = 14f;
        [SerializeField] private string sortingLayer = "Effects";
        [SerializeField] private Color goldTextColor = new Color(1f, 0.84f, 0.3f, 1f);
        [SerializeField] private Color xpTextColor = new Color(0.55f, 0.78f, 1f, 1f);

        private readonly List<Coin> coins = new List<Coin>();
        private Transform root;
        private Transform player;
        private float nextPlayerSearch;

        private void Awake()
        {
            root = new GameObject("Coins").transform;
            root.SetParent(transform, false);
        }

        private void OnEnable()
        {
            PlayerProgression.GoldGainedAt += OnGoldGained;
            PlayerProgression.XpGainedAt += OnXpGained;
        }

        private void OnDisable()
        {
            PlayerProgression.GoldGainedAt -= OnGoldGained;
            PlayerProgression.XpGainedAt -= OnXpGained;
        }

        private void OnGoldGained(int amount, Vector3 origin)
        {
            if (amount <= 0) return;
            EffectsManager.FloatingText(origin + new Vector3(0f, 0.3f, 0f), $"+{amount}", goldTextColor);

            int count = Mathf.Clamp(Mathf.CeilToInt(amount / 3f), 1, maxCoinsPerGain);
            for (int i = 0; i < count; i++)
            {
                Coin coin = NextCoin();
                coin.transform.position = origin + (Vector3)(Random.insideUnitCircle * 0.15f);
                coin.transform.localScale = Vector3.one * Random.Range(0.8f, 1.05f);
                coin.velocity = new Vector2(Random.Range(-1.6f, 1.6f), Random.Range(2.5f, 4.2f));
                coin.age = 0f;
                coin.burstTime = Random.Range(0.35f, 0.55f) + i * 0.04f;
                coin.active = true;
                coin.lastOfBatch = i == count - 1;
                coin.renderer.enabled = true;
                coin.renderer.color = Color.white;
            }
        }

        private void OnXpGained(int amount, Vector3 origin)
        {
            if (amount <= 0) return;
            EffectsManager.FloatingText(origin + new Vector3(0.35f, 0.2f, 0f), $"+{amount} XP", xpTextColor);
        }

        private Coin NextCoin()
        {
            foreach (Coin c in coins)
            {
                if (!c.active) return c;
            }
            GameObject go = new GameObject("coin");
            go.transform.SetParent(root, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UIStyle.Coin;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = 60;
            Coin created = new Coin { transform = go.transform, renderer = sr };
            coins.Add(created);
            return created;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            Vector3 target = GetTargetWorldPosition();

            foreach (Coin c in coins)
            {
                if (!c.active) continue;
                c.age += dt;

                if (c.age < c.burstTime)
                {
                    // Fırlama: yukarı çıkar, yerçekimiyle düşer, hafif döner.
                    c.velocity += Vector2.down * 12f * dt;
                    c.transform.position += (Vector3)(c.velocity * dt);
                    continue;
                }

                // Hedefe (HUD'daki altın ikonu ya da oyuncu) uç.
                Vector3 to = target - c.transform.position;
                float step = flySpeed * (1f + (c.age - c.burstTime) * 2f) * dt;
                if (to.magnitude <= step || c.age > 3f)
                {
                    c.active = false;
                    c.renderer.enabled = false;
                    if (c.lastOfBatch) PlayCoinSound();
                    continue;
                }
                c.transform.position += to.normalized * step;
                float shrink = Mathf.Clamp01(to.magnitude / 2f);
                c.transform.localScale = Vector3.one * Mathf.Lerp(0.55f, 1f, shrink);
            }
        }

        private Vector3 GetTargetWorldPosition()
        {
            Camera cam = Camera.main;
            RectTransform icon = HUDController.GoldIcon;
            if (cam != null && icon != null && icon.gameObject.activeInHierarchy)
            {
                Canvas canvas = icon.GetComponentInParent<Canvas>();
                Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCamera, icon.position);
                Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, Mathf.Abs(cam.transform.position.z)));
                world.z = 0f;
                return world;
            }

            if (player == null && Time.unscaledTime >= nextPlayerSearch)
            {
                nextPlayerSearch = Time.unscaledTime + 1f;
                GameObject go = GameObject.FindWithTag("Player");
                player = go != null ? go.transform : null;
            }
            return player != null ? player.position + new Vector3(0f, 0.6f, 0f) : transform.position;
        }

        private static void PlayCoinSound()
        {
            AudioManager audio = AudioManager.Instance;
            if (audio != null && audio.Library != null && audio.Library.Pickup != null)
            {
                audio.PlaySfx(audio.Library.Pickup, 0.45f, 0.15f);
            }
        }
    }
}
