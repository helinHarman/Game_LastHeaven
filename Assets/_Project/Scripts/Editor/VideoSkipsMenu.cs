using LastHaven.Dev;
using UnityEditor;
using UnityEngine;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// "LAST HAVEN > Dev > Video" menüsü: teslim videosu atlamaları. Asıl iş Scripts/Dev/VideoSkips'te.
    /// Çekimde menü yerine parantez içindeki tuşu kullan; menü ekran kaydına girer.
    /// </summary>
    public static class VideoSkipsMenu
    {
        private const string Root = "LAST HAVEN/Dev/Video/";
        private const int Shots = 0, Waves = 20, Helpers = 40;

        [MenuItem(Root + "1 Ateş ve eşya toplama (F1)", false, Shots + 1)]
        private static void Fire() => Run(1);

        [MenuItem(Root + "2 Kemal Usta ve çit kurma (F2)", false, Shots + 2)]
        private static void Build() => Run(2);

        [MenuItem(Root + "3 Ölü Şehir (F3)", false, Shots + 3)]
        private static void City() => Run(3);

        [MenuItem(Root + "4 Orman (F4)", false, Shots + 4)]
        private static void Forest() => Run(4);

        [MenuItem(Root + "5 Atölye (F5)", false, Shots + 5)]
        private static void Workshop() => Run(5);

        [MenuItem(Root + "6 Gece saldırısı (F6)", false, Waves + 1)]
        private static void Night() => Run(6);

        [MenuItem(Root + "7 Dalgayı bitir (F7)", false, Waves + 2)]
        private static void EndWave() => Run(7);

        [MenuItem(Root + "8 Son Savunma (F8)", false, Waves + 3)]
        private static void Final() => Run(8);

        [MenuItem(Root + "9 Son dalgayı bitir ve Zafer (F9)", false, Waves + 4)]
        private static void Victory() => Run(9);

        [MenuItem(Root + "Üç zombi türünü çağır (F11)", false, Helpers + 1)]
        private static void Summon() => Run(11);

        [MenuItem(Root + "Ölmeme koruması aç veya kapat (F12)", false, Helpers + 2)]
        private static void Protection() => Run(12);

        private static void Run(int key)
        {
            if (!Application.isPlaying)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play'e bas (MainMenu ya da SandBox sahnesinde).", "Tamam");
                return;
            }
            VideoSkips.Run(key);
        }
    }
}
