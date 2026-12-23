using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Content = LastHaven.UI.HowToPlayContent;

namespace LastHaven.UI
{
    /// <summary>
    /// "Nasıl Oynanır" penceresi: beş sekmeli, resimli oyun rehberi.
    /// Ana menü ve duraklatma menüsü ortak kullanır. Bir nesneye eklenmez; menü scriptleri kodla kurar.
    ///
    /// - Yazılar ve resim adları HowToPlayContent'te, resimler Sprites/Resources/HowToPlay klasöründedir.
    /// - Her sekme ayrı bir sayfadır; düğmeye basınca sadece o sayfa açık kalır.
    /// - Sekmeler normal Button olduğu için fare, klavye ve gamepad ile çalışır (MenuNavigator).
    ///
    /// Sayfa içindeki konumlar sol üst köşeden (x sağa, y aşağı) piksel olarak verilir (1920x1080 referans).
    /// </summary>
    public class HowToPlayPanel
    {
        private const float PageWidth = 1648f;
        private const float PageHeight = 700f;
        private const float TabHeight = 60f;
        private const float Gap = 24f;
        private const string ResourceFolder = "HowToPlay/";

        private static readonly Color TabColor = new Color(0.2f, 0.17f, 0.12f, 1f);
        private static readonly Color BarBackColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        private static readonly Color PictureBackColor = new Color(0.22f, 0.23f, 0.25f, 1f);
        private static readonly Color ActiveTabTextColor = new Color(0.1f, 0.07f, 0.03f, 1f);

        private readonly RectTransform root;
        private readonly string[] tabNames = { "Oyunun Amacı", "Zombiler", "Bölgeler", "Kasaba", "Silah ve Eşya" };
        private readonly Button[] tabs;
        private readonly RectTransform[] pages;

        public HowToPlayPanel(Transform parent, Action onBack)
        {
            root = MenuFactory.CreatePanel(parent, "HowToPlayPanel", new Vector2(1720f, 1000f));
            MenuFactory.CreateText(root, "Title", "NASIL OYNANIR", 46, TextAlignmentOptions.Center, MenuFactory.TitleColor, 56f);

            tabs = new Button[tabNames.Length];
            pages = new RectTransform[tabNames.Length];
            BuildTabs();

            RectTransform body = MenuFactory.CreateRect("Body", root);
            MenuFactory.SetHeight(body.gameObject, PageHeight);
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i] = MenuFactory.CreateRect("Page_" + tabNames[i], body);
                Place(pages[i], 0f, 0f, PageWidth, PageHeight);
            }
            BuildGoalPage(pages[0]);
            BuildZombiePage(pages[1]);
            BuildAreaPage(pages[2]);
            BuildTownPage(pages[3]);
            BuildItemPage(pages[4]);

            MenuFactory.CreateButton(root, "Geri", () => onBack?.Invoke());
            root.gameObject.SetActive(false);
        }

        public void Show()
        {
            root.gameObject.SetActive(true);
            SelectTab(0);
            MenuNavigator.FocusFirst(tabs[0]);
        }

        public void Hide() => root.gameObject.SetActive(false);

        // ---------------- Sekmeler ----------------

        private void BuildTabs()
        {
            RectTransform row = MenuFactory.CreateRect("Tabs", root);
            MenuFactory.SetHeight(row.gameObject, TabHeight);
            float width = ColumnWidth(tabs.Length, 12f);
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i; // Düğme kendi numarasını hatırlasın (döngü değişkeni sonradan değişir).
                tabs[i] = MenuFactory.CreateButton(row, tabNames[i], () => SelectTab(index), TabHeight);
                Place((RectTransform)tabs[i].transform, i * (width + 12f), 0f, width, TabHeight);
            }
        }

        private void SelectTab(int selected)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                bool active = i == selected;
                pages[i].gameObject.SetActive(active);
                tabs[i].image.color = active ? UIStyle.AccentColor : TabColor;
                tabs[i].GetComponentInChildren<TMP_Text>().color = active ? ActiveTabTextColor : MenuFactory.TextColor;
            }
        }

        // ---------------- Sayfalar ----------------

        private static void BuildGoalPage(Transform page)
        {
            RectTransform banner = Box(page, 0f, 0f, PageWidth, 100f);
            Label(banner, Content.Goal, 28, 24f, 0f, PageWidth - 48f, 100f, MenuFactory.TextColor, TextAlignmentOptions.Center);

            float width = ColumnWidth(Content.Loop.Length, Gap);
            for (int i = 0; i < Content.Loop.Length; i++)
            {
                Content.Step step = Content.Loop[i];
                RectTransform card = Box(page, i * (width + Gap), 124f, width, 366f);
                Picture(card, step.Picture, 16f, 16f, 362f, 160f, true);
                Label(card, $"{i + 1}. {step.Title}", 30, 20f, 190f, width - 40f, 40f, MenuFactory.TitleColor);
                Label(card, step.Text, 24, 20f, 236f, width - 40f, 118f, MenuFactory.TextColor);
            }

            width = ColumnWidth(Content.Rules.Length, Gap);
            for (int i = 0; i < Content.Rules.Length; i++)
            {
                RectTransform card = Box(page, i * (width + Gap), 514f, width, 186f);
                Label(card, Content.Rules[i].title, 28, 22f, 14f, width - 44f, 38f, MenuFactory.TitleColor);
                Label(card, Content.Rules[i].text, 23, 22f, 56f, width - 44f, 122f, MenuFactory.TextColor);
            }
        }

        private static void BuildZombiePage(Transform page)
        {
            float width = ColumnWidth(Content.Zombies.Length, Gap);
            for (int i = 0; i < Content.Zombies.Length; i++)
            {
                Content.Zombie zombie = Content.Zombies[i];
                RectTransform card = Box(page, i * (width + Gap), 0f, width, PageHeight);

                float pictureX = (width - 486f) * 0.5f;
                Picture(card, "stage_" + zombie.Id, pictureX, 24f, 486f, 210f, true);
                Image body = Picture(card, $"zombie_{zombie.Id}_0", (width - 192f) * 0.5f, 34f, 192f, 192f);
                body.gameObject.AddComponent<UISpriteLoop>().Play(LoadFrames(zombie.Id, 4), 6f);

                Label(card, zombie.Name, 36, pictureX, 246f, 486f, 46f, MenuFactory.TitleColor);
                Label(card, zombie.Tagline, 23, pictureX, 290f, 486f, 32f, MenuFactory.MutedColor);

                Bar(card, "Can", zombie.Health / Content.MaxHealth, pictureX, 334f, 486f, MenuFactory.GoodColor);
                Bar(card, "Hız", zombie.Speed / Content.MaxSpeed, pictureX, 366f, 486f, UIStyle.Gold);
                Bar(card, "Hasar", zombie.Damage / Content.MaxDamage, pictureX, 398f, 486f, MenuFactory.DangerColor);
                Bar(card, "Görüş", zombie.Sight / Content.MaxSight, pictureX, 430f, 486f, MenuFactory.MutedColor);

                Label(card, "Nasıl savaşılır?", 26, pictureX, 468f, 486f, 36f, MenuFactory.TitleColor);
                Bullets(card, zombie.Tips, pictureX, 508f, 486f, 46f);
                Label(card, $"Ödül: {zombie.Xp} deneyim, {zombie.Gold} altın", 23, pictureX, 654f, 486f, 32f, UIStyle.Gold);
            }
        }

        private static void BuildAreaPage(Transform page)
        {
            float width = ColumnWidth(Content.Areas.Length, Gap);
            for (int i = 0; i < Content.Areas.Length; i++)
            {
                Content.Area area = Content.Areas[i];
                RectTransform card = Box(page, i * (width + Gap), 0f, width, PageHeight);

                float x = (width - 480f) * 0.5f;
                Picture(card, area.Picture, x, 24f, 480f, 300f, true);
                Label(card, area.Name, 36, x, 334f, 300f, 46f, MenuFactory.TitleColor);
                Label(card, "Tehlike", 21, x + 280f, 340f, 104f, 36f, MenuFactory.MutedColor, TextAlignmentOptions.Right);
                for (int d = 0; d < 3; d++)
                {
                    Image dot = MenuFactory.CreateImage("Danger", card, d < area.Danger ? MenuFactory.DangerColor : BarBackColor, false);
                    dot.sprite = UIStyle.Circle;
                    Place(dot.rectTransform, x + 396f + d * 29f, 347f, 24f, 24f);
                }
                Label(card, area.HowToReach, 22, x, 380f, 480f, 32f, MenuFactory.MutedColor);
                Label(card, area.Text, 24, x, 418f, 480f, 128f, MenuFactory.TextColor);

                Label(card, area.FindTitle, 24, x, 554f, 480f, 34f, MenuFactory.TitleColor);
                float cell = 480f / area.Finds.Length;
                for (int f = 0; f < area.Finds.Length; f++)
                {
                    Picture(card, area.Finds[f].icon, x + f * cell + (cell - 56f) * 0.5f, 592f, 56f, 56f);
                    Label(card, area.Finds[f].label, 19, x + f * cell, 652f, cell, 28f, MenuFactory.TextColor, TextAlignmentOptions.Center);
                }
            }
        }

        private static void BuildTownPage(Transform page)
        {
            float width = ColumnWidth(Content.Buildings.Length, 20f);
            for (int i = 0; i < Content.Buildings.Length; i++)
            {
                Content.Card building = Content.Buildings[i];
                RectTransform card = Box(page, i * (width + 20f), 0f, width, 366f);
                PictureFrame(card, building.Picture, 16f, 16f, width - 32f, 146f, 128f);
                Label(card, building.Name, 27, 18f, 170f, width - 36f, 36f, MenuFactory.TitleColor);

                Label(card, "Bedel", 21, 18f, 210f, 70f, 36f, MenuFactory.MutedColor);
                Cost(card, "icon_wood", building.Wood, 84f, 210f);
                if (building.Metal > 0) Cost(card, "icon_metal", building.Metal, 162f, 210f);
                Label(card, building.Text, 22, 18f, 250f, width - 36f, 84f, MenuFactory.TextColor);
                if (building.Level > 0)
                    Label(card, $"Gereken seviye: {building.Level}", 20, 18f, 330f, width - 36f, 28f, UIStyle.Gold);
            }

            width = ColumnWidth(Content.Town.Length, 20f);
            for (int i = 0; i < Content.Town.Length; i++)
            {
                RectTransform card = Box(page, i * (width + 20f), 386f, width, 314f);
                PictureFrame(card, Content.Town[i].Picture, 16f, 16f, width - 32f, 122f, 96f);
                Label(card, Content.Town[i].Name, 27, 18f, 148f, width - 36f, 36f, MenuFactory.TitleColor);
                Label(card, Content.Town[i].Text, 22, 18f, 188f, width - 36f, 118f, MenuFactory.TextColor);
            }
        }

        private static void BuildItemPage(Transform page)
        {
            float width = ColumnWidth(Content.Weapons.Length, 20f);
            for (int i = 0; i < Content.Weapons.Length; i++)
            {
                Content.Card weapon = Content.Weapons[i];
                RectTransform card = Box(page, i * (width + 20f), 0f, width, 400f);
                PictureFrame(card, weapon.Picture, 16f, 16f, width - 32f, 150f, 128f);
                Label(card, weapon.Name, 28, 18f, 176f, width - 36f, 38f, MenuFactory.TitleColor);
                Label(card, $"Seviye {weapon.Level}", 21, 18f, 214f, width - 36f, 30f, UIStyle.Gold);
                Bar(card, "Hasar", weapon.Damage / Content.MaxWeaponDamage, 18f, 252f, width - 36f, MenuFactory.DangerColor);
                Label(card, weapon.Text, 23, 18f, 294f, width - 36f, 96f, MenuFactory.TextColor);
            }

            const int columns = 5;
            width = ColumnWidth(columns, 20f);
            for (int i = 0; i < Content.Items.Length; i++)
            {
                RectTransform card = Box(page, i % columns * (width + 20f), 424f + i / columns * 144f, width, 132f);
                PictureFrame(card, Content.Items[i].Picture, 16f, 16f, 100f, 100f, 64f);
                Label(card, Content.Items[i].Name, 25, 130f, 28f, width - 140f, 36f, MenuFactory.TitleColor);
                Label(card, Content.Items[i].Text, 21, 130f, 66f, width - 140f, 34f, MenuFactory.TextColor);
            }
        }

        // ---------------- Yapı taşları ----------------

        /// <summary>Sayfayı eşit sütunlara böler: bir sütunun genişliği.</summary>
        private static float ColumnWidth(int count, float gap) => (PageWidth - gap * (count - 1)) / count;

        /// <summary>Nesneyi üst nesnenin sol üst köşesine göre yerleştirir.</summary>
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static RectTransform Box(Transform parent, float x, float y, float width, float height)
        {
            Image box = MenuFactory.CreateImage("Card", parent, UIStyle.CardColor, false);
            box.sprite = UIStyle.RoundedPanel;
            box.type = Image.Type.Sliced;
            Place(box.rectTransform, x, y, width, height);
            return box.rectTransform;
        }

        private static TMP_Text Label(Transform parent, string text, float size, float x, float y, float width, float height,
            Color color, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            TMP_Text label = MenuFactory.CreateText(parent, "Text", text, size, alignment, color, 0f);
            Place(label.rectTransform, x, y, width, height);
            return label;
        }

        /// <summary>Resources/HowToPlay içinden resim. Dosya yoksa boş (görünmez) kalır, oyun hata vermez.</summary>
        private static Image Picture(Transform parent, string spriteName, float x, float y, float width, float height, bool framed = false)
        {
            if (framed)
            {
                Image frame = MenuFactory.CreateImage("Frame", parent, UIStyle.FrameColor, false);
                Place(frame.rectTransform, x - 3f, y - 3f, width + 6f, height + 6f);
            }
            Image image = MenuFactory.CreateImage(spriteName, parent, Color.white, false);
            image.sprite = LoadSprite(spriteName);
            image.preserveAspect = true;
            image.enabled = image.sprite != null;
            Place(image.rectTransform, x, y, width, height);
            return image;
        }

        /// <summary>Koyu bir kutunun ortasında duran resim (en fazla "size" yüksekliğinde).</summary>
        private static void PictureFrame(Transform parent, string spriteName, float x, float y, float width, float height, float size)
        {
            Image back = MenuFactory.CreateImage("PictureBack", parent, PictureBackColor, false);
            back.sprite = UIStyle.RoundedPanel;
            back.type = Image.Type.Sliced;
            Place(back.rectTransform, x, y, width, height);
            float pictureWidth = Mathf.Min(width - 12f, size * 1.6f);
            Picture(back.transform, spriteName, (width - pictureWidth) * 0.5f, (height - size) * 0.5f, pictureWidth, size);
        }

        private static void Bar(Transform parent, string label, float ratio, float x, float y, float width, Color color)
        {
            Label(parent, label, 21, x, y, 84f, 28f, MenuFactory.TextColor, TextAlignmentOptions.Left);
            float barWidth = width - 90f;
            Image back = MenuFactory.CreateImage("BarBack", parent, BarBackColor, false);
            Place(back.rectTransform, x + 90f, y + 6f, barWidth, 16f);
            Image fill = MenuFactory.CreateImage("BarFill", back.transform, color, false);
            Place(fill.rectTransform, 2f, 2f, (barWidth - 4f) * Mathf.Clamp01(ratio), 12f);
        }

        /// <summary>Her satırı (\n) ayrı madde olarak yazar.</summary>
        private static void Bullets(Transform parent, string lines, float x, float y, float width, float lineHeight)
        {
            string[] items = lines.Split('\n');
            for (int i = 0; i < items.Length; i++)
            {
                Image dot = MenuFactory.CreateImage("Bullet", parent, UIStyle.AccentColor, false);
                Place(dot.rectTransform, x, y + i * lineHeight + 10f, 10f, 10f);
                Label(parent, items[i], 22, x + 24f, y + i * lineHeight, width - 24f, lineHeight, MenuFactory.TextColor);
            }
        }

        private static void Cost(Transform parent, string icon, int amount, float x, float y)
        {
            Picture(parent, icon, x, y - 2f, 36f, 36f);
            Label(parent, "x" + amount, 22, x + 38f, y, 44f, 36f, MenuFactory.TextColor);
        }

        private static Sprite LoadSprite(string spriteName) => UnityEngine.Resources.Load<Sprite>(ResourceFolder + spriteName);

        private static Sprite[] LoadFrames(string zombieId, int count)
        {
            Sprite[] frames = new Sprite[count];
            for (int i = 0; i < count; i++) frames[i] = LoadSprite($"zombie_{zombieId}_{i}");
            return frames;
        }
    }
}
