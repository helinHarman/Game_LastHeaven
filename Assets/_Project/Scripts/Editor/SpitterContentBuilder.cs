using System.Collections.Generic;
using LastHaven.Combat;
using LastHaven.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Tükürücü zombinin Unity tarafını kurar:
    /// - Animations/ZombieSpitter: sprite'lardan animasyonlar ve controller.
    /// - Prefabs/Projectiles/Acid: Bullet prefab'ının kopyası; oyuncuya, engellere ve duvarlara çarpar.
    /// - ScriptableObjects/Enemies/Enemy_ZombieSpitter: bütün sayısal ayarlar.
    /// - Prefabs/Enemies/Zombie_Spitter: Zombie_Normal'in varyantı (Zombie_Fast gibi).
    /// - Ölü Şehir ve Orman: Hızlı Zombi çıkan alanlara 1 Tükürücü eklenir.
    /// Var olan dosyaların ayarlarını ezmez; tekrar çalıştırmak güvenlidir.
    /// Kullanım: LAST HAVEN > Create Spitter Zombie (Play modunda DEĞİLKEN)
    /// </summary>
    public static class SpitterContentBuilder
    {
        private const string Root = "Assets/_Project";
        private const string SpriteFolder = Root + "/Sprites/Placeholders/Characters/ZombieSpitter";
        private const string IdleSpritePath = SpriteFolder + "/zombie_spitter_idle_down_0.png";
        private const string AcidSpritePath = Root + "/Sprites/Placeholders/FX/fx_acid.png";
        private const string ControllerPath = Root + "/Animations/ZombieSpitter/ZombieSpitter.controller";
        private const string BulletPath = Root + "/Prefabs/Projectiles/Bullet.prefab";
        private const string AcidPath = Root + "/Prefabs/Projectiles/Acid.prefab";
        private const string DataPath = Root + "/ScriptableObjects/Enemies/Enemy_ZombieSpitter.asset";
        private const string NormalPrefabPath = Root + "/Prefabs/Enemies/Zombie_Normal.prefab";
        private const string FastPrefabPath = Root + "/Prefabs/Enemies/Zombie_Fast.prefab";
        private const string SpitterPrefabPath = Root + "/Prefabs/Enemies/Zombie_Spitter.prefab";
        private static readonly string[] ScenePaths = { Root + "/Scenes/DeadCity.unity", Root + "/Scenes/Forest.unity" };

        private static readonly Color AcidGreen = new Color(0.62f, 0.9f, 0.2f, 1f);
        private static readonly List<string> Report = new List<string>();

        [MenuItem("LAST HAVEN/Create Spitter Zombie")]
        private static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play modundan çık.", "Tamam");
                return;
            }
            foreach (string path in new[] { IdleSpritePath, AcidSpritePath, BulletPath, NormalPrefabPath, FastPrefabPath })
            {
                if (AssetDatabase.LoadMainAssetAtPath(path) != null) continue;
                EditorUtility.DisplayDialog("LAST HAVEN", "Gerekli dosya bulunamadı:\n" + path, "Tamam");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Report.Clear();
            if (AssetDatabase.LoadMainAssetAtPath(ControllerPath) == null)
            {
                CharacterAnimatorBuilder.Build(SpriteFolder);
                Report.Add("Animations/ZombieSpitter");
            }
            Projectile acid = CreateAcid();
            EnemyData data = CreateData(acid);
            ZombieController spitter = CreatePrefab(data);
            foreach (string scenePath in ScenePaths) AddToSpawners(scenePath, spitter);

            AssetDatabase.SaveAssets();
            Selection.activeObject = data;
            string message = Report.Count > 0
                ? "Oluşturulanlar / güncellenenler:\n- " + string.Join("\n- ", Report)
                : "Her şey zaten vardı, hiçbir dosya değişmedi.";
            Debug.Log("[SpitterContentBuilder] " + message.Replace("\n", " "));
            EditorUtility.DisplayDialog("LAST HAVEN", message, "Tamam");
        }

        [MenuItem("LAST HAVEN/Dev/Tükürücü Doğur (Play Mode)")]
        private static void SpawnForTest()
        {
            GameObject player = Application.isPlaying ? GameObject.FindWithTag("Player") : null;
            ZombieController prefab = AssetDatabase.LoadAssetAtPath<ZombieController>(SpitterPrefabPath);
            if (player == null || prefab == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce 'Create Spitter Zombie' aracını çalıştır, sonra Play modunda oyuncunun olduğu bir haritada dene.", "Tamam");
                return;
            }
            Vector2 point = (Vector2)player.transform.position + Vector2.right * 5f;
            AI.PathfindingGrid grid = AI.PathfindingGrid.Instance;
            if (grid != null && grid.TryGetFreePointNear(point, 4, out Vector2 free)) point = free;
            Object.Instantiate(prefab, point, Quaternion.identity);
        }

        private static Projectile CreateAcid()
        {
            Projectile existing = AssetDatabase.LoadAssetAtPath<Projectile>(AcidPath);
            if (existing != null) return existing;

            AssetDatabase.CopyAsset(BulletPath, AcidPath);
            GameObject contents = PrefabUtility.LoadPrefabContents(AcidPath);
            try
            {
                contents.name = "Acid";
                contents.transform.position = Vector3.zero;
                contents.GetComponent<SpriteRenderer>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>(AcidSpritePath);

                SerializedObject so = new SerializedObject(contents.GetComponent<Projectile>());
                so.FindProperty("hitMask").intValue = LayerMask.GetMask("Player", "Obstacle", "Building");
                so.FindProperty("impactParticles").intValue = 8;
                so.FindProperty("impactColor").colorValue = AcidGreen;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, AcidPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
            Report.Add("Prefabs/Projectiles/Acid");
            return AssetDatabase.LoadAssetAtPath<Projectile>(AcidPath);
        }

        private static EnemyData CreateData(Projectile acid)
        {
            EnemyData data = AssetDatabase.LoadAssetAtPath<EnemyData>(DataPath);
            if (data != null) return data;

            data = ScriptableObject.CreateInstance<EnemyData>();
            SerializedObject so = new SerializedObject(data);
            Field(so, "DisplayName").stringValue = "Tükürücü";
            Field(so, "MaxHealth").floatValue = 45f;
            Field(so, "PatrolSpeed").floatValue = 1f;
            Field(so, "ChaseSpeed").floatValue = 2.4f;
            Field(so, "DetectionRange").floatValue = 8f;
            Field(so, "LoseSightRange").floatValue = 13f;
            Field(so, "DetectDelay").floatValue = 0.4f;
            Field(so, "MemoryDuration").floatValue = 4f;
            Field(so, "AttackDamage").floatValue = 8f;
            Field(so, "AttackCooldown").floatValue = 2f;
            Field(so, "AttackWindup").floatValue = 0.3f;
            Field(so, "AttackKnockback").floatValue = 1.5f;
            Field(so, "SpitPrefab").objectReferenceValue = acid;
            Field(so, "FleeHealthRatio").floatValue = 0.35f;
            Field(so, "XpReward").intValue = 35;
            Field(so, "GoldReward").intValue = 10;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(data, DataPath);
            Report.Add("ScriptableObjects/Enemies/Enemy_ZombieSpitter");
            return data;
        }

        private static ZombieController CreatePrefab(EnemyData data)
        {
            ZombieController existing = AssetDatabase.LoadAssetAtPath<ZombieController>(SpitterPrefabPath);
            if (existing != null) return existing;

            // Zombie_Normal'in sahne kopyasını kaydetmek otomatik olarak bir "prefab varyantı" oluşturur.
            GameObject normal = AssetDatabase.LoadAssetAtPath<GameObject>(NormalPrefabPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(normal);
            try
            {
                instance.name = "Zombie_Spitter";
                instance.transform.position = Vector3.zero;
                SetReference(instance.GetComponent<ZombieController>(), "data", data);
                SetReference(instance.GetComponentInChildren<Animator>(), "m_Controller",
                             AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath));
                SetReference(instance.GetComponentInChildren<SpriteRenderer>(), "m_Sprite",
                             AssetDatabase.LoadAssetAtPath<Sprite>(IdleSpritePath));
                PrefabUtility.SaveAsPrefabAsset(instance, SpitterPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
            Report.Add("Prefabs/Enemies/Zombie_Spitter");
            return AssetDatabase.LoadAssetAtPath<ZombieController>(SpitterPrefabPath);
        }

        /// <summary>Hızlı Zombi çıkan her EnemySpawner'a 1 Tükürücü ekler ve sahneyi kaydeder.</summary>
        private static void AddToSpawners(string scenePath, ZombieController spitter)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
            {
                Report.Add("UYARI: Sahne bulunamadı: " + scenePath);
                return;
            }

            ZombieController fast = AssetDatabase.LoadAssetAtPath<ZombieController>(FastPrefabPath);
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool wasOpen = scene.isLoaded;
            if (!wasOpen) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

            int added = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (EnemySpawner spawner in root.GetComponentsInChildren<EnemySpawner>(true))
                {
                    SerializedObject so = new SerializedObject(spawner);
                    SerializedProperty entries = so.FindProperty("entries");
                    if (!HasPrefab(entries, fast) || HasPrefab(entries, spitter)) continue;

                    entries.arraySize++;
                    SerializedProperty entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
                    entry.FindPropertyRelative("prefab").objectReferenceValue = spitter;
                    entry.FindPropertyRelative("count").intValue = 1;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    added++;
                }
            }

            if (added > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Report.Add($"{scene.name}: {added} zombi alanına Tükürücü eklendi");
            }
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }

        private static bool HasPrefab(SerializedProperty entries, ZombieController prefab)
        {
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("prefab").objectReferenceValue == prefab) return true;
            }
            return false;
        }

        private static void SetReference(Component component, string property, Object value)
        {
            SerializedObject so = new SerializedObject(component);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SerializedProperty Field(SerializedObject so, string name) =>
            so.FindProperty($"<{name}>k__BackingField");
    }
}
