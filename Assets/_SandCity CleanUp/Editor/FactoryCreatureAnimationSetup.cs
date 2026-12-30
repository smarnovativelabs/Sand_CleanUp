using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CanEmAll.Editor
{
    public static class FactoryCreatureAnimationSetup
    {
        const string Root = "Assets/_Can Em All/";

        public static void Configure(GameObject model, string name)
        {
            string path = Root + "Art/Creatures/" + name + "_Creature.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            var imports = importer.clipAnimations;
            if (imports.Length == 0) imports = importer.defaultClipAnimations;
            foreach (var clip in imports)
            {
                clip.loopTime = true;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
            }
            importer.clipAnimations = imports;
            importer.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__")).ToArray();
            var walk = clips.Single(c => c.name.EndsWith("|Walk", StringComparison.Ordinal));
            var run = clips.Single(c => c.name.EndsWith("|Fast Run", StringComparison.Ordinal));
            string controllerPath = Root + "Art/" + name + "_Locomotion.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var machine = controller.layers[0].stateMachine;
            foreach (var state in machine.states) machine.RemoveState(state.state);
            foreach (var oldTree in AssetDatabase.LoadAllAssetsAtPath(controllerPath).OfType<BlendTree>())
                UnityEngine.Object.DestroyImmediate(oldTree, true);
            controller.parameters = new[] { new AnimatorControllerParameter { name = "Speed", type = AnimatorControllerParameterType.Float } };
            var tree = new BlendTree { name = "Walk Run", blendType = BlendTreeType.Simple1D, blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(tree, controller);
            // Runtime cadence follows actual velocity, including a full stop.
            tree.children = new[] {
                new ChildMotion { motion = walk, threshold = 1, timeScale = 1 },
                new ChildMotion { motion = run, threshold = 2, timeScale = 1 }
            };
            var locomotion = machine.AddState("Locomotion");
            locomotion.motion = tree;
            machine.defaultState = locomotion;
            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            EditorUtility.SetDirty(controller);
        }

        // Median backward foot speed during the lowest 35% of the stride, in world units.
        // Sample a clone so calibration cannot leave the saved prefab in an animated pose.
        static float MeasureFootSpeed(FactoryCreature source, AnimationClip clip)
        {
            var clone = UnityEngine.Object.Instantiate(source.gameObject);
            try
            {
                var creature = clone.GetComponent<FactoryCreature>();
                creature.visual.GetComponent<Animator>().enabled = false;
                var foot = creature.visual.GetComponentsInChildren<Transform>().Single(t => t.name == "Foot.L");
                const int samples = 210;
                var points = new Vector3[samples + 1];
                for (int i = 0; i <= samples; i++)
                {
                    clip.SampleAnimation(creature.visual.gameObject, clip.length * i / samples);
                    points[i] = clone.transform.InverseTransformPoint(foot.position);
                }
                float low = points.Min(p => p.y), high = points.Max(p => p.y);
                var speeds = new System.Collections.Generic.List<float>();
                for (int i = 1; i <= samples; i++)
                {
                    float speed = -(points[i].z - points[i - 1].z) / (clip.length / samples);
                    if (points[i].y < low + (high - low) * .35f && speed > .01f) speeds.Add(speed);
                }
                if (speeds.Count == 0) throw new InvalidOperationException("No stance samples for " + clip.name);
                speeds.Sort();
                return speeds[speeds.Count / 2];
            }
            finally { UnityEngine.Object.DestroyImmediate(clone); }
        }
        [MenuItem("Can Em All/Update creature animations")]
        public static string UpdatePrefabs()
        {
            foreach (string name in new[] { "Orange", "Blue", "Pink", "Red", "Creepy" })
            {
                string path = Root + "Prefabs/Can Em All/" + name + "Creature.prefab";
                var prefab = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var creature = prefab.GetComponent<FactoryCreature>();
                    Configure(creature.visual.gameObject, name);
                    var clips = creature.visual.GetComponent<Animator>().runtimeAnimatorController.animationClips;
                    creature.walkAnimationSpeed = MeasureFootSpeed(creature, clips.Single(c => c.name.EndsWith("|Walk")));
                    creature.runAnimationSpeed = MeasureFootSpeed(creature, clips.Single(c => c.name.EndsWith("|Fast Run")));
                    // Keep the authored walk close to its natural cadence; scale travel to its stride.
                    creature.walkSpeed = creature.walkAnimationSpeed * 1.25f;
                    creature.GetComponent<UnityEngine.AI.NavMeshAgent>().speed = creature.walkSpeed;
                    PrefabUtility.SaveAsPrefabAsset(prefab, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
            }
            AssetDatabase.SaveAssets();
            return "Updated all five creatures with their own Walk and Fast Run clips.";
        }
    }
}
