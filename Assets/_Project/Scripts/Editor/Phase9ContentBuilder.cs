using System.Collections.Generic;
using System.IO;
using LastHaven.Combat;
using LastHaven.Core;
using LastHaven.Defense;
using LastHaven.Dialogue;
using LastHaven.Items;
using LastHaven.NPC;
using LastHaven.Quests;
using LastHaven.SaveSystem;
using LastHaven.Settlement;
using LastHaven.UI;
using LastHaven.Weapons;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Phase 9 içeriğini kurar:
    /// - ScriptableObjects/Database/GameDatabase (kayıt sistemi için bütün eşya/silah/görev listesi).
    /// - Görev 10 "Son Savunma" (büyük sürü) + Tamirci konuşması; Görev 9 bitince başlar.
    /// - _Systems prefab'ına SaveManager, PauseMenuUI (ESC menüsü) ve EndScreenUI (Game Over / Zafer).
    /// - MainMenu sahnesi: kamera, _Systems, EventSystem ve ana menü; Build listesinde EN BAŞA alınır.
    /// Var olan dosyaları bozmaz; tekrar çalıştırmak güvenlidir.
    /// Kullanım: LAST HAVEN > Create Phase 9 Content (Play modunda DEĞİLKEN)
    /// </summary>
    public static class Phase9ContentBuilder
    {
        private const string Root = "Assets/_Project";
        private const string QuestFolder = Root + "/ScriptableObjects/Quests";
        private const string DialogueFolder = Root + "/ScriptableObjects/Dialogues";
        private const string DatabaseFolder = Root + "/ScriptableObjects/Database";
        private const string DatabasePath = DatabaseFolder + "/GameDatabase.asset";
        private const string SystemsPrefabPath = Root + "/Prefabs/Systems/_Systems.prefab";
        private const string MechanicPrefabPath = Root + "/Prefabs/NPC/NPC_Mechanic.prefab";
        private const string MainMenuScenePath = Root + "/Scenes/MainMenu.unity";
        private const string FinalQuestPath = QuestFolder + "/Quest_10_FinalDefense.asset";

        private static readonly List<string> Created = new List<string>();

        [MenuItem("LAST HAVEN/Create Phase 9 Content")]
        private static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play modundan çık.", "Tamam");
                return;
            }
            if (TMP_Settings.defaultFontAsset == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "TextMeshPro dosyaları eksik: Window > TextMeshPro > Import TMP Essential Resources", "Tamam");
                return;
            }
            QuestData q9 = AssetDatabase.LoadAssetAtPath<QuestData>(QuestFolder + "/Quest_09_TownUnderAttack.asset");
            if (q9 == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Quest_09 bulunamadı. Önce 'Create Phase 8 Content' çalıştır.", "Tamam");
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SystemsPrefabPath) == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "_Systems prefab'ı bulunamadı: " + SystemsPrefabPath, "Tamam");
                return;
            }
            // Açık sahnede kaydedilmemiş değişiklik varsa sor (MainMenu sahnesine geçeceğiz).
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Created.Clear();
            EnsureFolder(QuestFolder);
            EnsureFolder(DialogueFolder);
            EnsureFolder(DatabaseFolder);

            // ---- Görev 10: Son Savunma ----
            QuestData q10 = GetOrCreate<QuestData>(FinalQuestPath, so =>
            {
                P(so, "QuestId").stringValue = WaveDirector.FinalQuestId;
                P(so, "Title").stringValue = "Son Savunma";
                P(so, "Description").stringValue = "Büyük bir zombi sürüsü kasabaya geliyor. Duvarları onar, mermi ve yiyecek biriktir. Gece geldiğinde kasabayı koru.";
                P(so, "Chapter").intValue = 5;
                P(so, "IsMainQuest").boolValue = true;
                P(so, "TurnInNpcId").stringValue = "";
                P(so, "XpReward").intValue = 500;
                P(so, "GoldReward").intValue = 200;
                P(so, "NextQuest").objectReferenceValue = null;
                P(so, "StartNextAutomatically").boolValue = false;
                SerializedProperty list = P(so, "Objectives");
                list.arraySize = 1;
                SerializedProperty e = list.GetArrayElementAtIndex(0);
                e.FindPropertyRelative("type").enumValueIndex = (int)QuestObjectiveType.Signal;
                e.FindPropertyRelative("description").stringValue = "Gece gelen büyük sürüyü püskürt";
                e.FindPropertyRelative("item").objectReferenceValue = null;
                e.FindPropertyRelative("enemy").objectReferenceValue = null;
                e.FindPropertyRelative("targetId").stringValue = WaveDirector.FinalDefendedSignal;
                e.FindPropertyRelative("requiredAmount").intValue = 1;
                e.FindPropertyRelative("consumeOnTurnIn").boolValue = false;
                P(so, "ItemRewards").arraySize = 0;
            });
            LinkQuest(q9, q10);

            DialogueData finalTalk = GetOrCreate<DialogueData>(DialogueFolder + "/DLG_Mechanic_Final.asset", so =>
            {
                string[,] lines =
                {
                    { "", "Gözcüler kötü haber getirdi. Şimdiye kadar gördüğümüz en büyük sürü bu tarafa geliyor." },
                    { "", "Bu gece gelecekler. Yirmiden fazla, hızlılar da aralarında." },
                    { "", "Duvarları onar, Atölye'den ne alabiliyorsan al, mermini doldur. Kaçacak yerimiz yok." },
                    { "Sen", "Burası bizim evimiz. Kimse onu elimizden alamayacak." }
                };
                SerializedProperty lineList = P(so, "Lines");
                lineList.arraySize = lines.GetLength(0);
                for (int i = 0; i < lines.GetLength(0); i++)
                {
                    lineList.GetArrayElementAtIndex(i).FindPropertyRelative("speaker").stringValue = lines[i, 0];
                    lineList.GetArrayElementAtIndex(i).FindPropertyRelative("text").stringValue = lines[i, 1];
                }
                P(so, "Choices").arraySize = 0;
            });
            AddMechanicRule(q10, finalTalk);

            // ---- Kayıt veritabanı ----
            GameDatabase database = RefreshDatabase(false);

            // ---- _Systems ----
            SetupSystemsPrefab(database);

            AssetDatabase.SaveAssets();

            // ---- Ana menü sahnesi ve Build listesi ----
            SetupMainMenuScene();
            AddMainMenuToBuild();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string message = Created.Count > 0
                ? "Oluşturulanlar / güncellenenler:\n- " + string.Join("\n- ", Created)
                : "Her şey zaten vardı, hiçbir dosya değişmedi.";
            Debug.Log("[Phase9ContentBuilder] " + message.Replace("\n", " "));
            EditorUtility.DisplayDialog("LAST HAVEN", message, "Tamam");
        }

        // ---------------- Veritabanı ----------------

        [MenuItem("LAST HAVEN/Dev/Kayıt Veritabanını Yenile")]
        private static void RefreshDatabaseMenu()
        {
            Created.Clear();
            EnsureFolder(DatabaseFolder);
            GameDatabase database = RefreshDatabase(true);
            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("LAST HAVEN",
                $"GameDatabase yenilendi: {database.Items.Count} eşya, {database.Weapons.Count} silah, {database.Quests.Count} görev.", "Tamam");
        }

        internal static GameDatabase RefreshDatabase(bool quiet)
        {
            GameDatabase database = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (database == null)
            {
                database = ScriptableObject.CreateInstance<GameDatabase>();
                AssetDatabase.CreateAsset(database, DatabasePath);
                Created.Add("ScriptableObjects/Database/GameDatabase");
            }
            SerializedObject so = new SerializedObject(database);
            int items = Fill<ItemData>(P(so, "Items"));
            int weapons = Fill<WeaponData>(P(so, "Weapons"));
            int quests = Fill<QuestData>(P(so, "Quests"));
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(database);
            if (!quiet) Created.Add($"GameDatabase: {items} eşya, {weapons} silah, {quests} görev");
            return database;
        }

        private static int Fill<T>(SerializedProperty list) where T : Object
        {
            List<T> found = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { Root }))
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null && !found.Contains(asset)) found.Add(asset);
            }
            found.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            list.arraySize = found.Count;
            for (int i = 0; i < found.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = found[i];
            return found.Count;
        }

        // ---------------- _Systems ----------------

        private static void SetupSystemsPrefab(GameDatabase database)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(SystemsPrefabPath);
            try
            {
                bool changed = false;
                SaveManager saves = contents.GetComponent<SaveManager>();
                if (saves == null)
                {
                    saves = contents.AddComponent<SaveManager>();
                    Created.Add("_Systems: SaveManager eklendi");
                    changed = true;
                }
                SerializedObject so = new SerializedObject(saves);
                SerializedProperty db = so.FindProperty("database");
                if (db.objectReferenceValue != database)
                {
                    db.objectReferenceValue = database;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
                if (contents.GetComponent<PauseMenuUI>() == null)
                {
                    contents.AddComponent<PauseMenuUI>();
                    Created.Add("_Systems: PauseMenuUI (ESC menüsü) eklendi");
                    changed = true;
                }
                if (contents.GetComponent<EndScreenUI>() == null)
                {
                    contents.AddComponent<EndScreenUI>();
                    Created.Add("_Systems: EndScreenUI (Game Over / Zafer) eklendi");
                    changed = true;
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(contents, SystemsPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ---------------- Ana menü sahnesi ----------------

        private static void SetupMainMenuScene()
        {
            string returnPath = SceneManager.GetActiveScene().path;
            Scene menu;
            bool createdScene = false;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath) != null)
            {
                menu = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            }
            else
            {
                menu = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                createdScene = true;
            }

            bool changed = createdScene;
            Camera camera = Object.FindAnyObjectByType<Camera>();
            if (camera == null)
            {
                GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                cameraObject.tag = "MainCamera";
                cameraObject.transform.position = new Vector3(0f, 0f, -10f);
                camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true;
                changed = true;
            }
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.06f, 0.06f, 1f);

            if (Object.FindAnyObjectByType<PersistentSystems>() == null)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SystemsPrefabPath);
                PrefabUtility.InstantiatePrefab(prefab, menu);
                Created.Add("MainMenu sahnesi: _Systems eklendi");
                changed = true;
            }
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                changed = true;
            }
            if (Object.FindAnyObjectByType<MainMenuUI>() == null)
            {
                new GameObject("MainMenu").AddComponent<MainMenuUI>();
                Created.Add("MainMenu sahnesi: ana menü (MainMenuUI) eklendi");
                changed = true;
            }

            if (changed || camera != null)
            {
                EditorSceneManager.MarkSceneDirty(menu);
                EditorSceneManager.SaveScene(menu, MainMenuScenePath);
                if (createdScene) Created.Add("Scenes/MainMenu oluşturuldu");
            }

            if (!string.IsNullOrEmpty(returnPath) && returnPath != MainMenuScenePath)
            {
                EditorSceneManager.OpenScene(returnPath, OpenSceneMode.Single);
            }
        }

        private static void AddMainMenuToBuild()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Count > 0 && scenes[0].path == MainMenuScenePath && scenes[0].enabled) return;
            scenes.RemoveAll(s => s.path == MainMenuScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(MainMenuScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            Created.Add("Build listesi: MainMenu en başa alındı (oyun ana menüyle açılır)");
        }

        // ---------------- Görev yardımcıları ----------------

        private static void LinkQuest(QuestData from, QuestData to)
        {
            SerializedObject so = new SerializedObject(from);
            SerializedProperty next = P(so, "NextQuest");
            if (next.objectReferenceValue != null) return;
            next.objectReferenceValue = to;
            P(so, "StartNextAutomatically").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(from);
            Created.Add($"{from.name} > Next Quest = {to.name}");
        }

        private static void AddMechanicRule(QuestData quest, DialogueData dialogue)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(MechanicPrefabPath) == null) return;
            GameObject contents = PrefabUtility.LoadPrefabContents(MechanicPrefabPath);
            try
            {
                NPCController npc = contents.GetComponent<NPCController>();
                if (npc == null) return;
                SerializedObject so = new SerializedObject(npc);
                SerializedProperty rules = so.FindProperty("dialogueRules");
                for (int i = 0; i < rules.arraySize; i++)
                {
                    if (rules.GetArrayElementAtIndex(i).FindPropertyRelative("quest").objectReferenceValue == quest) return;
                }
                rules.InsertArrayElementAtIndex(0);
                SerializedProperty e = rules.GetArrayElementAtIndex(0);
                e.FindPropertyRelative("quest").objectReferenceValue = quest;
                e.FindPropertyRelative("state").enumValueIndex = (int)QuestState.Active;
                e.FindPropertyRelative("dialogue").objectReferenceValue = dialogue;
                e.FindPropertyRelative("showMarker").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, MechanicPrefabPath);
                Created.Add("NPC_Mechanic: Görev 10 konuşması eklendi");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // ---------------- Test kısayolları ----------------

        [MenuItem("LAST HAVEN/Dev/Kayıt Dosyasını Sil")]
        private static void DevDeleteSave()
        {
            string path = Path.Combine(Application.persistentDataPath, SaveManager.DefaultFileName);
            if (!File.Exists(path))
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Kayıt dosyası yok.", "Tamam");
                return;
            }
            if (!EditorUtility.DisplayDialog("LAST HAVEN", "Kayıt dosyası silinsin mi?\n" + path, "Sil", "Vazgeç")) return;
            File.Delete(path);
            Debug.Log("[Phase9ContentBuilder] Kayıt dosyası silindi: " + path);
        }

        [MenuItem("LAST HAVEN/Dev/Kayıt Klasörünü Aç")]
        private static void DevOpenSaveFolder()
        {
            EditorUtility.RevealInFinder(Application.persistentDataPath);
        }

        [MenuItem("LAST HAVEN/Dev/Oyuncuyu Öldür - Game Over Testi (Play Mode)")]
        private static void DevKillPlayer()
        {
            GameObject player = Application.isPlaying ? GameObject.FindWithTag("Player") : null;
            Health health = player != null ? player.GetComponent<Health>() : null;
            if (health == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play'e bas (oyuncunun olduğu bir sahnede).", "Tamam");
                return;
            }
            health.TakeDamage(DamageInfo.Simple(99999f));
            Debug.Log("[Phase9ContentBuilder] TEST: Oyuncu öldürüldü.");
        }

        [MenuItem("LAST HAVEN/Dev/Son Savunmayı Şimdi Başlat (Play Mode)")]
        private static void DevFinalDefense()
        {
            if (!Application.isPlaying || QuestManager.Instance == null || SettlementManager.Instance == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Play'e bas (SandBox sahnesinde).", "Tamam");
                return;
            }
            QuestData q10 = AssetDatabase.LoadAssetAtPath<QuestData>(FinalQuestPath);
            if (q10 == null)
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Quest_10 yok. Önce 'Create Phase 9 Content' çalıştır.", "Tamam");
                return;
            }
            QuestManager.Instance.StartQuest(q10);
            if (GameSession.Instance != null) GameSession.Instance.SetInt(WaveDirector.RaidDayKey, -1);
            if (SettlementManager.Instance.IsNight)
            {
                if (WaveDirector.Instance != null) WaveDirector.Instance.StartWave();
            }
            else
            {
                SettlementManager.Instance.SkipToNight();
            }
            Debug.Log("[Phase9ContentBuilder] TEST: Son Savunma başlatıldı, gece geliyor.");
        }

        // ---------------- Genel yardımcılar ----------------

        private static T GetOrCreate<T>(string path, System.Action<SerializedObject> fill) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            if (fill != null)
            {
                SerializedObject so = new SerializedObject(asset);
                fill(so);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(asset);
            Created.Add(Path.GetFileNameWithoutExtension(path));
            return asset;
        }

        private static SerializedProperty P(SerializedObject so, string propertyName)
        {
            SerializedProperty property = so.FindProperty($"<{propertyName}>k__BackingField");
            if (property == null) Debug.LogError($"[Phase9ContentBuilder] Alan bulunamadı: {propertyName}", so.targetObject);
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
