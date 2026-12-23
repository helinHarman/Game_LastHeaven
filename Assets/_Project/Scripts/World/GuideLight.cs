using LastHaven.Settlement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastHaven.World
{
    /// <summary>
    /// Yol gösteren lamba. Oyuncuya yazıyla değil IŞIKLA "bu tarafa git" der.
    /// - Gündüz hafif, gece daha güçlü yanar (SettlementManager'ın saatine göre).
    /// - "Exit" seçiliyse lamba bir harita çıkışına aittir: o çıkış kilitliyken SÖNÜK durur,
    ///   görev bitip yol açılınca yanar. Böylece oyuncu yeni açılan yolu haritada görür.
    ///
    /// Konum: Prefabs/Environment/GuideLantern ve GuideStreetLamp prefab'larının KÖK nesnesi.
    /// </summary>
    [DisallowMultipleComponent]
    public class GuideLight : MonoBehaviour
    {
        [SerializeField] private Light2D lampLight;
        [SerializeField] private SpriteRenderer lampRenderer;
        [SerializeField] private Sprite litSprite;
        [SerializeField] private Sprite unlitSprite;

        [Header("Parlaklık")]
        [SerializeField, Min(0f)] private float dayIntensity = 0.3f;
        [SerializeField, Min(0f)] private float nightIntensity = 0.85f;

        [Tooltip("Boş = her zaman yanar. Bir çıkış seçilirse, lamba o çıkışın kilidi açılınca yanar.")]
        [SerializeField] private MapTransition exit;

        private const float CheckInterval = 0.5f;
        private float nextCheck;

        private void OnEnable() => nextCheck = 0f;

        private void Update()
        {
            // Kilit ve saat yavaş değişir; her karede değil yarım saniyede bir bakmak yeterli.
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckInterval;
            Refresh();
        }

        private void Refresh()
        {
            bool lit = exit == null || exit.IsUnlocked;
            if (lampRenderer != null) lampRenderer.sprite = lit ? litSprite : unlitSprite;
            if (lampLight == null) return;

            lampLight.enabled = lit;
            float darkness = SettlementManager.Instance != null ? SettlementManager.Instance.Darkness : 0f;
            lampLight.intensity = Mathf.Lerp(dayIntensity, nightIntensity, darkness);
        }
    }
}
