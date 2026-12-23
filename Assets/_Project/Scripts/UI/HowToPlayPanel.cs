using System;
using TMPro;
using UnityEngine;

namespace LastHaven.UI
{
    /// <summary>
    /// "Nasıl Oynanır" penceresi: oyunun amacı ve gündüz/gece döngüsü.
    /// Ana menü ve duraklatma menüsü ortak kullanır. Bir nesneye eklenmez; menü scriptleri kodla kurar.
    /// Metni değiştirmek için sadece aşağıdaki Sections listesini düzenle.
    /// </summary>
    public class HowToPlayPanel
    {
        private static readonly (string title, string text)[] Sections =
        {
            ("Amaç", "Kasabadaki sığınağı ayakta tut, görevleri tamamla ve Son Savunma'yı kazan."),
            ("Gündüz: topla", "Şehri ve ormanı ara, ağaç kes. Odun, metal, yiyecek ve cephane bul."),
            ("Kasabayı geliştir", "İnşa noktalarında duvar ve yapı kur. Atölye'den altınla eşya ve geliştirme al."),
            ("Halkı doyur", "ERZAK sandığına yiyecek bırak. Kasaba üst üste aç kalırsa moral düşer."),
            ("Gece: savun", "Hava kararınca zombiler kasabaya saldırır. Duvarlarını koru, dalgayı püskürt."),
            ("Kaybetme", "Ölürsen ya da kasabanın morali sıfıra inerse oyun biter.")
        };

        private readonly RectTransform root;

        public HowToPlayPanel(Transform parent, Action onBack)
        {
            root = MenuFactory.CreatePanel(parent, "HowToPlayPanel", new Vector2(1200f, 860f));
            MenuFactory.CreateText(root, "Title", "NASIL OYNANIR", 46, TextAlignmentOptions.Center, MenuFactory.TitleColor, 64f);

            string titleColor = ColorUtility.ToHtmlStringRGB(MenuFactory.TitleColor);
            foreach ((string title, string text) in Sections)
            {
                MenuFactory.CreateText(root, "Section_" + title, $"<color=#{titleColor}><b>{title}</b></color>\n{text}",
                    25, TextAlignmentOptions.Left, MenuFactory.TextColor, 78f);
            }

            MenuFactory.CreateSpacer(root, 0f, true);
            MenuFactory.CreateButton(root, "Geri", () => onBack?.Invoke());
            root.gameObject.SetActive(false);
        }

        public void Show() => root.gameObject.SetActive(true);

        public void Hide() => root.gameObject.SetActive(false);
    }
}
