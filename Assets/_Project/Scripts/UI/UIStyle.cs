using TMPro;
using UnityEngine;

namespace LastHaven.UI
{
    /// <summary>
    /// Güncelleme paketi: arayüzün ortak görünümü.
    /// - Yazı tipi: Pixelify Sans (Fonts/Resources/LH_Font_Regular ve LH_Font_Bold).
    ///   Dosyalar "LAST HAVEN > Güncelleme Paketini Uygula" ile oluşturulur. Yoksa TMP'nin varsayılan fontu kalır.
    /// - Kodla çizilen küçük görseller: coin ikonu, yuvarlak köşeli panel, daire. Sprite dosyası gerekmez.
    /// Bir nesneye eklenmez; kodda doğrudan kullanılır.
    /// </summary>
    public static class UIStyle
    {
        public const string RegularFontResource = "LH_Font_Regular";
        public const string BoldFontResource = "LH_Font_Bold";

        public static readonly Color Gold = new Color(1f, 0.82f, 0.3f, 1f);
        public static readonly Color GoldDark = new Color(0.72f, 0.5f, 0.12f, 1f);
        public static readonly Color CardColor = new Color(0.13f, 0.14f, 0.15f, 0.97f);
        public static readonly Color CardHoverColor = new Color(0.17f, 0.18f, 0.19f, 1f);
        public static readonly Color AccentColor = new Color(0.86f, 0.55f, 0.18f, 1f);
        public static readonly Color FrameColor = new Color(0.35f, 0.27f, 0.16f, 1f);

        private static bool fontsLoaded;
        private static TMP_FontAsset regular;
        private static TMP_FontAsset bold;
        private static Sprite coin;
        private static Sprite rounded;
        private static Sprite circle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            fontsLoaded = false;
            regular = null;
            bold = null;
        }

        public static TMP_FontAsset RegularFont
        {
            get
            {
                LoadFonts();
                return regular;
            }
        }

        public static TMP_FontAsset BoldFont
        {
            get
            {
                LoadFonts();
                return bold != null ? bold : regular;
            }
        }

        private static void LoadFonts()
        {
            if (fontsLoaded) return;
            fontsLoaded = true;
            regular = UnityEngine.Resources.Load<TMP_FontAsset>(RegularFontResource);
            bold = UnityEngine.Resources.Load<TMP_FontAsset>(BoldFontResource);
        }

        /// <summary>Yazıya oyunun fontunu verir (font dosyası yoksa dokunmaz).</summary>
        public static void ApplyFont(TMP_Text text, bool useBold = false)
        {
            if (text == null) return;
            TMP_FontAsset font = useBold ? BoldFont : RegularFont;
            if (font == null || text.font == font) return;
            text.font = font;
        }

        /// <summary>Kalın görünmesi gereken yazı mı? (Başlıklar ve kalın stil)</summary>
        public static bool LooksBold(TMP_Text text) =>
            text != null && ((text.fontStyle & FontStyles.Bold) != 0 || text.fontSize >= 40f);

        // ---------------- Kodla çizilen görseller ----------------

        /// <summary>16x16 piksel altın para.</summary>
        public static Sprite Coin
        {
            get
            {
                if (coin != null) return coin;
                const int size = 16;
                Texture2D tex = NewTexture(size, size);
                Color edge = new Color(0.55f, 0.36f, 0.08f, 1f);
                Color body = Gold;
                Color dark = GoldDark;
                Color shine = new Color(1f, 0.96f, 0.7f, 1f);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x - 7.5f, dy = y - 7.5f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        Color c = Color.clear;
                        if (d <= 7.6f) c = edge;
                        if (d <= 6.4f) c = body;
                        if (d <= 6.4f && dx + dy > 4f) c = dark;          // Alt sağ gölge
                        if (d <= 4.2f && d >= 3.0f) c = dark;             // İç halka
                        if (d <= 6.4f && dx < -1f && dy > 1f && d > 3.5f) c = shine; // Sol üst parlama
                        tex.SetPixel(x, y, c);
                    }
                }
                // Ortada küçük bir çizgi (para üstündeki işaret).
                for (int y = 6; y <= 9; y++) tex.SetPixel(7, y, shine);
                tex.Apply();
                coin = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
                coin.name = "lh_coin";
                return coin;
            }
        }

        /// <summary>Yuvarlak köşeli, 9 dilimli panel (Image.type = Sliced ile kullan).</summary>
        public static Sprite RoundedPanel
        {
            get
            {
                if (rounded != null) return rounded;
                const int size = 32;
                const float radius = 8f;
                Texture2D tex = NewTexture(size, size);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                        float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                        float a = Mathf.Clamp01(radius - d + 0.5f);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                tex.filterMode = FilterMode.Bilinear;
                tex.Apply();
                rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                                        SpriteMeshType.FullRect, new Vector4(10f, 10f, 10f, 10f));
                rounded.name = "lh_rounded";
                return rounded;
            }
        }

        /// <summary>Dolu daire (harita noktaları için).</summary>
        public static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int size = 16;
                Texture2D tex = NewTexture(size, size);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 8f));
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(7.5f - d)));
                    }
                }
                tex.filterMode = FilterMode.Bilinear;
                tex.Apply();
                circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                circle.name = "lh_circle";
                return circle;
            }
        }

        private static Texture2D NewTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }
    }
}
