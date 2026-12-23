using System.Collections.Generic;
using System.IO;
using LastHaven.Audio;
using LastHaven.Defense;
using LastHaven.Effects;
using LastHaven.Weapons;
using LastHaven.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Phase 10 (ses ve cilalama) içeriğini kurar:
    /// - ScriptableObjects/Audio/SoundLibrary: Audio/Music, Audio/Ambience, Audio/SFX içindeki sesleri bağlar.
    /// - Müzik ve ortam seslerini "Streaming" yükler (bellek dostu), efektleri "Decompress On Load".
    /// - Silahlara ses (boş olanlara): tabanca, av tüfeği, yakın dövüş savuruşu, şarjör, boş tetik.
    /// - _Systems: AudioManager ve EffectsManager.
    /// - Zombi prefab'ları: ZombieVoice + DamageFeedback. Player: PlayerAudio + DamageFeedback. Duvar: DamageFeedback.
    /// - Campfire prefab'ı: titreyen ateş ışığı (Light 2D) ve çıtırtı sesi (FireEffects).
    /// Var olan ayarları bozmaz; tekrar çalıştırmak güvenlidir.
    /// Kullanım: LAST HAVEN > Create Phase 10 Content (Play modunda DEĞİLKEN)
    /// </summary>
    public static class Phase10ContentBuilder
    {
        private const string Root = "Assets/_Project";
        private const string AudioRoot = Root + "/Audio";
        private const string LibraryFolder = Root + "/ScriptableObjects/Audio";
        private const string LibraryPath = LibraryFolder + "/SoundLibrary.asset";
        private const string SystemsPrefabPath = Root + "/Prefabs/Systems/_Systems.prefab";
        private const string PlayerPrefabPath = Root + "/Prefabs/Characters/Player.prefab";
        private const string ZombieNormalPath = Root + "/Prefabs/Enemies/Zombie_Normal.prefab";
        private const string ZombieFastPath = Root + "/Prefabs/Enemies/Zombie_Fast.prefab";
        private const string WallPrefabPath = Root + "/Prefabs/Buildings/BuildSlot_Wall.prefab";
        private const string CampfirePrefabPath = Root + "/Prefabs/Environment/Campfire.prefab";

        private static readonly List<string> Created = new List<string>();

        [MenuItem("LAST HAVEN/Dev/Dalgadaki Zombileri Öldür (Play Mode)")]
        private static void KillWaveZombies()
        {
            if (!Application.isPlaying || WaveDirector.Instance == null || !WaveDirector.Instance.IsWaveActive)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Play modunda, kasabada ve bir dalga sürerken çalışır.", "Tamam");
                return;
            }
            WaveDirector.Instance.DebugKillRemaining();
        }

        [MenuItem("LAST HAVEN/Create Phase 10 Content")]
        private static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play modundan çık.", "Tamam");
                return;
            }
            if (Clip("SFX/sfx_pistol") == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Ses dosyaları bulunamadı (Assets/_Project/Audio/SFX). Dosyaların kopyalandığından emin ol.", "Tamam");
                return;
            }

            Created.Clear();
            EnsureFolder(LibraryFolder);
            SetImportSettings();
            SoundLibrary library = BuildLibrary();
            AssignWeaponSounds();
            SetupSystems(library);
            SetupZombie(ZombieNormalPath, 1f);
            SetupZombie(ZombieFastPath, 1.25f);
            SetupPlayer();
            SetupWall();
            SetupCampfire();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string message = Created.Count > 0
                ? "Oluşturulanlar / güncellenenler:\n- " + string.Join("\n- ", Created)
                : "Her şey zaten vardı, hiçbir dosya değişmedi.";
            Debug.Log("[Phase10ContentBuilder] " + message.Replace("\n", " "));
            EditorUtility.DisplayDialog("LAST HAVEN", message, "Tamam");
        }

        // ---------------- Sesler ----------------

        private static AudioClip Clip(string relative) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioRoot}/{relative}.wav");

        private static void SetImportSettings()
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;
                bool longClip = path.Contains("/Music/") || path.Contains("/Ambience/");
                AudioClipLoadType wanted = longClip ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                if (settings.loadType == wanted) continue;
                settings.loadType = wanted;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
                changed++;
            }
            if (changed > 0) Created.Add($"{changed} ses dosyasının yükleme ayarı düzenlendi");
        }

        private static SoundLibrary BuildLibrary()
        {
            SoundLibrary library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<SoundLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
                Created.Add("ScriptableObjects/Audio/SoundLibrary");
            }
            SerializedObject so = new SerializedObject(library);
            int filled = 0;
            filled += Set(so, "MenuMusic", "Music/music_menu");
            filled += Set(so, "SettlementMusic", "Music/music_settlement");
            filled += Set(so, "CityMusic", "Music/music_city");
            filled += Set(so, "ForestMusic", "Music/music_forest");
            filled += Set(so, "CombatMusic", "Music/music_combat");
            filled += Set(so, "FinalMusic", "Music/music_final");
            filled += Set(so, "VictoryStinger", "Music/stinger_victory");
            filled += Set(so, "GameOverStinger", "Music/stinger_gameover");
            filled += Set(so, "WindAmbience", "Ambience/amb_wind");
            filled += Set(so, "ForestAmbience", "Ambience/amb_forest");
            filled += Set(so, "CityAmbience", "Ambience/amb_city");
            filled += Set(so, "CampfireLoop", "Ambience/amb_campfire");
            filled += SetList(so, "ZombieGrowls", "SFX/sfx_zombie_growl1", "SFX/sfx_zombie_growl2", "SFX/sfx_zombie_growl3");
            filled += Set(so, "ZombieAttack", "SFX/sfx_zombie_attack");
            filled += Set(so, "ZombieHurt", "SFX/sfx_zombie_hurt");
            filled += Set(so, "ZombieDeath", "SFX/sfx_zombie_death");
            filled += Set(so, "Hit", "SFX/sfx_hit");
            filled += Set(so, "WallHit", "SFX/sfx_wall_hit");
            filled += Set(so, "PlayerHurt", "SFX/sfx_player_hurt");
            filled += Set(so, "PlayerDeath", "SFX/sfx_player_death");
            filled += SetList(so, "Footsteps", "SFX/sfx_footstep1", "SFX/sfx_footstep2");
            filled += Set(so, "Pickup", "SFX/sfx_pickup");
            filled += Set(so, "UseItem", "SFX/sfx_use");
            filled += Set(so, "UIClick", "SFX/sfx_ui_click");
            filled += Set(so, "QuestComplete", "SFX/sfx_quest_complete");
            filled += Set(so, "LevelUp", "SFX/sfx_level_up");
            filled += Set(so, "Build", "SFX/sfx_build");
            filled += Set(so, "WaveHorn", "SFX/sfx_wave_horn");
            filled += Set(so, "Travel", "SFX/sfx_travel");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);
            if (filled > 0) Created.Add($"SoundLibrary: {filled} ses bağlandı");
            return library;
        }

        /// <summary>Alan boşsa doldurur (Helin'in koyduğu sesi ezmez).</summary>
        private static int Set(SerializedObject so, string field, string clipPath)
        {
            SerializedProperty p = P(so, field);
            if (p == null || p.objectReferenceValue != null) return 0;
            AudioClip clip = Clip(clipPath);
            if (clip == null) return 0;
            p.objectReferenceValue = clip;
            return 1;
        }

        private static int SetList(SerializedObject so, string field, params string[] clipPaths)
        {
            SerializedProperty p = P(so, field);
            if (p == null || p.arraySize > 0) return 0;
            int count = 0;
            foreach (string path in clipPaths)
            {
                AudioClip clip = Clip(path);
                if (clip == null) continue;
                p.arraySize++;
                p.GetArrayElementAtIndex(p.arraySize - 1).objectReferenceValue = clip;
                count++;
            }
            return count;
        }

        private static void AssignWeaponSounds()
        {
            AudioClip pistol = Clip("SFX/sfx_pistol"), rifle = Clip("SFX/sfx_rifle"), swing = Clip("SFX/sfx_swing");
            AudioClip reload = Clip("SFX/sfx_reload"), empty = Clip("SFX/sfx_empty");
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponData", new[] { Root }))
            {
                WeaponData weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(guid));
                if (weapon == null) continue;
                SerializedObject so = new SerializedObject(weapon);
                bool changed = false;
                if (P(so, "AttackSound").objectReferenceValue == null)
                {
                    P(so, "AttackSound").objectReferenceValue = weapon.IsRanged ? (weapon.Damage >= 50f ? rifle : pistol) : swing;
                    changed = true;
                }
                if (weapon.IsRanged && P(so, "ReloadSound").objectReferenceValue == null)
                {
                    P(so, "ReloadSound").objectReferenceValue = reload;
                    changed = true;
                }
                if (weapon.IsRanged && P(so, "EmptySound").objectReferenceValue == null)
                {
                    P(so, "EmptySound").objectReferenceValue = empty;
                    changed = true;
                }
                if (!changed) continue;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(weapon);
                Created.Add($"{weapon.name}: sesler bağlandı");
            }
        }

        // ---------------- Prefab'lar ----------------

        private static void SetupSystems(SoundLibrary library)
        {
            EditPrefab(SystemsPrefabPath, contents =>
            {
                bool changed = false;
                AudioManager audio = contents.GetComponent<AudioManager>();
                if (audio == null)
                {
                    audio = contents.AddComponent<AudioManager>();
                    Created.Add("_Systems: AudioManager eklendi");
                    changed = true;
                }
                SerializedObject so = new SerializedObject(audio);
                if (so.FindProperty("library").objectReferenceValue != library)
                {
                    so.FindProperty("library").objectReferenceValue = library;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
                if (contents.GetComponent<EffectsManager>() == null)
                {
                    contents.AddComponent<EffectsManager>();
                    Created.Add("_Systems: EffectsManager eklendi");
                    changed = true;
                }
                return changed;
            });
        }

        private static void SetupZombie(string path, float pitch)
        {
            EditPrefab(path, contents =>
            {
                bool changed = false;
                if (contents.GetComponent<ZombieVoice>() == null)
                {
                    ZombieVoice voice = contents.AddComponent<ZombieVoice>();
                    SerializedObject so = new SerializedObject(voice);
                    so.FindProperty("pitch").floatValue = pitch;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
                if (contents.GetComponent<DamageFeedback>() == null)
                {
                    contents.AddComponent<DamageFeedback>(); // Varsayılanlar zombi için: kan, sayı, vuruş sesi.
                    changed = true;
                }
                if (changed) Created.Add($"{Path.GetFileNameWithoutExtension(path)}: sesler ve vuruş efektleri");
                return changed;
            });
        }

        private static void SetupPlayer()
        {
            EditPrefab(PlayerPrefabPath, contents =>
            {
                bool changed = false;
                if (contents.GetComponent<PlayerAudio>() == null)
                {
                    contents.AddComponent<PlayerAudio>();
                    changed = true;
                }
                if (contents.GetComponent<DamageFeedback>() == null)
                {
                    DamageFeedback feedback = contents.AddComponent<DamageFeedback>();
                    SerializedObject so = new SerializedObject(feedback);
                    so.FindProperty("showDamageNumbers").boolValue = false;
                    so.FindProperty("hitSound").enumValueIndex = (int)DamageFeedback.HitSound.None; // PlayerAudio çalar.
                    so.FindProperty("cameraShake").floatValue = 0.12f;
                    so.FindProperty("hurtVignette").boolValue = true;
                    so.FindProperty("hitParticles").intValue = 4;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
                if (changed) Created.Add("Player: ayak sesleri, hasar sesi, kamera sarsıntısı ve ekran kızarması");
                return changed;
            });
        }

        private static void SetupWall()
        {
            EditPrefab(WallPrefabPath, contents =>
            {
                if (contents.GetComponent<DamageFeedback>() != null) return false;
                DamageFeedback feedback = contents.AddComponent<DamageFeedback>();
                SerializedObject so = new SerializedObject(feedback);
                so.FindProperty("showDamageNumbers").boolValue = false;
                so.FindProperty("hitSound").enumValueIndex = (int)DamageFeedback.HitSound.Structure;
                so.FindProperty("burstColor").colorValue = new Color(0.45f, 0.33f, 0.2f, 1f);
                so.FindProperty("flashColor").colorValue = new Color(1f, 0.7f, 0.6f, 1f);
                so.FindProperty("hitParticles").intValue = 4;
                so.FindProperty("deathParticles").intValue = 24;
                so.FindProperty("effectHeight").floatValue = 0.4f;
                so.ApplyModifiedPropertiesWithoutUndo();
                Created.Add("BuildSlot_Wall: vuruş sesi ve kıymık efekti");
                return true;
            });
        }

        private static void SetupCampfire()
        {
            EditPrefab(CampfirePrefabPath, contents =>
            {
                Campfire campfire = contents.GetComponent<Campfire>();
                if (campfire == null || contents.GetComponent<FireEffects>() != null) return false;

                Light2D light = contents.GetComponentInChildren<Light2D>(true);
                if (light == null)
                {
                    GameObject lightObject = new GameObject("FireLight");
                    lightObject.transform.SetParent(contents.transform, false);
                    lightObject.transform.localPosition = new Vector3(0f, 0.4f, 0f);
                    light = lightObject.AddComponent<Light2D>();
                    light.lightType = Light2D.LightType.Point;
                    light.color = new Color(1f, 0.62f, 0.28f, 1f);
                    light.intensity = 1.3f;
                    light.pointLightInnerRadius = 0.5f;
                    light.pointLightOuterRadius = 5f;
                    TargetAllSortingLayers(light);
                }

                SerializedObject campfireSo = new SerializedObject(campfire);
                SerializedProperty fireLight = campfireSo.FindProperty("fireLight");
                if (fireLight != null && fireLight.objectReferenceValue == null)
                {
                    fireLight.objectReferenceValue = light;
                    campfireSo.ApplyModifiedPropertiesWithoutUndo();
                }
                light.enabled = false; // Campfire, ateş yanınca açar.

                FireEffects effects = contents.AddComponent<FireEffects>();
                SerializedObject so = new SerializedObject(effects);
                so.FindProperty("fireLight").objectReferenceValue = light;
                so.ApplyModifiedPropertiesWithoutUndo();
                Created.Add("Campfire: titreyen ateş ışığı ve çıtırtı sesi");
                return true;
            });
        }

        /// <summary>Işık bütün sıralama katmanlarını aydınlatsın (yoksa zemin/karakterler ışık almaz).</summary>
        private static void TargetAllSortingLayers(Light2D light)
        {
            SerializedObject so = new SerializedObject(light);
            SerializedProperty layers = so.FindProperty("m_ApplyToSortingLayers");
            if (layers == null) return;
            SortingLayer[] all = SortingLayer.layers;
            layers.arraySize = all.Length;
            for (int i = 0; i < all.Length; i++) layers.GetArrayElementAtIndex(i).intValue = all[i].id;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------- Yardımcılar ----------------

        private static void EditPrefab(string path, System.Func<GameObject, bool> edit)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                Created.Add("UYARI: Prefab bulunamadı: " + path);
                return;
            }
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (edit(contents)) PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static SerializedProperty P(SerializedObject so, string propertyName)
        {
            SerializedProperty property = so.FindProperty($"<{propertyName}>k__BackingField");
            if (property == null) Debug.LogError($"[Phase10ContentBuilder] Alan bulunamadı: {propertyName}", so.targetObject);
            return property;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
