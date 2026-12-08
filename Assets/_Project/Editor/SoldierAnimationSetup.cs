using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Eldoria.Units;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Eldoria.EditorTools
{
    /// <summary>
    /// Getting animated soldier models into the game.
    ///
    /// 1. Bellum Aethereum/Animation/Create Soldier Base Controller makes Assets/_Project/Animation/SoldierBase.controller:
    ///    Standing (default), Moving and Shooting, each a looping clip, switched by the Moving and Shooting bools that
    ///    <see cref="SoldierAnimation"/> sets. Its placeholder clips are empty but already carry the events (Footstep twice
    ///    a Moving loop, ShotFired at the start of a Shooting loop).
    /// 2. Put the model (FBX) in Assets/_Project/Models/Soldiers. Its clips get the same events on import if they have
    ///    none (named by their pose: Stand/Idle, Move/Walk/Run, Shoot/Fire), and are set to loop.
    /// 3. Select the model and use Create Override Controller: an Animator Override Controller of SoldierBase using the
    ///    model's clips, saved next to it.
    /// 4. Select the soldier prefab (Assets/_Project/Prefabs/Units) and the model together, then Replace Soldier Model:
    ///    the placeholder "Model" child is swapped for the animated model, with an Animator using that override controller.
    ///    The prefab's root (Soldier, collider, size) is kept, so the soldier template and its rules don't change.
    /// 5. Check Soldier Models lists which soldiers are animated and anything missing.
    ///
    /// Once a prefab has an Animator, Rebuild Unit Catalog no longer rebuilds it as a placeholder.
    /// </summary>
    public static class SoldierAnimationSetup
    {
        public const string Root = "Assets/_Project";
        public const string AnimationFolder = Root + "/Animation";
        public const string ControllerPath = AnimationFolder + "/SoldierBase.controller";
        public const string ModelsFolder = Root + "/Models/Soldiers";
        public const string ModelChild = "Model";

        /// <summary>The states, in order: the clip name for each pose.</summary>
        public static readonly SoldierPose[] Poses = { SoldierPose.Standing, SoldierPose.Moving, SoldierPose.Shooting };

        /// <summary>Words in a clip's name that say which pose it is.</summary>
        private static readonly Dictionary<SoldierPose, string[]> PoseWords = new Dictionary<SoldierPose, string[]>
        {
            { SoldierPose.Standing, new[] { "stand", "idle" } },
            { SoldierPose.Moving, new[] { "move", "moving", "walk", "run", "sprint" } },
            { SoldierPose.Shooting, new[] { "shoot", "fire", "firing", "attack" } },
        };

        /// <summary>The pose a clip is for, from its name (null if it doesn't say).</summary>
        public static SoldierPose? PoseOf(string clipName)
        {
            string n = (clipName ?? "").ToLowerInvariant();
            foreach (var pose in new[] { SoldierPose.Shooting, SoldierPose.Moving, SoldierPose.Standing })
                if (PoseWords[pose].Any(n.Contains)) return pose;
            return null;
        }

        /// <summary>The events a pose's loop carries, as (function, normalized time) pairs.</summary>
        public static IEnumerable<(string function, float time)> DefaultEvents(SoldierPose pose)
        {
            switch (pose)
            {
                case SoldierPose.Moving:
                    yield return (nameof(SoldierAnimationEvents.Footstep), 0f);
                    yield return (nameof(SoldierAnimationEvents.Footstep), 0.5f);
                    break;
                case SoldierPose.Shooting:
                    yield return (nameof(SoldierAnimationEvents.ShotFired), 0.05f);
                    break;
            }
        }

        // ------------------------------------------------------------------ Base controller

        [MenuItem("Bellum Aethereum/Animation/Create Soldier Base Controller")]
        public static void CreateBaseControllerMenu()
        {
            var c = EnsureBaseController();
            Selection.activeObject = c;
            EditorGUIUtility.PingObject(c);
        }

        /// <summary>Makes (or fixes up) SoldierBase.controller and its placeholder clips.</summary>
        public static AnimatorController EnsureBaseController()
        {
            EnsureFolder(AnimationFolder);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
                             ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            foreach (var kv in SoldierAnimation.Parameters)
                if (controller.parameters.All(p => p.name != kv.Key))
                    controller.AddParameter(kv.Key, kv.Value);

            var layer = controller.layers[0];
            var sm = layer.stateMachine;
            var states = new Dictionary<SoldierPose, AnimatorState>();
            foreach (var pose in Poses)
            {
                var clip = EnsurePlaceholderClip(pose);
                var state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == pose.ToString())
                            ?? sm.AddState(pose.ToString());
                if (state.motion == null) state.motion = clip;
                if (pose == SoldierPose.Moving)
                {
                    state.speedParameter = SoldierAnimation.MoveSpeedParameter;
                    state.speedParameterActive = true;
                }
                states[pose] = state;
            }
            sm.defaultState = states[SoldierPose.Standing];

            // Moving wins over Shooting, which wins over Standing (as SoldierAnimation sets them, only one is ever on).
            foreach (var from in Poses)
                foreach (var to in Poses)
                {
                    if (from == to) continue;
                    var st = states[from];
                    if (st.transitions.Any(t => t.destinationState == states[to])) continue;
                    var t = st.AddTransition(states[to]);
                    t.hasExitTime = false;
                    t.duration = 0.15f;
                    switch (to)
                    {
                        case SoldierPose.Moving:
                            t.AddCondition(AnimatorConditionMode.If, 0, SoldierAnimation.MovingParameter);
                            break;
                        case SoldierPose.Shooting:
                            t.AddCondition(AnimatorConditionMode.IfNot, 0, SoldierAnimation.MovingParameter);
                            t.AddCondition(AnimatorConditionMode.If, 0, SoldierAnimation.ShootingParameter);
                            break;
                        default:
                            t.AddCondition(AnimatorConditionMode.IfNot, 0, SoldierAnimation.MovingParameter);
                            t.AddCondition(AnimatorConditionMode.IfNot, 0, SoldierAnimation.ShootingParameter);
                            break;
                    }
                }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>An empty looping clip for the pose, carrying its events (the real clips replace it through an override controller).</summary>
        private static AnimationClip EnsurePlaceholderClip(SoldierPose pose)
        {
            string path = $"{AnimationFolder}/{pose}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip { name = pose.ToString(), frameRate = 30f };
                // One second long, so events have a length to sit in.
                clip.SetCurve("__placeholder", typeof(Transform), "m_LocalPosition.y", AnimationCurve.Constant(0f, 1f, 0f));
                AssetDatabase.CreateAsset(clip, path);
            }
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (!settings.loopTime)
            {
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
            }
            if (AnimationUtility.GetAnimationEvents(clip).Length == 0)
                AnimationUtility.SetAnimationEvents(clip, DefaultEvents(pose)
                    .Select(e => new AnimationEvent { functionName = e.function, time = e.time * clip.length }).ToArray());
            EditorUtility.SetDirty(clip);
            return clip;
        }

        // ------------------------------------------------------------------ Override controllers

        [MenuItem("Bellum Aethereum/Animation/Create Override Controller (select a model)")]
        public static void CreateOverrideMenu()
        {
            var model = Selection.activeObject as GameObject;
            string path = model != null ? AssetDatabase.GetAssetPath(model) : null;
            if (string.IsNullOrEmpty(path))
            {
                EditorUtility.DisplayDialog("Create Override Controller", "Select an animated model (FBX) in the Project window first.", "OK");
                return;
            }
            var oc = CreateOverrideController(path, out string report);
            Debug.Log(report);
            if (oc != null) { Selection.activeObject = oc; EditorGUIUtility.PingObject(oc); }
        }

        /// <summary>
        /// An Animator Override Controller of SoldierBase using the model's clips (matched by name: Stand/Idle, Move/Walk/Run,
        /// Shoot/Fire), saved next to the model as "&lt;model&gt; Animator.overrideController".
        /// </summary>
        public static AnimatorOverrideController CreateOverrideController(string modelPath, out string report)
        {
            var baseController = EnsureBaseController();
            var clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToList();
            var log = new StringBuilder($"Override controller for {Path.GetFileName(modelPath)}:\n");
            string ocPath = $"{Path.GetDirectoryName(modelPath).Replace('\\', '/')}/{Path.GetFileNameWithoutExtension(modelPath)} Animator.overrideController";
            var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(ocPath);
            if (oc == null)
            {
                oc = new AnimatorOverrideController(baseController);
                AssetDatabase.CreateAsset(oc, ocPath);
            }
            oc.runtimeAnimatorController = baseController;
            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            oc.GetOverrides(overrides);
            for (int i = 0; i < overrides.Count; i++)
            {
                var original = overrides[i].Key;
                if (!System.Enum.TryParse(original.name, out SoldierPose pose)) continue;
                var clip = clips.FirstOrDefault(c => PoseOf(c.name) == pose);
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(original, clip);
                log.AppendLine(clip != null ? $"  {pose}: {clip.name}" : $"  {pose}: no clip found (name one Stand/Idle, Move/Walk or Shoot/Fire)");
            }
            oc.ApplyOverrides(overrides);
            EditorUtility.SetDirty(oc);
            AssetDatabase.SaveAssets();
            report = log.ToString();
            return oc;
        }

        // ------------------------------------------------------------------ Swapping a soldier's model

        [MenuItem("Bellum Aethereum/Animation/Replace Soldier Model (select prefab + model)")]
        public static void ReplaceModelMenu()
        {
            var picked = Selection.objects.OfType<GameObject>().ToList();
            var prefab = picked.FirstOrDefault(g => g.GetComponent<Soldier>() != null);
            var model = picked.FirstOrDefault(g => g != prefab);
            if (prefab == null || model == null)
            {
                EditorUtility.DisplayDialog("Replace Soldier Model",
                    "Select two things in the Project window: the soldier prefab (Assets/_Project/Prefabs/Units) and the animated model.", "OK");
                return;
            }
            string modelPath = AssetDatabase.GetAssetPath(model);
            var oc = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                         $"{Path.GetDirectoryName(modelPath).Replace('\\', '/')}/{Path.GetFileNameWithoutExtension(modelPath)} Animator.overrideController")
                     ?? CreateOverrideController(modelPath, out _);
            Debug.Log(ReplaceModel(AssetDatabase.GetAssetPath(prefab), model, oc));
        }

        /// <summary>
        /// Swaps the soldier prefab's placeholder "Model" child for <paramref name="model"/>, with an Animator using
        /// <paramref name="controller"/>. Weapon "Emitter" points under the old model are lost: put them on the new model's
        /// hands (by the same names) if needed. Returns a line for the log.
        /// </summary>
        public static string ReplaceModel(string prefabPath, GameObject model, RuntimeAnimatorController controller)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var old = root.transform.Find(ModelChild);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var instance = PrefabUtility.IsPartOfPrefabAsset(model) || PrefabUtility.GetPrefabAssetType(model) != PrefabAssetType.NotAPrefab
                    ? (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform)
                    : Object.Instantiate(model, root.transform);
                instance.name = ModelChild;
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                var animator = instance.GetComponentInChildren<Animator>() ?? instance.AddComponent<Animator>();
                if (controller != null) animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                if (animator.GetComponent<SoldierAnimationEvents>() == null) animator.gameObject.AddComponent<SoldierAnimationEvents>();
                Eldoria.Terrain.TerrainLayers.SetLayerRecursively(root, Eldoria.Terrain.TerrainLayers.Soldier);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return $"{Path.GetFileNameWithoutExtension(prefabPath)} now uses {model.name}" +
                       (controller != null ? $" with {controller.name}." : " (no Animator Controller yet).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// Saves a placeholder model built by the catalog, unless the prefab already has an animated model (an Animator),
        /// which is kept as it is. Doesn't destroy <paramref name="root"/>; the caller does.
        /// </summary>
        public static GameObject SavePlaceholder(GameObject root, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && existing.GetComponentInChildren<Animator>(true) != null)
            {
                var built = root.GetComponent<CapsuleCollider>();
                var kept = existing.GetComponent<CapsuleCollider>();
                if (built != null && kept != null && !Mathf.Approximately(built.height, kept.height))
                    Debug.LogWarning($"{Path.GetFileNameWithoutExtension(path)} has an animated model, so it wasn't rebuilt; its collider is " +
                                     $"{kept.height:0.##} m tall but the soldier is now {built.height:0.##} m.");
                return existing;
            }
            return PrefabUtility.SaveAsPrefabAsset(root, path);
        }

        // ------------------------------------------------------------------ Checking

        [MenuItem("Bellum Aethereum/Animation/Check Soldier Models")]
        public static void CheckMenu() => Debug.Log(Check());

        /// <summary>Which soldier prefabs are animated, and what each animated one is missing.</summary>
        public static string Check()
        {
            var sb = new StringBuilder();
            int animated = 0, placeholders = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "/Prefabs/Units" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (prefab == null || prefab.GetComponent<Soldier>() == null) continue;
                var animator = prefab.GetComponentInChildren<Animator>(true);
                if (animator == null) { placeholders++; continue; }
                animated++;
                var problems = Problems(animator).ToList();
                sb.AppendLine(problems.Count == 0 ? $"  {prefab.name}: OK" : $"  {prefab.name}: {string.Join("; ", problems)}");
            }
            return $"Soldier models: {animated} animated, {placeholders} placeholders.\n{sb}";
        }

        /// <summary>What an animated model's Animator lacks for the game to drive it.</summary>
        public static IEnumerable<string> Problems(Animator animator)
        {
            var controller = animator.runtimeAnimatorController;
            if (controller == null) { yield return "no Animator Controller"; yield break; }
            var baseController = controller is AnimatorOverrideController o ? o.runtimeAnimatorController as AnimatorController : controller as AnimatorController;
            if (baseController != null)
                foreach (var kv in SoldierAnimation.Parameters)
                    if (!baseController.parameters.Any(p => p.name == kv.Key && p.type == kv.Value))
                        yield return $"no {kv.Value} parameter \"{kv.Key}\"";
            if (controller is AnimatorOverrideController oc)
            {
                var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                oc.GetOverrides(overrides);
                foreach (var kv in overrides)
                    if (kv.Value == null && System.Enum.TryParse(kv.Key.name, out SoldierPose _))
                        yield return $"no {kv.Key.name} clip";
            }
            if (animator.applyRootMotion) yield return "root motion is on (the game moves soldiers itself)";
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }

    /// <summary>
    /// Models dropped into Assets/_Project/Models/Soldiers: no root motion is baked in by the importer settings we touch,
    /// clips named for a pose loop, and get the default animation events (Footstep, ShotFired) if they have none.
    /// </summary>
    public class SoldierModelImporter : AssetPostprocessor
    {
        private void OnPreprocessAnimation()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(SoldierAnimationSetup.ModelsFolder + "/")) return;
            if (!(assetImporter is ModelImporter importer)) return;
            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            bool changed = false;
            foreach (var clip in clips)
            {
                var pose = SoldierAnimationSetup.PoseOf(clip.name);
                if (pose == null) continue;
                if (!clip.loopTime) { clip.loopTime = true; changed = true; }
                if (clip.events == null || clip.events.Length == 0)
                {
                    var events = SoldierAnimationSetup.DefaultEvents(pose.Value)
                        .Select(e => new AnimationEvent { functionName = e.function, time = e.time }).ToArray();
                    if (events.Length > 0) { clip.events = events; changed = true; }
                }
            }
            if (changed) importer.clipAnimations = clips;
        }
    }
}
