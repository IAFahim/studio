using System;
using System.Collections.Generic;
using System.Linq;
using Py.Character;
using Py.Unity;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Float3 = Tl.Mathematics.float3;

namespace Py.Timeline
{
    public enum PyBlockGroup
    {
        Dynamic, Kinematic, Body, Presets, Joint, Drive, Limits, Vehicle, Character, Platformer
    }

    public sealed class PyPhysicsBlock
    {
        public readonly PyBlockGroup Group;
        public readonly int Length;
        public readonly string Hint;
        public readonly string Menu;
        public readonly string Name;
        public readonly Type Type;
        public readonly PlatformerAbilities Ability;
        readonly Func<int, TlClipData> create;

        internal PyPhysicsBlock(PyBlockGroup group, int length, string hint, Func<int, TlClipData> factory,
            PlatformerAbilities ability = PlatformerAbilities.None)
        {
            Group = group;
            Length = length;
            Hint = hint;
            Ability = ability;
            create = factory;
            var example = factory(0);
            Menu = example.MenuName;
            Type = example.GetType();
            Name = TlMenu.ShortName(Menu);
        }

        public TlClipData Create(PlayableDirector director, int slot)
            => CreateFor(director ? director.gameObject : null, slot);

        internal TlClipData CreateFor(GameObject target, int slot)
        {
            var data = create(slot);
            if (target && target.TryGetComponent<PyJointAuthoring>(out var joint) && joint.Kind != PyJointKind.Hinge)
            {
                if (data is Py_Timeline_JointMotorClip_TlData motor) motor.Speed = 1;
                if (data is Py_Timeline_JointServoClip_TlData servo) servo.Target = 0.5f;
                if (data is Py_Timeline_JointLimitsClip_TlData limits)
                {
                    limits.Minimum = joint.Kind == PyJointKind.Prismatic ? -1 : 0;
                    limits.Maximum = 1;
                }
            }
            return data;
        }
    }

    [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class PyPhysicsBlocks
    {
        public static readonly IReadOnlyList<PyPhysicsBlock> All = Array.AsReadOnly(new[]
        {
            new PyPhysicsBlock(PyBlockGroup.Dynamic, 10, "Kick once at the start. Mass changes the launch speed.",
                _ => new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(3, 6, 0) }),
            new PyPhysicsBlock(PyBlockGroup.Dynamic, 10, "Start a spin with a single twist.",
                _ => new Py_Timeline_AngularImpulseClip_TlData { NewtonMetreSeconds = new Float3(0, 0, -1) }),
            new PyPhysicsBlock(PyBlockGroup.Dynamic, 10, "Change velocity once, independent of mass.",
                _ => new Py_Timeline_VelocityChangeClip_TlData { MetresPerSecond = new Float3(0, 4, 0) }),
            new PyPhysicsBlock(PyBlockGroup.Dynamic, 48, "Push for the length of the clip. Enable the strength curve to ramp it.",
                _ => new Py_Timeline_ForceClip_TlData { Newtons = new Float3(8, 0, 0) }),
            new PyPhysicsBlock(PyBlockGroup.Dynamic, 48, "Keep twisting around an axis while the clip plays.",
                _ => new Py_Timeline_TorqueClip_TlData { NewtonMetres = new Float3(0, 2, 0) }),
            new PyPhysicsBlock(PyBlockGroup.Dynamic, 60, "Scale gravity for this body. Zero gives a weightless interval.",
                _ => new Py_Timeline_GravityClip_TlData { Factor = 0.2f }),
            new PyPhysicsBlock(PyBlockGroup.Dynamic, 45, "Slow translation and spin over time.",
                _ => new Py_Timeline_DampingClip_TlData { Linear = 2f, Angular = 2f }),
            new PyPhysicsBlock(PyBlockGroup.Kinematic, 90, "Slide from one offset to another. Hold keeps the final offset.",
                _ => new Py_Timeline_PlatformMoveClip_TlData { ToOffset = new Float3(3, 0, 0), UseCurve = true, Ease = Ease(), Hold = true }),
            new PyPhysicsBlock(PyBlockGroup.Kinematic, 60, "Turn the platform in degrees around its starting pose.",
                _ => new Py_Timeline_PlatformRotateClip_TlData { ToDegrees = new Float3(0, 90, 0), UseCurve = true, Ease = Ease(), Hold = true }),
            new PyPhysicsBlock(PyBlockGroup.Presets, 60, "Switch shape, surface and collision layers together.",
                slot => new Py_Timeline_ColliderClip_TlData { Preset = slot }),
            new PyPhysicsBlock(PyBlockGroup.Presets, 60, "Switch collision geometry and any matching shape artwork.",
                slot => new Py_Timeline_ShapeClip_TlData { Preset = slot }),
            new PyPhysicsBlock(PyBlockGroup.Presets, 60, "Borrow the friction and bounce of another preset.",
                slot => new Py_Timeline_SurfaceClip_TlData { Preset = slot }),
            new PyPhysicsBlock(PyBlockGroup.Presets, 60, "Change which objects this body can touch.",
                slot => new Py_Timeline_LayersClip_TlData { Preset = slot }),
            new PyPhysicsBlock(PyBlockGroup.Body, 60, "Make this object a trigger, a solid or a ghost for a while.",
                _ => new Py_Timeline_CollisionClip_TlData { Response = CollisionResponse.RaiseTriggerEvents }),
            new PyPhysicsBlock(PyBlockGroup.Joint, 45, "Temporarily release a constraint. Hold leaves it detached.",
                _ => new Py_Timeline_JointEnabledClip_TlData { Enabled = false }),
            new PyPhysicsBlock(PyBlockGroup.Drive, 60, "Drive a hinge or slider at a target speed.",
                _ => new Py_Timeline_JointMotorClip_TlData { Speed = 90f, MaxEffort = 80f }),
            new PyPhysicsBlock(PyBlockGroup.Drive, 60, "Drive toward a target angle or distance with a spring.",
                _ => new Py_Timeline_JointServoClip_TlData { Target = 30f, Stiffness = 120f, Damping = 14f, MaxEffort = 85f }),
            new PyPhysicsBlock(PyBlockGroup.Limits, 60, "Limit hinge travel in degrees or slider travel in metres.",
                _ => new Py_Timeline_JointLimitsClip_TlData { Minimum = -30f, Maximum = 30f }),
            new PyPhysicsBlock(PyBlockGroup.Joint, 10, "Restore the original joint settings after held clips.",
                _ => new Py_Timeline_JointResetClip_TlData()),
            new PyPhysicsBlock(PyBlockGroup.Vehicle, 90, "Feed throttle to the powered wheels.",
                _ => new Py_Timeline_AccelerationClip_TlData { Throttle = 1 }),
            new PyPhysicsBlock(PyBlockGroup.Vehicle, 45, "Turn the wheels. Negative and positive values steer opposite ways.",
                _ => new Py_Timeline_SteeringClip_TlData { Turn = 0.45f }),
            new PyPhysicsBlock(PyBlockGroup.Vehicle, 50, "Apply the service brake to shorten the stopping distance.",
                _ => new Py_Timeline_BrakeClip_TlData { Pressure = 0.85f }),
            new PyPhysicsBlock(PyBlockGroup.Vehicle, 18, "Lock the handbrake wheels briefly to change the cornering line.",
                _ => new Py_Timeline_HandbrakeClip_TlData { Pressure = 0.8f }),
            new PyPhysicsBlock(PyBlockGroup.Character, 60, "Supply a movement direction for the character controller.",
                _ => new Py_Timeline_MovementClip_TlData { Right = 1 }),
            new PyPhysicsBlock(PyBlockGroup.Character, 10, "Ask the controller to jump once at the start of the clip.",
                _ => new Py_Timeline_JumpClip_TlData()),
            new PyPhysicsBlock(PyBlockGroup.Platformer, 60, "Aim the character in a world direction.",
                _ => new Py_Timeline_LookClip_TlData { Forward = 1 }),
            new PyPhysicsBlock(PyBlockGroup.Platformer, 34, "Keep the jump input held for the profile’s airborne abilities.",
                _ => new Py_Timeline_HoldJumpClip_TlData()),
            new PyPhysicsBlock(PyBlockGroup.Platformer, 10, "Press interact once near a supported surface or anchor.",
                _ => new Py_Timeline_InteractClip_TlData()),
            new PyPhysicsBlock(PyBlockGroup.Platformer, 40, "Lower the active capsule until there is room to stand.",
                _ => new Py_Timeline_CrouchClip_TlData(), PlatformerAbilities.Crouch),
            new PyPhysicsBlock(PyBlockGroup.Platformer, 10, "Trigger a dash with the profile’s speed and duration.",
                _ => new Py_Timeline_DashClip_TlData(), PlatformerAbilities.Dash),
            new PyPhysicsBlock(PyBlockGroup.Platformer, 10, "Request a roll at the start of the clip.",
                _ => new Py_Timeline_RollClip_TlData(), PlatformerAbilities.Roll),
            new PyPhysicsBlock(PyBlockGroup.Platformer, 10, "Press once to start flying and again to land.",
                _ => new Py_Timeline_ToggleFlightClip_TlData(), PlatformerAbilities.Fly),
        });

        static AnimationCurve Ease() => AnimationCurve.EaseInOut(0, 0, 1, 1);

        [InitializeOnLoadMethod]
        static void RegisterPhysicsTargets()
        {
            var inspector = typeof(TlExport).Assembly.GetType("Tl.Unity.Editor.TlTargetTrackEditor");
            var hook = inspector?.GetEvent("MissingComponent");
            if (hook == null) return;
            Func<TlTrack, GameObject, Type> resolve = MissingComponent;
            hook.RemoveEventHandler(null, resolve);
            hook.AddEventHandler(null, resolve);
        }

        public static Type MissingComponent(TlTrack track, GameObject target)
        {
            if (!track || !target) return null;
            var block = BlockFor(track);
            if (block == null) return null;
            var required = CharacterShape(target, block) ? typeof(PyCharacterPresets) : RequiredComponent(block);
            return target.GetComponent(required) ? null : required;
        }

        internal static PyPhysicsBlock BlockFor(TlTrack track)
        {
            var type = track.Template?.GetType();
            return All.FirstOrDefault(item => item.Type == type);
        }

        internal static bool CharacterShape(GameObject target, PyPhysicsBlock block) =>
            block.Type == typeof(Py_Timeline_ShapeClip_TlData) && target.GetComponent<PyCharacterAuthoring>();

        internal static Type RequiredComponent(PyPhysicsBlock block) => block.Group switch
        {
            PyBlockGroup.Character or PyBlockGroup.Platformer => typeof(PyCharacterAuthoring),
            PyBlockGroup.Vehicle => typeof(PyVehicleAuthoring),
            PyBlockGroup.Joint or PyBlockGroup.Drive or PyBlockGroup.Limits => typeof(PyJointAuthoring),
            _ => typeof(PyBodyAuthoring)
        };

        internal static string TargetProblem(GameObject target, PyPhysicsBlock block, out Type missing)
        {
            missing = null;
            if (!target) return $"Assign a Target to {block.Menu} or reset the track to its director.";
            if (!target.activeInHierarchy) return $"Activate {target.name} to use {block.Menu}.";
            if (block.Type == typeof(Py_Timeline_MovementClip_TlData) && target.GetComponent<PyVehicleAuthoring>() &&
                !target.GetComponent<PyCharacterAuthoring>())
                return $"Use Physics/Acceleration and Physics/Steering for {target.name}. Physics/Movement writes the Character direction.";
            var required = CharacterShape(target, block) ? typeof(PyCharacterPresets) : RequiredComponent(block);
            if (!(target.GetComponent(required) is Behaviour component))
            {
                if (required != typeof(PyCharacterPresets) && required != typeof(PyJointAuthoring) && (target.GetComponent<PyBodyAuthoring>() ||
                    target.GetComponent<PyCharacterAuthoring>() || target.GetComponent<PyVehicleAuthoring>()))
                    return $"{block.Menu} needs {required.Name}. Choose a different Target than {target.name}.";
                missing = required;
                return $"{block.Menu} needs {required.Name} on {target.name}.";
            }
            if (!component.isActiveAndEnabled) return $"Enable {required.Name} on {target.name} for {block.Menu}.";
            if (CharacterShape(target, block))
            {
                var receiver = target.GetComponent<PyCharacterAuthoring>();
                if (!receiver.isActiveAndEnabled || !receiver.Character) return $"Enable Character and assign its asset on {target.name}.";
                return target.GetComponent<PyCharacterPresets>().Problem();
            }
            if (Supports(target, block)) return null;
            string setup = block.Group switch
            {
                PyBlockGroup.Character => "Assign the Character asset",
                PyBlockGroup.Platformer => "Assign Character and Platformer assets",
                PyBlockGroup.Vehicle => "Assign the Vehicle asset",
                PyBlockGroup.Drive => "Choose a hinge or prismatic joint",
                PyBlockGroup.Limits => "Choose a joint that supports limits",
                PyBlockGroup.Dynamic => "Assign a dynamic Body asset",
                PyBlockGroup.Kinematic => "Assign a kinematic Body asset",
                _ => "Assign the Body asset"
            };
            return $"{setup} on {target.name} for {block.Menu}.";
        }

        internal static void DrawTargetProblem(PlayableDirector director, TlTrack track)
        {
            var block = BlockFor(track);
            if (block == null || track.mutedInHierarchy) return;
            var target = TargetOf(director, track);
            var problem = TargetProblem(target, block, out var missing);
            if (problem == null) return;
            EditorGUILayout.HelpBox(problem, MessageType.Warning);
            if (missing == null || EditorApplication.isPlayingOrWillChangePlaymode ||
                target.GetComponentInParent<PyTimelineScene>() != director.GetComponentInParent<PyTimelineScene>()) return;
            if (GUILayout.Button($"Add {missing.Name} to {target.name}"))
            {
                var component = Undo.AddComponent(target, missing);
                if (component) Selection.activeObject = component;
                UnityEditor.Timeline.TimelineEditor.Refresh(UnityEditor.Timeline.RefreshReason.ContentsModified);
                GUIUtility.ExitGUI();
            }
        }

        public static bool Compatible(PlayableDirector director, PyPhysicsBlock block)
        {
            return director && director.isActiveAndEnabled && Supports(director.gameObject, block);
        }

        internal static bool Supports(GameObject target, PyPhysicsBlock block)
        {
            if (!target || !target.activeInHierarchy || block == null) return false;
            if (CharacterShape(target, block))
            {
                var receiver = target.GetComponent<PyCharacterAuthoring>();
                return receiver.isActiveAndEnabled && receiver.Character &&
                    target.TryGetComponent<PyCharacterPresets>(out var shapes) && shapes.isActiveAndEnabled && shapes.Problem() == null;
            }
            switch (block.Group)
            {
                case PyBlockGroup.Vehicle:
                    return target.TryGetComponent<PyVehicleAuthoring>(out var vehicle) && vehicle.isActiveAndEnabled && vehicle.Vehicle;
                case PyBlockGroup.Character:
                case PyBlockGroup.Platformer:
                    return target.TryGetComponent<PyCharacterAuthoring>(out var character) && character.isActiveAndEnabled &&
                        character.Character && (block.Group == PyBlockGroup.Character || character.Platformer);
                case PyBlockGroup.Joint:
                case PyBlockGroup.Drive:
                case PyBlockGroup.Limits:
                    if (!target.TryGetComponent<PyJointAuthoring>(out var joint) || !joint.isActiveAndEnabled) return false;
                    return block.Group == PyBlockGroup.Joint || joint.Kind == PyJointKind.Hinge || joint.Kind == PyJointKind.Prismatic ||
                        (block.Group == PyBlockGroup.Limits && (joint.Kind == PyJointKind.Distance || joint.Kind == PyJointKind.Rope));
                default:
                    if (!target.TryGetComponent<PyBodyAuthoring>(out var body) || !body.isActiveAndEnabled || !body.Body) return false;
                    return block.Group switch
                    {
                        PyBlockGroup.Dynamic => body.Body.Mode == PyBodyMode.Dynamic,
                        PyBlockGroup.Kinematic => body.Body.Mode == PyBodyMode.Kinematic,
                        _ => true
                    };
            }
        }

        public static string Check(PlayableDirector director, PyPhysicsBlock block, int tick, int length, int preset)
            => Check(director, director ? director.gameObject : null, block, tick, length, preset);

        internal static string Check(PlayableDirector director, GameObject target, PyPhysicsBlock block, int tick, int length, int preset)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Exit Play Mode to edit physics clips.";
            if (!director || !director.isActiveAndEnabled || !(director.playableAsset is TimelineAsset timeline))
                return "Open a Timeline on an enabled py actor.";
            if (!director.GetComponentInParent<PyTimelineScene>()) return "Place this actor under a py Timeline Scene.";
            if (!target || target.GetComponentInParent<PyTimelineScene>() != director.GetComponentInParent<PyTimelineScene>())
                return "Choose a target in this py Timeline Scene.";
            if (!Supports(target, block)) return TargetProblem(target, block, out _);
            if (block.Ability != PlatformerAbilities.None &&
                (target.GetComponent<PyCharacterAuthoring>().Platformer.Abilities & block.Ability) == 0)
                return $"Enable {block.Ability} on the Platformer asset first.";
            if (tick < 0 || length < 1 || tick >= int.MaxValue - length)
                return "Choose a nonnegative start tick and a length of at least one tick.";
            if (CharacterShape(target, block))
            {
                if ((uint)preset > (uint)target.GetComponent<PyCharacterPresets>().Presets.Length)
                    return "Choose an assigned Character preset or 0 for the original capsule.";
            }
            else if (block.Group == PyBlockGroup.Presets && preset != 0)
            {
                var palette = target.GetComponent<PyTimelinePresets>();
                if (!palette || palette.Presets == null || preset < 0 || preset > palette.Presets.Length || !palette.Presets[preset - 1])
                    return "Assign this slot on Timeline Presets or select the original collider.";
            }
            var track = Find(director, target, timeline, block);
            if (!track) return null;
            if (track.lockedInHierarchy) return $"Unlock {track.name} before inserting a clip.";
            if (track.mutedInHierarchy) return $"Unmute {track.name} to see its effect.";
            uint rate = TlProjectSettings.instance.TicksPerSecond;
            foreach (var item in track.GetClips())
            {
                uint start = TlTimelinePacker.Ticks(item.start, rate);
                uint end = Math.Max(start + 1, TlTimelinePacker.Ticks(item.end, rate));
                if (start < tick + length && tick < end)
                    return $"{item.displayName} occupies ticks {start}–{end - 1}. Move the playhead or shorten the new clip.";
            }
            return null;
        }

        static TlTrack Find(PlayableDirector director, GameObject target, TimelineAsset timeline, PyPhysicsBlock block)
        {
            foreach (var track in timeline.GetOutputTracks())
            {
                if (!(track is TlTrack tl) || tl.Template?.GetType() != block.Type) continue;
                if (TargetOf(director, tl) == target) return tl;
            }
            return null;
        }

        static readonly Func<PlayableDirector, TlTrack, GameObject> Resolve =
            typeof(TlTrack).GetMethod("TargetOf", new[] { typeof(PlayableDirector), typeof(TlTrack) })
                ?.CreateDelegate<Func<PlayableDirector, TlTrack, GameObject>>();

        internal static GameObject TargetOf(PlayableDirector director, TlTrack track)
        {
            if (Resolve != null) return Resolve(director, track);
            var binding = director.GetGenericBinding(track);
            if (binding is GameObject receiver) return receiver && receiver.activeInHierarchy ? receiver : null;
            if (!ReferenceEquals(binding, null)) return null;
            using var serialized = new SerializedObject(director);
            var entries = serialized.FindProperty("m_SceneBindings");
            if (entries == null) return null;
            for (int i = 0; i < entries.arraySize; i++)
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("key").objectReferenceValue == track) return null;
            return director.gameObject;
        }

        internal static GameObject Receiver(PlayableDirector director, TlTrack track)
        {
            if (!director || !director.isActiveAndEnabled)
                throw new InvalidOperationException($"Enable the Timeline director for {track.name}.");
            var target = TargetOf(director, track);
            if (!target || !target.activeInHierarchy ||
                target.GetComponentInParent<PyTimelineScene>() != director.GetComponentInParent<PyTimelineScene>())
                throw new InvalidOperationException($"Choose an active Target in this py Timeline Scene for {director.name} / {track.name}.");
            var block = BlockFor(track);
            if (block != null && (block.Type == typeof(Py_Timeline_MovementClip_TlData) || CharacterShape(target, block) ||
                target != director.gameObject || director.GetGenericBinding(track)))
            {
                var problem = TargetProblem(target, block, out _);
                if (problem != null) throw new InvalidOperationException($"{director.name} / {track.name}. {problem}");
            }
            return target;
        }

        public static bool TryAdd(PlayableDirector director, PyPhysicsBlock block, int tick, int length, int preset,
            out TimelineClip created, out string problem, bool selectClip = false)
            => TryAdd(director, director ? director.gameObject : null, block, tick, length, preset, out created, out problem, selectClip);

        public static bool TryAdd(PlayableDirector director, GameObject target, PyPhysicsBlock block, int tick, int length, int preset,
            out TimelineClip created, out string problem, bool selectClip = false)
        {
            created = null;
            problem = Check(director, target, block, tick, length, preset);
            if (problem != null) return false;
            var timeline = (TimelineAsset)director.playableAsset;
            uint rate = TlProjectSettings.instance.TicksPerSecond;
            var action = "Add " + block.Name + " clip";
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            try
            {
                Undo.RegisterCompleteObjectUndo(timeline, action);
                var data = block.CreateFor(target, preset);
                var track = Find(director, target, timeline, block);
                if (!track)
                {
                    track = timeline.CreateTrack<TlTrack>(null, block.Name);
                    track.Template = CharacterShape(target, block) ? block.CreateFor(target, preset) : data.CreateDefault();
                    if (target != director.gameObject)
                    {
                        Undo.RegisterCompleteObjectUndo(director, action);
                        director.SetGenericBinding(track, target);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(director);
                        EditorUtility.SetDirty(director);
                    }
                }
                var clip = track.CreateClip<TlClip>();
                clip.start = tick / (double)rate;
                clip.duration = length / (double)rate;
                clip.displayName = block.Name;
                ((TlClip)clip.asset).Data = data;
                if (timeline.durationMode == TimelineAsset.DurationMode.FixedLength && timeline.fixedDuration < clip.end)
                    timeline.fixedDuration = clip.end;
                EditorUtility.SetDirty(clip.asset);
                EditorUtility.SetDirty(track);
                EditorUtility.SetDirty(timeline);
                if (selectClip) UnityEditor.Timeline.TimelineEditor.selectedClip = clip;
                Undo.FlushUndoRecordObjects();
                Undo.SetCurrentGroupName(action);
                Undo.CollapseUndoOperations(group);
                created = clip;
                return true;
            }
            catch (Exception e)
            {
                Undo.RevertAllDownToGroup(group);
                problem = e.Message;
                return false;
            }
            finally
            {
                Undo.IncrementCurrentGroup();
            }
        }
    }
}
