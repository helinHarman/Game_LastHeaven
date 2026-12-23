using System.Collections.Generic;
using UnityEngine;

namespace LastHaven.Audio
{
    /// <summary>
    /// Oyunun bütün müzik ve ses dosyalarının listesi. AudioManager buradan çalar.
    /// Bir sesi değiştirmek için ilgili alana yeni dosyayı sürükle; kod değişmez.
    /// GEÇİCİ: Şu anki sesler bilgisayarda üretilmiş yer tutucular (Audio/Music, Audio/SFX, Audio/Ambience).
    ///
    /// Dosya: ScriptableObjects/Audio/SoundLibrary.asset ("Create Phase 10 Content" aracı doldurur).
    /// </summary>
    [CreateAssetMenu(menuName = "LAST HAVEN/Sound Library", fileName = "SoundLibrary")]
    public class SoundLibrary : ScriptableObject
    {
        [Header("Müzik (döngü)")]
        [field: SerializeField] public AudioClip MenuMusic { get; private set; }
        [field: SerializeField] public AudioClip SettlementMusic { get; private set; }
        [field: SerializeField] public AudioClip CityMusic { get; private set; }
        [field: SerializeField] public AudioClip ForestMusic { get; private set; }
        [field: SerializeField] public AudioClip CombatMusic { get; private set; }
        [field: SerializeField] public AudioClip FinalMusic { get; private set; }
        [field: SerializeField] public AudioClip VictoryStinger { get; private set; }
        [field: SerializeField] public AudioClip GameOverStinger { get; private set; }

        [Header("Ortam (döngü)")]
        [field: SerializeField] public AudioClip WindAmbience { get; private set; }
        [field: SerializeField] public AudioClip ForestAmbience { get; private set; }
        [field: SerializeField] public AudioClip CityAmbience { get; private set; }
        [field: SerializeField] public AudioClip CampfireLoop { get; private set; }

        [Header("Zombi")]
        [field: SerializeField] public List<AudioClip> ZombieGrowls { get; private set; } = new List<AudioClip>();
        [field: SerializeField] public AudioClip ZombieAttack { get; private set; }
        [field: SerializeField] public AudioClip ZombieHurt { get; private set; }
        [field: SerializeField] public AudioClip ZombieDeath { get; private set; }

        [Header("Oyuncu ve savaş")]
        [field: SerializeField] public AudioClip Hit { get; private set; }
        [field: SerializeField] public AudioClip WallHit { get; private set; }
        [field: SerializeField] public AudioClip PlayerHurt { get; private set; }
        [field: SerializeField] public AudioClip PlayerDeath { get; private set; }
        [field: SerializeField] public List<AudioClip> Footsteps { get; private set; } = new List<AudioClip>();

        [Header("Etkileşim ve arayüz")]
        [field: SerializeField] public AudioClip Pickup { get; private set; }
        [field: SerializeField] public AudioClip UseItem { get; private set; }
        [field: SerializeField] public AudioClip UIClick { get; private set; }
        [field: SerializeField] public AudioClip QuestComplete { get; private set; }
        [field: SerializeField] public AudioClip LevelUp { get; private set; }
        [field: SerializeField] public AudioClip Build { get; private set; }
        [field: SerializeField] public AudioClip WaveHorn { get; private set; }
        [field: SerializeField] public AudioClip Travel { get; private set; }

        public static AudioClip Pick(List<AudioClip> list)
        {
            if (list == null || list.Count == 0) return null;
            return list[Random.Range(0, list.Count)];
        }
    }
}
