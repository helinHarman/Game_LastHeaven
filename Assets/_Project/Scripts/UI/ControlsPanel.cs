using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// "Kontroller" penceresi: hangi tuş ne yapar tablosu.
    /// Ana menü ve duraklatma menüsü ortak kullanır. Bir nesneye eklenmez; menü scriptleri kodla kurar.
    ///
    /// Bu tablo sadece YAZIDIR, tuşları kendisi atamaz. Tuşlar LastHavenControls input asset'inde
    /// (konuşma tuşları DialogueUI'da, harita tuşu MinimapUI'da) durur; orada bir tuş değişirse Rows'u da güncelle.
    /// Yeni bir cihaz eklemek için (ör. gamepad): Headers'a bir başlık, her satıra bir hücre ekle.
    /// </summary>
    public class ControlsPanel
    {
        private static readonly string[] Headers = { "Hareket", "Klavye ve Fare" };

        private static readonly string[][] Rows =
        {
            new[] { "Yürü", "W A S D" },
            new[] { "Koş (dayanıklılık harcar)", "Sol Shift" },
            new[] { "Nişan al", "Fare" },
            new[] { "Saldır / ateş et", "Sol tık" },
            new[] { "Şarjör değiştir", "R" },
            new[] { "Silah değiştir", "Q" },
            new[] { "Etkileşim: topla, konuş, inşa et", "E" },
            new[] { "Envanter", "Tab" },
            new[] { "Haritayı büyüt / küçült", "M" },
            new[] { "Konuşmayı ilerlet", "E, Boşluk ya da Enter" },
            new[] { "Konuşmada cevap seç", "1, 2, 3" },
            new[] { "Duraklat / açık pencereyi kapat", "Esc" }
        };

        private readonly RectTransform root;

        public ControlsPanel(Transform parent, Action onBack)
        {
            root = MenuFactory.CreatePanel(parent, "ControlsPanel", new Vector2(1200f, 900f));
            root.GetComponent<VerticalLayoutGroup>().spacing = 6f;
            MenuFactory.CreateText(root, "Title", "KONTROLLER", 46, TextAlignmentOptions.Center, MenuFactory.TitleColor, 64f);

            AddRow(Headers, MenuFactory.TitleColor, false);
            for (int i = 0; i < Rows.Length; i++) AddRow(Rows[i], MenuFactory.TextColor, i % 2 == 0);

            MenuFactory.CreateSpacer(root, 0f, true);
            MenuFactory.CreateButton(root, "Geri", () => onBack?.Invoke());
            root.gameObject.SetActive(false);
        }

        public void Show() => root.gameObject.SetActive(true);

        public void Hide() => root.gameObject.SetActive(false);

        /// <summary>Tablonun bir satırı: hücreler eşit genişlikte yan yana dizilir.</summary>
        private void AddRow(string[] cells, Color textColor, bool shaded)
        {
            Image background = MenuFactory.CreateImage("Row_" + cells[0], root, shaded ? UIStyle.CardHoverColor : Color.clear, false);
            MenuFactory.SetHeight(background.gameObject, 44f);

            HorizontalLayoutGroup layout = background.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(20, 20, 0, 0);
            layout.spacing = 20f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            foreach (string cell in cells)
            {
                TMP_Text text = MenuFactory.CreateText(background.transform, "Cell", cell, 25, TextAlignmentOptions.Left, textColor, 0f);
                LayoutElement element = text.gameObject.AddComponent<LayoutElement>();
                element.preferredWidth = 0f; // Yazı uzunluğu sütunları kaydırmasın; hepsi eşit pay alsın.
                element.flexibleWidth = 1f;
            }
        }
    }
}
