using System;
using LastHaven.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LastHaven.UI
{
    /// <summary>
    /// Ayarlar penceresi (ana menü ve duraklatma menüsü ortak kullanır): Ana Ses, Müzik, Efektler, Tam Ekran.
    /// Değerler GameSettings'e yazılır. Bir nesneye eklenmez; menü scriptleri kodla kurar.
    /// </summary>
    public class SettingsPanel
    {
        private readonly RectTransform root;
        private readonly Slider master;
        private readonly Slider music;
        private readonly Slider sfx;
        private readonly Toggle fullscreen;

        public GameObject GameObject => root.gameObject;

        public SettingsPanel(Transform parent, Action onBack)
        {
            root = MenuFactory.CreatePanel(parent, "SettingsPanel", new Vector2(760f, 620f));
            MenuFactory.CreateText(root, "Title", "AYARLAR", 46, TextAlignmentOptions.Center, MenuFactory.TitleColor, 64f);
            master = MenuFactory.CreateSlider(root, "Ana Ses", GameSettings.MasterVolume, GameSettings.SetMasterVolume);
            music = MenuFactory.CreateSlider(root, "Müzik", GameSettings.MusicVolume, GameSettings.SetMusicVolume);
            sfx = MenuFactory.CreateSlider(root, "Efektler", GameSettings.SfxVolume, GameSettings.SetSfxVolume);
            fullscreen = MenuFactory.CreateToggle(root, "Tam Ekran", GameSettings.Fullscreen, GameSettings.SetFullscreen);
            MenuFactory.CreateText(root, "Note", "Tam ekran sadece oyunun build'inde çalışır.",
                20, TextAlignmentOptions.Center, MenuFactory.MutedColor, 56f);
            MenuFactory.CreateSpacer(root, 10f, true);
            MenuFactory.CreateButton(root, "Geri", () =>
            {
                GameSettings.Save();
                onBack?.Invoke();
            });
            root.gameObject.SetActive(false);
        }

        public void Show()
        {
            master.SetValueWithoutNotify(GameSettings.MasterVolume);
            music.SetValueWithoutNotify(GameSettings.MusicVolume);
            sfx.SetValueWithoutNotify(GameSettings.SfxVolume);
            fullscreen.SetIsOnWithoutNotify(GameSettings.Fullscreen);
            root.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (root.gameObject.activeSelf) GameSettings.Save();
            root.gameObject.SetActive(false);
        }
    }
}
