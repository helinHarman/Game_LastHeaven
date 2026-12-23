using System.Collections.Generic;
using LastHaven.Building;
using LastHaven.Core;
using LastHaven.Defense;
using LastHaven.Items;
using LastHaven.Quests;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastHaven.Audio
{
    /// <summary>
    /// Merkezi ses yöneticisi (GDD: "AudioManager üzerinden merkezi bir ses yönetim sistemi").
    /// - Müzik: sahneye göre seçilir (ana menü, kasaba, Ölü Şehir, orman). Zombi dalgasında savaş müziği,
    ///   büyük sürüde final müziği çalar. Parçalar arasında yumuşak geçiş yapar. Duraklatınca müzik kısılır.
    /// - Ortam sesi: rüzgâr, orman, şehir (uzak zombi iniltileri).
    /// - Efektler: aynı anda birçok ses için bir kaynak havuzu. PlaySfxAt uzaklığa göre sesi kısar ve sağa/sola verir.
    /// - Oyun olaylarına kendisi bağlanır: eşya alma, eşya kullanma, inşa, görev tamamlama, dalga borusu,
    ///   haritaya varış, Game Over ve Zafer müzikleri.
    /// Ses düzeyleri Ayarlar menüsündeki Müzik ve Efektler değerlerine uyar (GameSettings).
    ///
    /// Konum: _Systems prefab'ı ("Create Phase 10 Content" aracı ekler ve Library alanını bağlar).
    /// </summary>
    [DefaultExecutionOrder(-700)]
    [DisallowMultipleComponent]
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [SerializeField] private SoundLibrary library;

        [Header("Düzeyler (ayarlarla çarpılır)")]
        [SerializeField, Range(0f, 1f)] private float musicLevel = 0.55f;
        [SerializeField, Range(0f, 1f)] private float ambienceLevel = 0.35f;
        [SerializeField, Range(0f, 1f)] private float sfxLevel = 0.9f;
        [Tooltip("Duraklatma menüsü açıkken müzik bu oranda kısılır.")]
        [SerializeField, Range(0f, 1f)] private float pausedMusicFactor = 0.4f;
        [SerializeField, Min(0.1f)] private float musicFadeSeconds = 1.5f;

        [Header("Uzaklık (PlaySfxAt)")]
        [SerializeField, Min(0f)] private float fullVolumeDistance = 5f;
        [SerializeField, Min(1f)] private float silentDistance = 18f;
        [SerializeField, Min(1)] private int sfxVoices = 16;

        private AudioSource musicA;
        private AudioSource musicB;
        private AudioSource activeMusic;
        private AudioSource ambience;
        private AudioSource stinger;
        private readonly List<AudioSource> pool = new List<AudioSource>();
        private int nextVoice;

        private AudioClip wantedMusic;
        private bool lastWaveActive;
        private float nextCheck;
        private QuestManager quests;

        public SoundLibrary Library => library;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) return;
            Instance = this;
            if (library == null) Debug.LogWarning("[AudioManager] Library alanı boş. 'LAST HAVEN > Create Phase 10 Content' çalıştır.", this);

            musicA = CreateSource("MusicA", true);
            musicB = CreateSource("MusicB", true);
            activeMusic = musicA;
            ambience = CreateSource("Ambience", true);
            stinger = CreateSource("Stinger", false);
            for (int i = 0; i < Mathf.Max(1, sfxVoices); i++) pool.Add(CreateSource("Sfx" + i, false));
        }

        private AudioSource CreateSource(string sourceName, bool loop)
        {
            GameObject go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }

        private void OnEnable()
        {
            GameEvents.ItemCollected += OnItemCollected;
            GameEvents.ItemUsed += OnItemUsed;
            GameEvents.BuildingChanged += OnBuildingChanged;
            GameManager.StateChanged += OnStateChanged;
            WaveDirector.Changed += OnWaveChanged;
            GameSettings.Changed += OnSettingsChanged;
        }

        private void OnDisable()
        {
            GameEvents.ItemCollected -= OnItemCollected;
            GameEvents.ItemUsed -= OnItemUsed;
            GameEvents.BuildingChanged -= OnBuildingChanged;
            GameManager.StateChanged -= OnStateChanged;
            WaveDirector.Changed -= OnWaveChanged;
            GameSettings.Changed -= OnSettingsChanged;
        }

        private void Start()
        {
            quests = QuestManager.Instance;
            if (quests != null) quests.QuestCompleted += OnQuestCompleted;
            if (GameSession.Instance != null) GameSession.Instance.Arrived += OnArrived;
        }

        private void OnDestroy()
        {
            if (quests != null) quests.QuestCompleted -= OnQuestCompleted;
            if (GameSession.Instance != null) GameSession.Instance.Arrived -= OnArrived;
            if (Instance == this) Instance = null;
        }

        // ---------------- Müzik ve ortam ----------------

        private void Update()
        {
            if (Instance != this || library == null) return;
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 0.5f;
                ChooseMusic();
                ChooseAmbience();
            }
            UpdateMusicVolumes();
        }

        private GameState CurrentState => GameManager.Instance != null ? GameManager.Instance.CurrentState : GameState.Playing;

        private void ChooseMusic()
        {
            GameState state = CurrentState;
            if (state == GameState.GameOver || state == GameState.Victory)
            {
                wantedMusic = null;
                return;
            }
            if (state == GameState.MainMenu)
            {
                wantedMusic = library.MenuMusic;
                return;
            }
            WaveDirector waves = WaveDirector.Instance;
            if (waves != null && waves.IsWaveActive)
            {
                wantedMusic = waves.IsFinalWave && library.FinalMusic != null ? library.FinalMusic : library.CombatMusic;
                return;
            }
            switch (SceneManager.GetActiveScene().name)
            {
                case "DeadCity": wantedMusic = library.CityMusic; break;
                case "Forest": wantedMusic = library.ForestMusic; break;
                case "MainMenu": wantedMusic = library.MenuMusic; break;
                default: wantedMusic = library.SettlementMusic; break;
            }
        }

        private void ChooseAmbience()
        {
            AudioClip clip;
            switch (SceneManager.GetActiveScene().name)
            {
                case "DeadCity": clip = library.CityAmbience; break;
                case "Forest": clip = library.ForestAmbience; break;
                default: clip = library.WindAmbience; break;
            }
            GameState state = CurrentState;
            if (state == GameState.GameOver || state == GameState.Victory) clip = null;
            if (ambience.clip != clip)
            {
                ambience.clip = clip;
                if (clip != null) ambience.Play();
                else ambience.Stop();
            }
            float factor = state == GameState.MainMenu ? 0.5f : 1f;
            ambience.volume = ambienceLevel * factor * GameSettings.SfxVolume;
        }

        private void UpdateMusicVolumes()
        {
            if (activeMusic.clip != wantedMusic)
            {
                // Yeni parça: diğer kaynağa geç, eskisini yavaşça kıs.
                AudioSource other = activeMusic == musicA ? musicB : musicA;
                if (wantedMusic != null && other.clip == wantedMusic && other.isPlaying)
                {
                    activeMusic = other;
                }
                else
                {
                    activeMusic = other;
                    activeMusic.clip = wantedMusic;
                    activeMusic.volume = 0f;
                    if (wantedMusic != null) activeMusic.Play();
                }
            }

            float target = musicLevel * GameSettings.MusicVolume * (CurrentState == GameState.Paused ? pausedMusicFactor : 1f);
            float step = Time.unscaledDeltaTime / musicFadeSeconds;
            foreach (AudioSource source in new[] { musicA, musicB })
            {
                float goal = source == activeMusic && source.clip != null ? target : 0f;
                source.volume = Mathf.MoveTowards(source.volume, goal, Mathf.Max(step * musicLevel, 0.0001f));
                if (source != activeMusic && source.volume <= 0.001f && source.isPlaying) source.Stop();
            }
        }

        private void OnSettingsChanged()
        {
            if (stinger != null && stinger.isPlaying) stinger.volume = musicLevel * GameSettings.MusicVolume;
        }

        // ---------------- Efektler ----------------

        /// <summary>2D (her yerden aynı) efekt sesi.</summary>
        public void PlaySfx(AudioClip clip, float volume = 1f, float pitchVariation = 0.06f)
        {
            if (clip == null) return;
            AudioSource source = NextVoice();
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume * sfxLevel * GameSettings.SfxVolume);
            source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            source.panStereo = 0f;
            source.Play();
        }

        /// <summary>Dünyada bir noktadan gelen ses: kameradan uzaklaştıkça kısılır, sağa/sola verilir.</summary>
        public void PlaySfxAtPosition(AudioClip clip, Vector3 position, float volume = 1f, float pitchVariation = 0.08f)
        {
            if (clip == null) return;
            Camera cam = Camera.main;
            float attenuation = 1f;
            float pan = 0f;
            if (cam != null)
            {
                Vector2 offset = (Vector2)(position - cam.transform.position);
                float distance = offset.magnitude;
                attenuation = 1f - Mathf.InverseLerp(fullVolumeDistance, silentDistance, distance);
                pan = Mathf.Clamp(offset.x / 12f, -0.7f, 0.7f);
            }
            if (attenuation <= 0.01f) return;
            AudioSource source = NextVoice();
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume * attenuation * sfxLevel * GameSettings.SfxVolume);
            source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            source.panStereo = pan;
            source.Play();
        }

        private AudioSource NextVoice()
        {
            // Boş bir kaynak ara; yoksa en eskisini kullan.
            for (int i = 0; i < pool.Count; i++)
            {
                AudioSource candidate = pool[(nextVoice + i) % pool.Count];
                if (!candidate.isPlaying)
                {
                    nextVoice = (nextVoice + i + 1) % pool.Count;
                    return candidate;
                }
            }
            AudioSource oldest = pool[nextVoice];
            nextVoice = (nextVoice + 1) % pool.Count;
            return oldest;
        }

        // ---------------- Kısayollar (Instance yoksa sessizce hiçbir şey yapmaz) ----------------

        public static void PlaySfxAt(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (Instance != null) Instance.PlaySfxAtPosition(clip, position, volume);
        }

        public static void PlayUIClick()
        {
            if (Instance != null && Instance.library != null) Instance.PlaySfx(Instance.library.UIClick, 0.7f, 0.02f);
        }

        // ---------------- Oyun olayları ----------------

        private void OnItemCollected(ItemData item, int amount)
        {
            if (library != null) PlaySfx(library.Pickup, 0.6f);
        }

        private void OnItemUsed(ItemData item)
        {
            if (library != null) PlaySfx(library.UseItem, 0.7f);
        }

        private void OnBuildingChanged(BuildingData building, int level)
        {
            if (library != null && level > 0) PlaySfx(library.Build, 0.8f);
        }

        private void OnQuestCompleted(QuestData quest)
        {
            if (library != null) PlaySfx(library.QuestComplete, 0.8f, 0f);
        }

        private void OnArrived(string sceneName)
        {
            if (library != null) PlaySfx(library.Travel, 0.5f, 0f);
        }

        private void OnWaveChanged()
        {
            WaveDirector waves = WaveDirector.Instance;
            bool active = waves != null && waves.IsWaveActive;
            if (active && !lastWaveActive && library != null) PlaySfx(library.WaveHorn, 1f, 0f);
            lastWaveActive = active;
        }

        private void OnStateChanged(GameState oldState, GameState newState)
        {
            if (library == null) return;
            AudioClip clip = newState == GameState.GameOver ? library.GameOverStinger
                : newState == GameState.Victory ? library.VictoryStinger : null;
            if (clip != null)
            {
                stinger.clip = clip;
                stinger.volume = musicLevel * GameSettings.MusicVolume;
                stinger.Play();
            }
            else if (oldState == GameState.GameOver || oldState == GameState.Victory)
            {
                stinger.Stop();
            }
        }
    }
}
