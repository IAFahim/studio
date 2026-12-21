using System;
using SA;
using SA.IK;
using SA.Motion.Legs;
using SA.Reactions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Studio.AnimationLab.Editor
{
    public static class StudioTargetBuilder
    {
        const string SettingsPath = "Assets/Samples/Studio Animation/Studio Target Settings.asset";

        public static void Configure(RigAuthoring rig)
        {
            if (rig == null)
                throw new ArgumentNullException(nameof(rig));

            var scene = rig.gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded || rig.transform.parent != null)
                throw new ArgumentException("Place the hero at the root of the open character SubScene before configuring IK.", nameof(rig));
            if (rig.GetComponent<IKAuthoring>() != null || rig.GetComponent<LegIKAuthoring>() != null || rig.GetComponent<StudioContactSurfaces>() != null)
                throw new ArgumentException("Configure IK once on a fresh Animation Lab hero.", nameof(rig));

            var settings = LoadOrCreateSettings();
            var target = CreateTarget(scene, "Studio IK Target", settings.TargetPosition);
            var pole = CreateTarget(scene, "Studio Right Elbow Pole", settings.ElbowPolePosition);

            rig.Engine = Engine.Cpu;
            var ik = rig.gameObject.AddComponent<IKAuthoring>();
            ik.HeadTarget = target;
            ik.HeadWeight = 0f;
            ik.HeadAngle = settings.HeadAngle;
            ik.ReachTargets.Clear();
            ik.ReachTargets.Add(new LimbTarget { Limb = Limb.RightArm, Target = target, Pole = pole, Weight = 0f });

            var legs = rig.gameObject.AddComponent<LegIKAuthoring>();
            legs.StartEnabled = false;
            legs.Preset = LegPreset.Contact;
            legs.Ground = StudioContactSurfaces.GroundMask;
            rig.gameObject.AddComponent<StudioContactSurfaces>().Settings = settings;
            EditorSceneManager.MarkSceneDirty(scene);
        }

        public static StudioTargetSettings LoadOrCreateSettings()
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(SettingsPath);
            if (asset is StudioTargetSettings settings)
                return settings;
            if (asset != null)
                throw new InvalidOperationException($"Expected Studio Target Settings at {SettingsPath}.");

            var created = ScriptableObject.CreateInstance<StudioTargetSettings>();
            AssetDatabase.CreateAsset(created, SettingsPath);
            return created;
        }

        static Transform CreateTarget(Scene scene, string name, Vector3 worldPosition)
        {
            var target = new GameObject(name);
            SceneManager.MoveGameObjectToScene(target, scene);
            target.transform.position = worldPosition;
            return target.transform;
        }
    }
}
