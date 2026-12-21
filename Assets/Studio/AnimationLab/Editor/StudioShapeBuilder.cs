using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SA;
using SA.Animation;
using SA.Animation.Content;
using SA.Editor;
using SA.Motion.Numerics;
using SA.Shape.Unity;
using SA.Shape.Unity.Editor;
using UnityEditor;
using UnityEngine;
using MotionQuaternion = SA.Motion.Numerics.Quaternion;
using Pose = SA.Motion.Numerics.Pose;
using Quaternion = UnityEngine.Quaternion;

namespace Studio.AnimationLab.Editor
{
    public static class StudioShapeBuilder
    {
        public static void Configure(RigAuthoring rig, string folder, AnimationClip idle, AnimationClip walk, AnimationClip run)
        {
            if (rig == null)
                throw new ArgumentNullException(nameof(rig));
            if (rig.transform.parent != null)
                throw new ArgumentException("The Shape rig must be unparented.", nameof(rig));
            if (idle == null || walk == null || run == null || idle == walk || idle == run || walk == run)
                throw new ArgumentException("Shape needs three distinct clips in idle, walk, run order.");
            folder = folder?.TrimEnd('/');
            if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder))
                throw new ArgumentException("Shape needs an existing asset folder.", nameof(folder));

            var animator = rig.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
                throw new ArgumentException("The Shape rig needs a valid humanoid Avatar.", nameof(rig));

            var family = rig.GetComponent<SharedFamilyAuthoring>();
            var addedFamily = family == null;
            if (addedFamily)
                family = rig.gameObject.AddComponent<SharedFamilyAuthoring>();
            var previousClips = family.Clips;
            family.Clips = new List<AnimationClip> { idle, walk, run };

            var shape = rig.GetComponent<ShapeAuthoring>();
            ShapeDefinitionAsset definition;
            try
            {
                definition = LoadOrCreateDefinition(rig, family, animator, folder, shape != null ? shape.Definition : null);
            }
            catch
            {
                if (addedFamily)
                    UnityEngine.Object.DestroyImmediate(family);
                else
                    family.Clips = previousClips;
                throw;
            }

            rig.Engine = Engine.Cpu;
            rig.InPlace = true;
            family.Rig = rig;
            family.Bones = SharedBones.Entities;
            family.Autoplay = idle;
            family.ExtractRootMotion = true;
            family.BakeFootContacts = false;
            if (shape == null)
                shape = rig.gameObject.AddComponent<ShapeAuthoring>();
            shape.Family = family;
            shape.Definition = definition;
            shape.ApplyRootMotion = false;
            shape.LivePhysical = false;
            EditorUtility.SetDirty(rig);
            EditorUtility.SetDirty(family);
            EditorUtility.SetDirty(shape);
        }

        static ShapeDefinitionAsset LoadOrCreateDefinition(RigAuthoring rig, SharedFamilyAuthoring family,
            Animator animator, string folder, ShapeDefinitionAsset assigned)
        {
            if (!ShapeRigContext.Describe(rig, family, out var boneNames, out var calibration, out var target, out var error))
                throw new InvalidOperationException($"Shape rig '{rig.name}' has no valid skeleton context. {error}");
            if (!ShapeRigContext.Describe(rig, null, out var playbackBones, out _, out _, out error))
                throw new InvalidOperationException($"Shape rig '{rig.name}' has no valid base playback skeleton. {error}");
            if (!boneNames.SequenceEqual(playbackBones))
                throw new InvalidOperationException($"Shape rig '{rig.name}' has different bone layouts for the selected family clips and its playback library.");

            var transformsByName = rig.GetComponentsInChildren<Transform>(true).ToLookup(bone => bone.name);
            var bones = boneNames.Select(name => transformsByName[name].Single()).ToArray();
            var parents = bones.Select(bone => Array.IndexOf(bones, bone.parent)).ToArray();
            for (int i = 1; i < bones.Length; i++)
            {
                var position = calibration[i].Position;
                var rotation = calibration[i].Rotation;
                bones[i].SetLocalPositionAndRotation(new Vector3(position.X, position.Y, position.Z),
                    new Quaternion(rotation.X, rotation.Y, rotation.Z, rotation.W));
            }

            var definitionPath = folder + "/Shape Definition.asset";
            var definition = assigned != null ? assigned : LoadExisting<ShapeDefinitionAsset>(definitionPath);
            var sourcePath = folder + "/Shape Definition.sashape";
            var source = definition != null ? definition.Source : LoadExisting<TextAsset>(sourcePath);
            if (definition != null && source == null)
                throw new InvalidOperationException($"Assign a .sashape source to '{definition.name}'.");

            var bytes = source != null ? source.bytes : Encoding.UTF8.GetBytes(BuildDefinition(animator, bones, parents, calibration, target));
            var offsets = calibration.Select(pose => pose.Position).ToArray();
            var result = ShapeFile.Parse(bytes, boneNames, ShapeBaker.MeshMorphNames(rig), target, offsets, out var parsed);
            if (result != AnimationError.None || parsed == null)
                throw new InvalidOperationException($"Shape definition for '{rig.name}' failed validation ({result}). Check the source target and bone layout.");
            if (!parsed.Channels.Any(channel => channel.Id == StudioShape.LegLengthChannel)
                || !parsed.Channels.Any(channel => channel.Id == StudioShape.RightArmLengthChannel))
                throw new InvalidOperationException($"Shape definition for '{rig.name}' needs both Studio slider channel IDs (1 and 2).");

            if (definition != null)
                return definition;
            if (source == null)
            {
                using (var file = new FileStream(sourcePath, FileMode.CreateNew, FileAccess.Write))
                    file.Write(bytes, 0, bytes.Length);
                AssetDatabase.ImportAsset(sourcePath, ImportAssetOptions.ForceSynchronousImport);
                source = LoadExisting<TextAsset>(sourcePath)
                    ?? throw new InvalidOperationException($"Shape source '{sourcePath}' did not import as a TextAsset.");
            }
            definition = ScriptableObject.CreateInstance<ShapeDefinitionAsset>();
            definition.Source = source;
            AssetDatabase.CreateAsset(definition, definitionPath);
            return definition;
        }

        static T LoadExisting<T>(string assetPath) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (asset == null && File.Exists(assetPath))
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                asset = AssetDatabase.LoadMainAssetAtPath(assetPath);
            }
            if (asset is T typed)
                return typed;
            if (asset != null || File.Exists(assetPath) || Directory.Exists(assetPath))
                throw new InvalidOperationException($"'{assetPath}' must contain a {typeof(T).Name} asset.");
            return null;
        }

        static string BuildDefinition(Animator animator, Transform[] bones, int[] parents, Pose[] calibration, AssetId target)
        {
            var models = new RigidPose[bones.Length];
            if (RigidMath.Model(parents, calibration, models) != AnimationError.None)
                throw new InvalidOperationException("Shape could not compose the calibrated skeleton.");

            var offsets = new List<string>();
            var skin = new List<string>();
            var frames = Enumerable.Repeat("{\"basis\":[0,0,0,1],\"pivot\":[0,0,0]}", bones.Length).ToArray();

            var leftFoot = Bone(HumanBodyBones.LeftFoot);
            var rightFoot = Bone(HumanBodyBones.RightFoot);
            var hips = Bone(HumanBodyBones.Hips);
            Stretch(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), 0, StudioShape.LegFactor);
            Stretch(Bone(HumanBodyBones.LeftLowerLeg), leftFoot, 0, StudioShape.LegFactor);
            Stretch(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), 0, StudioShape.LegFactor);
            Stretch(Bone(HumanBodyBones.RightLowerLeg), rightFoot, 0, StudioShape.LegFactor);
            Stretch(Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm), 1, StudioShape.ArmFactor);
            Stretch(Bone(HumanBodyBones.RightLowerArm), Bone(HumanBodyBones.RightHand), 1, StudioShape.ArmFactor);

            Stretch(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), 2, StudioShape.LeftLegFactor);
            Stretch(Bone(HumanBodyBones.LeftLowerLeg), leftFoot, 2, StudioShape.LeftLegFactor);

            return "{\n"
                + $"  \"schemaVersion\": 1,\n  \"targetRigId\": \"{SharedFamilyBake.ToHex(target)}\",\n"
                + "  \"units\": \"metres\",\n  \"up\": \"+Y\",\n  \"grounding\": \"KeepBase\",\n"
                + ArrayProperty("supports", new[] { Support(leftFoot, HumanBodyBones.LeftToes), Support(rightFoot, HumanBodyBones.RightToes) }) + ",\n"
                + ArrayProperty("channels", new[]
                {
                    Channel(StudioShape.LegLengthChannel, "Leg length"),
                    Channel(StudioShape.RightArmLengthChannel, "Right arm length"),
                    Channel(StudioShape.LeftLegLengthChannel, "Left leg length")
                }) + ",\n"
                + ArrayProperty("offsetEffects", offsets) + ",\n"
                + ArrayProperty("skinEffects", skin) + ",\n"
                + ArrayProperty("skinFrames", frames) + "\n}\n";

            int Bone(HumanBodyBones role)
            {
                var index = Array.IndexOf(bones, animator.GetBoneTransform(role));
                if (index <= 0)
                    throw new InvalidOperationException($"Shape needs {role} in the baked skeleton.");
                return index;
            }

            void Stretch(int start, int end, int channel, float factor)
            {
                var logLength = Mathf.Log(factor);
                var hasLength = false;
                for (var child = end; child != start; child = parents[child])
                {
                    var parent = parents[child];
                    if (parent <= 0)
                        throw new InvalidOperationException($"Shape bone '{bones[end].name}' must descend from '{bones[start].name}'.");
                    var direction = calibration[child].Position;
                    if (direction.LengthSquared <= 1e-12f)
                        continue;
                    hasLength = true;
                    var basis = Quaternion.FromToRotation(Vector3.up, new Vector3(direction.X, direction.Y, direction.Z).normalized);
                    offsets.Add(FormattableString.Invariant($"{{\"channel\":{channel},\"bone\":{Quote(bones[child].name)},\"delta\":[0,0,0],\"logLength\":{logLength:R}}}"));
                    skin.Add(FormattableString.Invariant($"{{\"channel\":{channel},\"bone\":{Quote(bones[parent].name)},\"logScale\":[0,{logLength:R},0]}}"));
                    frames[parent] = FormattableString.Invariant($"{{\"basis\":[{basis.x:R},{basis.y:R},{basis.z:R},{basis.w:R}],\"pivot\":[0,0,0]}}");
                }
                if (!hasLength)
                    throw new InvalidOperationException($"Shape segment '{bones[start].name}' to '{bones[end].name}' has zero calibration length.");
            }

            string Support(int foot, HumanBodyBones toeRole)
            {
                var ancestor = foot;
                while (ancestor > 0 && ancestor != hips)
                    ancestor = parents[ancestor];
                if (ancestor != hips)
                    throw new InvalidOperationException($"Shape foot '{bones[foot].name}' must descend from the hips.");
                var footPose = models[foot];
                var toe = Array.IndexOf(bones, animator.GetBoneTransform(toeRole));
                var midpoint = toe > 0 ? (footPose.Position + models[toe].Position) * 0.5f : footPose.Position;
                var sole = new Float3(midpoint.X, 0f, midpoint.Z);
                var offset = MotionQuaternion.Rotate(MotionQuaternion.InverseUnit(footPose.Rotation), sole - footPose.Position);
                return FormattableString.Invariant($"{{\"bone\":{Quote(bones[foot].name)},\"offset\":[{offset.X:R},{offset.Y:R},{offset.Z:R}]}}");
            }
        }

        static string Channel(uint id, string name) => FormattableString.Invariant(
            $"{{\"id\":{id},\"name\":{Quote(name)},\"min\":-1,\"max\":1,\"default\":0,\"halfLifeSeconds\":0.08}}");

        static string ArrayProperty(string name, IEnumerable<string> values) =>
            $"  \"{name}\": [\n    {string.Join(",\n    ", values)}\n  ]";

        static string Quote(string value)
        {
            var text = new StringBuilder().Append('"');
            foreach (var character in value)
            {
                if (character == '"' || character == '\\')
                    text.Append('\\').Append(character);
                else if (char.IsControl(character))
                    text.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                else
                    text.Append(character);
            }
            return text.Append('"').ToString();
        }
    }
}
