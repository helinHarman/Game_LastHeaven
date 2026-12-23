using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. Bir klasördeki sprite karelerinden animasyon klipleri ve
    /// Animator Controller'ı otomatik üretir. Placeholder ve gerçek görseller için aynı araç kullanılır.
    ///
    /// Kullanım: Project penceresinde karakterin sprite klasörünü seç (ör. Sprites/Placeholders/Characters/Player)
    /// ve üst menüden LAST HAVEN > Build Character Animator From Selected Folder.
    ///
    /// Dosya adı kuralı: {isim}_{animasyon}_{yön}_{kare}  ör. player_walk_down_0
    ///   animasyon: idle, walk, run, attack, hurt, death   yön: down, up, side (side = sağa bakan)
    ///   attack/hurt/death yoksa o durumlar oluşturulmaz. Bir yön eksikse "down" kullanılır.
    /// Çıktı: Assets/_Project/Animations/{KlasörAdı}/ içine klipler + {KlasörAdı}.controller
    /// Tekrar çalıştırılırsa mevcut dosyaları günceller (Inspector bağlantıları kopmaz).
    /// Phase 3 değişikliği: Attack, Hurt, Death durumları ve Attack/Hurt/IsDead parametreleri eklendi.
    /// </summary>
    public static class CharacterAnimatorBuilder
    {
        private const string AnimationsRoot = "Assets/_Project/Animations";
        private static readonly string[] Directions = { "down", "up", "side" };
        private static readonly Dictionary<string, Vector2> DirectionPositions = new Dictionary<string, Vector2>
        {
            { "down", new Vector2(0f, -1f) },
            { "up", new Vector2(0f, 1f) },
            { "side", new Vector2(1f, 0f) }
        };
        private static readonly Dictionary<string, float> FramesPerSecond = new Dictionary<string, float>
        {
            { "idle", 4f }, { "walk", 8f }, { "run", 12f }, { "attack", 14f }, { "hurt", 10f }, { "death", 8f }
        };
        private static readonly string[] AllAnimations = { "idle", "walk", "run", "attack", "hurt", "death" };
        private static readonly string[] LoopingAnimations = { "idle", "walk", "run" };

        [MenuItem("LAST HAVEN/Build Character Animator From Selected Folder")]
        private static void BuildFromSelection()
        {
            string folder = Selection.activeObject != null ? AssetDatabase.GetAssetPath(Selection.activeObject) : null;
            if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder))
            {
                EditorUtility.DisplayDialog("LAST HAVEN", "Önce Project penceresinde karakterin sprite KLASÖRÜNÜ seç.", "Tamam");
                return;
            }

            Build(folder);
        }

        public static void Build(string spriteFolder)
        {
            string characterName = Path.GetFileName(spriteFolder);
            Dictionary<string, List<(int index, Sprite sprite)>> frames = CollectFrames(spriteFolder);

            if (!frames.Keys.Any(k => k.StartsWith("idle_")) || !frames.Keys.Any(k => k.StartsWith("walk_")))
            {
                EditorUtility.DisplayDialog("LAST HAVEN",
                    "Klasörde idle ve walk kareleri bulunamadı.\nDosya adları şöyle olmalı: isim_walk_down_0", "Tamam");
                return;
            }

            string outputFolder = EnsureFolder(AnimationsRoot, characterName);

            var clips = new Dictionary<string, AnimationClip>();
            foreach (string anim in AllAnimations)
            {
                foreach (string dir in Directions)
                {
                    string key = anim + "_" + dir;
                    if (!frames.TryGetValue(key, out var list)) continue;
                    float fps = FramesPerSecond.TryGetValue(anim, out float f) ? f : 8f;
                    string clipPath = $"{outputFolder}/{characterName}_{anim}_{dir}.anim";
                    bool loop = LoopingAnimations.Contains(anim);
                    clips[key] = CreateOrUpdateClip(clipPath, list.OrderBy(x => x.index).Select(x => x.sprite).ToList(), fps, loop);
                }
            }

            string controllerPath = $"{outputFolder}/{characterName}.controller";
            BuildController(controllerPath, clips);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[CharacterAnimatorBuilder] '{characterName}' için {clips.Count} klip ve controller hazır: {controllerPath}");
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        }

        private static Dictionary<string, List<(int, Sprite)>> CollectFrames(string folder)
        {
            var result = new Dictionary<string, List<(int, Sprite)>>();
            foreach (string guid in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (Sprite sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())
                {
                    string[] parts = sprite.name.ToLowerInvariant().Split('_');
                    if (parts.Length < 4) continue;
                    if (!int.TryParse(parts[parts.Length - 1], out int index)) continue;
                    string dir = parts[parts.Length - 2];
                    string anim = parts[parts.Length - 3];
                    if (!DirectionPositions.ContainsKey(dir)) continue;

                    string key = anim + "_" + dir;
                    if (!result.TryGetValue(key, out var list))
                    {
                        list = new List<(int, Sprite)>();
                        result[key] = list;
                    }
                    list.Add((index, sprite));
                }
            }
            return result;
        }

        private static AnimationClip CreateOrUpdateClip(string path, List<Sprite> sprites, float fps, bool loop)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.frameRate = fps;
            var keys = new ObjectReferenceKeyframe[sprites.Count + 1];
            for (int i = 0; i < sprites.Count; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = sprites[i] };
            }
            // Son kare tam süresince görünsün diye sona bir anahtar daha.
            keys[sprites.Count] = new ObjectReferenceKeyframe { time = sprites.Count / fps, value = sprites[sprites.Count - 1] };

            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void BuildController(string path, Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            // Temizle: parametreler, durumlar ve eski blend tree'ler.
            foreach (AnimatorControllerParameter p in controller.parameters)
            {
                controller.RemoveParameter(p);
            }
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (AnimatorStateTransition anyTransition in machine.anyStateTransitions)
            {
                machine.RemoveAnyStateTransition(anyTransition);
            }
            foreach (ChildAnimatorState child in machine.states)
            {
                machine.RemoveState(child.state);
            }
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (sub is BlendTree) Object.DestroyImmediate(sub, true);
            }

            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveY", AnimatorControllerParameterType.Float);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);

            AnimatorState idle = CreateDirectionalState(controller, "Idle", "idle", clips, null, 1f);
            AnimatorState walk = CreateDirectionalState(controller, "Walk", "walk", clips, null, 1f);
            // Koşma kareleri yoksa yürüme klipleri hızlandırılarak kullanılır.
            bool hasRun = clips.Keys.Any(k => k.StartsWith("run_"));
            AnimatorState run = CreateDirectionalState(controller, "Run", hasRun ? "run" : "walk", clips, "walk", hasRun ? 1f : 1.5f);

            machine.defaultState = idle;

            AddTransition(idle, walk, AnimatorConditionMode.Greater, 0.5f);
            AddTransition(idle, run, AnimatorConditionMode.Greater, 1.5f);
            AddTransition(walk, idle, AnimatorConditionMode.Less, 0.5f);
            AddTransition(walk, run, AnimatorConditionMode.Greater, 1.5f);
            AddTransition(run, walk, AnimatorConditionMode.Less, 1.5f);
            AddTransition(run, idle, AnimatorConditionMode.Less, 0.5f);

            // Tek seferlik animasyonlar: her durumdan girilebilir (Any State).
            if (clips.Keys.Any(k => k.StartsWith("death_")))
            {
                AnimatorState death = CreateDirectionalState(controller, "Death", "death", clips, null, 1f);
                AnimatorStateTransition toDeath = machine.AddAnyStateTransition(death);
                ConfigureInstant(toDeath);
                toDeath.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");
            }
            if (clips.Keys.Any(k => k.StartsWith("hurt_")))
            {
                AnimatorState hurt = CreateDirectionalState(controller, "Hurt", "hurt", clips, null, 1f);
                AddOneShot(machine, hurt, idle, "Hurt");
            }
            if (clips.Keys.Any(k => k.StartsWith("attack_")))
            {
                AnimatorState attack = CreateDirectionalState(controller, "Attack", "attack", clips, null, 1f);
                AddOneShot(machine, attack, idle, "Attack");
            }

            EditorUtility.SetDirty(controller);
        }

        private static AnimatorState CreateDirectionalState(AnimatorController controller, string stateName, string anim,
            Dictionary<string, AnimationClip> clips, string fallbackAnim, float speed)
        {
            AnimatorState state = controller.CreateBlendTreeInController(stateName, out BlendTree tree, 0);
            tree.name = stateName;
            tree.blendType = BlendTreeType.SimpleDirectional2D;
            tree.blendParameter = "MoveX";
            tree.blendParameterY = "MoveY";
            state.speed = speed;

            foreach (string dir in Directions)
            {
                AnimationClip clip = null;
                if (!clips.TryGetValue(anim + "_" + dir, out clip) && fallbackAnim != null)
                {
                    clips.TryGetValue(fallbackAnim + "_" + dir, out clip);
                }
                if (clip == null) clips.TryGetValue(anim + "_down", out clip);
                if (clip != null) tree.AddChild(clip, DirectionPositions[dir]);
            }
            return state;
        }

        /// <summary>Any State'ten trigger ile girilen, bitince Idle'a dönen durum.</summary>
        private static void AddOneShot(AnimatorStateMachine machine, AnimatorState state, AnimatorState idle, string trigger)
        {
            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            ConfigureInstant(enter);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");

            AnimatorStateTransition exit = state.AddTransition(idle);
            exit.hasExitTime = true;
            exit.exitTime = 1f;
            exit.duration = 0f;
        }

        private static void ConfigureInstant(AnimatorStateTransition transition)
        {
            transition.hasExitTime = false;
            transition.duration = 0f;
            transition.canTransitionToSelf = false;
        }

        private static void AddTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float threshold)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0f;
            transition.AddCondition(mode, threshold, "Speed");
        }

        private static string EnsureFolder(string parent, string name)
        {
            string path = parent + "/" + name;
            if (!AssetDatabase.IsValidFolder(path))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
            return path;
        }
    }
}
