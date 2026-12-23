using System.Text;
using LastHaven.ResourceManagement;
using LastHaven.Settlement;
using TMPro;
using UnityEngine;

namespace LastHaven.UI
{
    /// <summary>
    /// Sağ üstteki kasaba bilgisi: gün, gün ilerlemesi, moral, sakin sayısı ve kasaba stokları.
    /// Az kalan stoklar (kapasitenin %20'si altı) kırmızı görünür.
    ///
    /// Konum: GameplayUI Canvas'ı ("LAST HAVEN > Create Settlement UI" ekler).
    /// </summary>
    [DisallowMultipleComponent]
    public class SettlementHUD : MonoBehaviour
    {
        [SerializeField] private TMP_Text dayText;
        [SerializeField] private TMP_Text stockText;
        [SerializeField] private Color lowColor = new Color(1f, 0.5f, 0.45f, 1f);

        private readonly StringBuilder builder = new StringBuilder();
        private SettlementStorage storage;
        private SettlementManager manager;
        private float nextRefresh;

        private void OnDisable()
        {
            Unbind();
        }

        private void Update()
        {
            if (storage != SettlementStorage.Instance || manager != SettlementManager.Instance) Bind();
            if (Time.unscaledTime >= nextRefresh) Refresh();
        }

        private void Bind()
        {
            Unbind();
            storage = SettlementStorage.Instance;
            manager = SettlementManager.Instance;
            if (storage != null) storage.Changed += Refresh;
            if (manager != null) manager.Changed += Refresh;
            Refresh();
        }

        private void Unbind()
        {
            if (storage != null) storage.Changed -= Refresh;
            if (manager != null) manager.Changed -= Refresh;
            storage = null;
            manager = null;
        }

        private void Refresh()
        {
            nextRefresh = Time.unscaledTime + 1f;

            if (dayText != null)
            {
                string time = manager != null && manager.IsNight ? "<color=#8FA8FF>Gece</color>" : "Gündüz";
                string wave = "";
                LastHaven.Defense.WaveDirector waves = LastHaven.Defense.WaveDirector.Instance;
                if (waves != null && waves.IsWaveActive) wave = $"   <color=#FF7A6B>Dalga {waves.WaveNumber}: {waves.RemainingCount} zombi</color>";
                dayText.text = manager != null
                    ? $"Gün {manager.Day} {time}  <size=75%>({manager.DayProgress * 100f:0}%)</size>   Moral {manager.Morale}   Sakin {manager.Residents}{wave}"
                    : "Kasaba yönetimi yok (_Systems)";
            }

            if (stockText != null)
            {
                builder.Clear();
                if (storage != null)
                {
                    string low = "#" + ColorUtility.ToHtmlStringRGB(lowColor);
                    foreach (ResourceType type in SettlementStorage.TrackedTypes)
                    {
                        int amount = storage.Get(type);
                        int capacity = storage.GetCapacity(type);
                        bool isLow = amount < capacity * 0.2f;
                        if (builder.Length > 0) builder.Append("   ");
                        if (isLow) builder.Append($"<color={low}>");
                        builder.Append($"{type.ToDisplayName()} {amount}/{capacity}");
                        if (isLow) builder.Append("</color>");
                    }
                }
                stockText.text = builder.ToString();
            }
        }
    }
}
