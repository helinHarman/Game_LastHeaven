using LastHaven.Effects;
using LastHaven.Enemies;
using LastHaven.UI;
using LastHaven.Weapons;
using LastHaven.World;
using UnityEngine;

namespace LastHaven.Core
{
    /// <summary>
    /// Güncelleme paketi: yeni sistemleri oyun başlarken KENDİLİĞİNDEN kurar; sahneye ya da prefab'a bir şey eklemek gerekmez.
    /// Kalıcı "_UpdatePack" nesnesi (DontDestroyOnLoad) şunları taşır:
    /// CoinEffects (coin ikonları), ZombieLootDrops (zombiden kaynak), TreeChopping (ağaç kesme),
    /// MinimapUI (küçük harita), LevelUpBanner (seviye atlama), StoryIntroUI (giriş hikâyesi), UIFontApplier (font),
    /// MenuNavigator (menülerde klavye/gamepad seçimi), GamepadAimMarker (gamepad nişan noktası).
    /// Bir nesneye eklenmez.
    /// </summary>
    public static class UpdatePackBootstrap
    {
        private static GameObject root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            root = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (root != null) return;
            root = new GameObject("_UpdatePack");
            Object.DontDestroyOnLoad(root);
            root.AddComponent<UIFontApplier>();
            root.AddComponent<CoinEffects>();
            root.AddComponent<ZombieLootDrops>();
            root.AddComponent<TreeChopping>();
            root.AddComponent<MinimapUI>();
            root.AddComponent<LevelUpBanner>();
            root.AddComponent<StoryIntroUI>();
            root.AddComponent<MenuNavigator>();
            root.AddComponent<GamepadAimMarker>();
        }
    }
}
