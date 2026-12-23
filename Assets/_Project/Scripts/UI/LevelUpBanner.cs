using System.Text;
using LastHaven.Core;
using LastHaven.Progression;
using LastHaven.SaveSystem;
using LastHaven.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Güncelleme paketi: seviye atlayınca ekranın üstünde büyük "SEVİYE 3" yazısı çıkar,
    /// altında o seviyede açılan silahlar yazar (WeaponData.RequiredLevel). Birkaç saniye sonra kaybolur.
    ///
    /// Konum: Kendiliğinden kurulur (UpdatePackBootstrap).
    /// </summary>
    [DisallowMultipleComponent]
    public class LevelUpBanner : MonoBehaviour
    {
        [SerializeField, Min(0.5f)] private float showSeconds = 3.8f;

        private Canvas canvas;
        private CanvasGroup group;
        private RectTransform box;
        private TMP_Text title;
        private TMP_Text subtitle;
        private float timer;
        private readonly StringBuilder builder = new StringBuilder();

        private void Awake()
        {
            canvas = MenuFactory.CreateCanvas(transform, "LevelUpCanvas", 40);
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            Image background = MenuFactory.CreateImage("Box", canvas.transform, new Color(0.05f, 0.05f, 0.06f, 0.85f), false);
            background.sprite = UIStyle.RoundedPanel;
            background.type = Image.Type.Sliced;
            Outline outline = background.gameObject.AddComponent<Outline>();
            outline.effectColor = UIStyle.Gold;
            outline.effectDistance = new Vector2(3f, -3f);
            box = background.rectTransform;
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 1f);
            box.anchoredPosition = new Vector2(0f, -150f);
            box.sizeDelta = new Vector2(640f, 150f);

            title = MenuFactory.CreateText(box, "Title", "", 64, TextAlignmentOptions.Center, UIStyle.Gold, 0f);
            UIStyle.ApplyFont(title, true);
            RectTransform t = title.rectTransform;
            t.anchorMin = new Vector2(0f, 1f);
            t.anchorMax = new Vector2(1f, 1f);
            t.pivot = new Vector2(0.5f, 1f);
            t.offsetMin = new Vector2(16f, -84f);
            t.offsetMax = new Vector2(-16f, -8f);

            subtitle = MenuFactory.CreateText(box, "Subtitle", "", 26, TextAlignmentOptions.Center, MenuFactory.TextColor, 0f);
            subtitle.overflowMode = TextOverflowModes.Overflow;
            RectTransform s = subtitle.rectTransform;
            s.anchorMin = new Vector2(0f, 0f);
            s.anchorMax = new Vector2(1f, 1f);
            s.offsetMin = new Vector2(16f, 10f);
            s.offsetMax = new Vector2(-16f, -86f);

            canvas.gameObject.SetActive(false);
        }

        private void OnEnable() => PlayerProgression.LeveledUp += Show;
        private void OnDisable() => PlayerProgression.LeveledUp -= Show;

        private void Show(int level)
        {
            title.text = $"SEVİYE {level}!";
            builder.Clear();
            GameDatabase database = SaveManager.Instance != null ? SaveManager.Instance.Database : null;
            if (database != null)
            {
                foreach (WeaponData weapon in database.Weapons)
                {
                    if (weapon == null || weapon.RequiredLevel != level) continue;
                    if (builder.Length > 0) builder.Append(", ");
                    builder.Append(weapon.DisplayName);
                }
            }
            bool gamepad = GameManager.Instance != null && GameManager.Instance.Input.UsingGamepad;
            subtitle.text = builder.Length > 0
                ? $"Yeni silah açıldı: <color=#ffd166>{builder}</color>\n<size=80%>{(gamepad ? "L1" : "Q")} ile seç</size>"
                : "Daha güçlüsün. Atölye'de yeni geliştirmelere bak.";
            box.sizeDelta = new Vector2(680f, builder.Length > 0 ? 170f : 150f);
            timer = showSeconds;
            canvas.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (timer <= 0f) return;
            timer -= Time.unscaledDeltaTime;
            float elapsed = showSeconds - timer;
            float fadeIn = Mathf.Clamp01(elapsed / 0.25f);
            float fadeOut = Mathf.Clamp01(timer / 0.6f);
            group.alpha = Mathf.Min(fadeIn, fadeOut);
            float pop = 1f + 0.15f * Mathf.Max(0f, 1f - elapsed / 0.3f);
            box.localScale = new Vector3(pop, pop, 1f);
            if (timer <= 0f) canvas.gameObject.SetActive(false);
        }
    }
}
