using System;
using UnityEngine;

namespace LastHaven.Core
{
    /// <summary>
    /// Oyuncu ayarları (Ayarlar menüsü). Bilgisayarda kalıcıdır (PlayerPrefs), kayıt dosyasından bağımsızdır.
    /// - Ana Ses: bütün seslerin düzeyi (AudioListener.volume), hemen uygulanır.
    /// - Müzik / Efektler: AudioManager kullanır (Phase 10). Değişince Changed olayı yayınlanır.
    /// - Tam Ekran: oyun penceresi (Editor'da etkisi yok, sadece build'de).
    /// Bir nesneye eklenmez; oyun açılırken kendiliğinden yüklenir.
    /// </summary>
    public static class GameSettings
    {
        private const string MasterKey = "lh_master_volume";
        private const string MusicKey = "lh_music_volume";
        private const string SfxKey = "lh_sfx_volume";
        private const string FullscreenKey = "lh_fullscreen";

        public static float MasterVolume => PlayerPrefs.GetFloat(MasterKey, 0.8f);
        public static float MusicVolume => PlayerPrefs.GetFloat(MusicKey, 0.7f);
        public static float SfxVolume => PlayerPrefs.GetFloat(SfxKey, 0.8f);
        public static bool Fullscreen => PlayerPrefs.GetInt(FullscreenKey, 1) == 1;

        /// <summary>Herhangi bir ayar değişti (AudioManager ses düzeylerini yeniler).</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyOnStartup()
        {
            AudioListener.volume = MasterVolume;
            if (!Application.isEditor) Screen.fullScreen = Fullscreen;
        }

        public static void SetMasterVolume(float value)
        {
            value = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MasterKey, value);
            AudioListener.volume = value;
            Changed?.Invoke();
        }

        public static void SetMusicVolume(float value)
        {
            PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value));
            Changed?.Invoke();
        }

        public static void SetSfxVolume(float value)
        {
            PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value));
            Changed?.Invoke();
        }

        public static void SetFullscreen(bool value)
        {
            PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
            Screen.fullScreen = value;
            Changed?.Invoke();
        }

        /// <summary>Ayarları diske yazar (menü kapanınca çağrılır).</summary>
        public static void Save() => PlayerPrefs.Save();
    }
}
