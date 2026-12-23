using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastHaven.Settlement
{
    /// <summary>
    /// Gün/gece ışığı: SettlementManager'ın saatine göre Global Light 2D'yi karartır ve maviye çeker.
    /// Konum: Sahnedeki "Global Light 2D" nesnesi ("Create Phase 8 Content" açık sahneye ekler).
    /// </summary>
    [RequireComponent(typeof(Light2D))]
    [DisallowMultipleComponent]
    public class DayNightLighting : MonoBehaviour
    {
        [SerializeField] private Color nightColor = new Color(0.45f, 0.55f, 0.95f, 1f);
        [Tooltip("Gece ışık şiddeti, gündüz şiddetinin bu oranı.")]
        [SerializeField, Range(0.05f, 1f)] private float nightIntensity = 0.35f;

        private Light2D light2D;
        private Color dayColor;
        private float dayIntensity;

        private void Awake()
        {
            light2D = GetComponent<Light2D>();
            dayColor = light2D.color;
            dayIntensity = light2D.intensity;
        }

        private void Update()
        {
            SettlementManager manager = SettlementManager.Instance;
            float darkness = manager != null ? manager.Darkness : 0f;
            light2D.color = Color.Lerp(dayColor, dayColor * nightColor, darkness);
            light2D.intensity = Mathf.Lerp(dayIntensity, dayIntensity * nightIntensity, darkness);
        }
    }
}
