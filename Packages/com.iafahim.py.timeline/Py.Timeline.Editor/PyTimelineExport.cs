using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Py.Unity;
using Py.Vehicles;
using Tl;
using Tl.Unity;
using Tl.Unity.Editor;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    public static class PyTimelineExport
    {
        [MenuItem("CONTEXT/PyTimelineScene/Export Physics Timeline…")]
        static void ExportMenu(MenuCommand command)
        {
            var scene = (PyTimelineScene)command.context;
            var owner = scene.GetComponentsInChildren<PlayableDirector>().FirstOrDefault(d =>
                d.isActiveAndEnabled && d.playOnAwake && PyTimelineSimulation.HasPhysics(d));
            if (!owner)
            {
                EditorUtility.DisplayDialog("Export Physics Timeline", "Enable Play On Awake on a child Timeline director.", "OK");
                return;
            }
            var path = EditorUtility.SaveFilePanel("Export Physics Timeline", "", scene.name, "tlib");
            if (string.IsNullOrEmpty(path)) return;
            var rig = Path.ChangeExtension(path, ".pyrig");
            if (File.Exists(rig) && !EditorUtility.DisplayDialog("Export Physics Timeline", "Replace " + rig + "?", "Replace", "Cancel")) return;
            try
            {
                Export(scene, owner, path);
                Debug.Log("Exported " + path + " and " + rig, scene);
            }
            catch (Exception error)
            {
                EditorUtility.DisplayDialog("Export Physics Timeline", error.Message, "OK");
            }
        }

        public static void Export(PyTimelineScene scene, PlayableDirector director, string libraryPath)
        {
            if (!scene || !director || !director.playOnAwake || !director.isActiveAndEnabled || !director.transform.IsChildOf(scene.transform))
                throw new ArgumentException("Choose an active child director with Play On Awake enabled.");
            if (!string.Equals(Path.GetExtension(libraryPath), ".tlib", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a .tlib output path.");
            bool extended = CheckScene(scene);
            var preview = PyTimelinePreview.Current;
            var restore = preview != null && preview.Scene == scene && AnimationMode.InAnimationMode() ? preview.Director : null;
            if (restore) PyTimelinePreview.Clear();
            try
            {
                var pair = Bake(scene, director, extended);
                Publish(libraryPath, pair.Library, pair.Rig);
            }
            finally
            {
                if (restore && AnimationMode.InAnimationMode()) restore.Evaluate();
            }
        }

        internal static (byte[] Library, byte[] Rig, string[] Actors, string[] Joints) BakeJson(PyTimelineScene scene, PlayableDirector director)
        {
            if (!scene || !director || !director.playOnAwake || !director.isActiveAndEnabled || !director.transform.IsChildOf(scene.transform))
                throw new ArgumentException("Choose an active child director with Play On Awake enabled.");
            if (AnimationMode.InAnimationMode() || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop preview and enter Edit Mode before exporting JSON.");
            return Bake(scene, director, CheckScene(scene));
        }

        static (byte[] Library, byte[] Rig, string[] Actors, string[] Joints) Bake(PyTimelineScene scene, PlayableDirector director, bool extended)
        {
            using var simulation = new PyTimelineSimulation(scene, director);
            var entities = simulation.Simulation.EntityManager;
            var poses = new Dictionary<Entity, Pose>();
            foreach (var actor in simulation.Actors)
            {
                var e = actor.Entity;
                if (entities.HasComponent<PyVehicleDefinition>(e))
                {
                    if (entities.HasComponent<PyBodyDefinition>(e) || entities.HasComponent<PyCharacterDefinition>(e) ||
                        !entities.HasBuffer<PyWheel>(e) || !entities.HasBuffer<PyVehicleTable>(e) || !entities.HasComponent<LocalTransform>(e))
                        throw new InvalidOperationException(actor.Transform.name + " needs a standalone vehicle with baked wheels and a transform.");
                    poses.Add(e, PyBodies.PoseOf(entities.GetComponentData<LocalTransform>(e)));
                    continue;
                }
                if (entities.HasComponent<PyCharacterDefinition>(e))
                {
                    if (entities.HasComponent<PyBodyDefinition>(e) || !entities.HasComponent<PyCharacterControl>(e) || !entities.HasComponent<LocalTransform>(e))
                        throw new InvalidOperationException(actor.Transform.name + " needs a standalone character with a baked transform.");
                    poses.Add(e, PyBodies.PoseOf(entities.GetComponentData<LocalTransform>(e)));
                    continue;
                }
                if (!entities.HasComponent<PyBodyDefinition>(e))
                    throw new InvalidOperationException(actor.Transform.name + " is not a supported Py body.");
                var body = entities.GetComponentData<PyBodyDefinition>(e);
                poses.Add(e, body.Mode != PyBodyMode.Static && entities.HasComponent<LocalTransform>(e)
                    ? PyBodies.PoseOf(entities.GetComponentData<LocalTransform>(e)) : body.Pose);
            }

            var authoredJoints = ReadJoints(scene, entities);
            simulation.Step(new PyPreviewFrame[poses.Count], 0);
            using var libraryQuery = entities.CreateEntityQuery(ComponentType.ReadOnly<TlLibraryHandle>());
            using var settingsQuery = entities.CreateEntityQuery(ComponentType.ReadOnly<PyWorldSettings>());
            var library = libraryQuery.GetSingleton<TlLibraryHandle>().Library;
            if (!library.IsLoaded) throw new InvalidOperationException("The baked Tl library did not load.");
            var settings = settingsQuery.GetSingleton<PyWorldSettings>();
            var actors = simulation.Actors.OrderBy(a => entities.GetComponentData<PyBody>(a.Entity).Id).ToArray();
            var ids = new Dictionary<Entity, int>();
            for (int i = 0; i < actors.Length; i++)
            {
                var e = actors[i].Entity;
                if (entities.GetComponentData<PyBody>(e).Id != i) throw new InvalidOperationException("The scene contains unbound physics actors.");
                ids.Add(e, i);
            }
            var joints = authoredJoints.OrderBy(j => JointOrder(j.Link, ids))
                .ThenBy(j => j.Owner.Entity.Index).ThenBy(j => j.Owner.Entity.Version).ToArray();
            var extra = joints.Where(j => !ids.ContainsKey(j.Owner.Entity)).Select(j => j.Owner);
            CheckBindings(scene, actors.Concat(extra).ToArray(), entities, ids);
            using var data = new MemoryStream();
            using var writer = new BinaryWriter(data);
            bool capsules = actors.Any(actor => actor.CapsuleRequests);
            extended |= capsules;
            writer.Write(capsules ? 0x37475950u : extended ? 0x36475950u : 0x35475950u);
            writer.Write(library.Bytes, library.Bytes.Length - 32, 32);
            writer.Write(library.TickRate);
            writer.Write(settings.Capacity);
            writer.Write(settings.SolverIterations);
            writer.Write(settings.Substeps);
            Write(writer, settings.Gravity);
            writer.Write(actors.Length);
            foreach (var actor in actors)
                WriteActor(writer, actor, scene, entities, poses[actor.Entity], ids, library, extended, capsules);
            using var options = entities.CreateEntityQuery(ComponentType.ReadWrite<BodyOptions>(), ComponentType.ReadOnly<PyBody>(),
                ComponentType.ReadWrite<PyTimelineBinding>(), ComponentType.ReadWrite<PyTimelinePreset>());
            using var ordered = options.ToEntityArray(Allocator.Temp);
            writer.Write(ordered.Length);
            foreach (int id in ordered.Select(e => ids[e]).OrderBy(id => id)) writer.Write(id);
            writer.Write(joints.Length);
            foreach (var item in joints) WriteJoint(writer, item.Owner.Entity, item.Link, entities, ids);
            using var profiles = entities.CreateEntityQuery(ComponentType.ReadOnly<PyCharacterCleanup>(), ComponentType.ReadOnly<PyBody>(),
                ComponentType.ReadOnly<PyPlatformerDefinition>(), ComponentType.ReadWrite<PyPlatformerInput>(), ComponentType.ReadWrite<PyPlatformerState>());
            using var profileOrder = profiles.ToEntityArray(Allocator.Temp);
            writer.Write(profileOrder.Length);
            foreach (int id in profileOrder.Select(e => ids[e]).OrderBy(id => id)) writer.Write(id);
            using var vehicles = entities.CreateEntityQuery(ComponentType.ReadOnly<PyVehicleCleanup>(), ComponentType.ReadOnly<PyBody>(),
                ComponentType.ReadOnly<PyVehicleDefinition>(), ComponentType.ReadOnly<PyVehicleInput>(), ComponentType.ReadOnly<PyVehicleTable>(),
                ComponentType.ReadWrite<PyVehicleState>(), ComponentType.ReadWrite<PyWheel>());
            using var rows = vehicles.ToEntityArray(Allocator.Temp);
            writer.Write(rows.Length);
            foreach (int id in rows.Select(e => ids[e]).OrderBy(id => id)) writer.Write(id);
            foreach (var actor in actors)
            {
                if (!entities.HasBuffer<TlTimelineSet>(actor.Entity))
                {
                    writer.Write(0);
                    continue;
                }
                var slots = entities.GetBuffer<TlTimelineSet>(actor.Entity, true);
                writer.Write(slots.Length);
                foreach (var slot in slots)
                {
                    if (slot.Id == 0) throw new InvalidOperationException("Unregistered Timeline on " + actor.Transform.name + ".");
                    writer.Write(slot.Id);
                }
            }
            writer.Flush();
            using var sha = SHA256.Create();
            writer.Write(sha.ComputeHash(data.GetBuffer(), 0, (int)data.Length));
            writer.Flush();
            return (library.Bytes, data.ToArray(),
                actors.Select(actor => AnimationUtility.CalculateTransformPath(actor.Transform, scene.transform)).ToArray(),
                joints.Select(joint => AnimationUtility.CalculateTransformPath(joint.Owner.Transform, scene.transform)).ToArray());
        }

        static bool CheckScene(PyTimelineScene scene)
        {
            bool extended = false;
            foreach (var item in scene.GetComponentsInChildren<Behaviour>(true))
            {
                if (item == null) throw new InvalidOperationException("Remove missing components before exporting.");
                var type = item.GetType();
                if (type.Assembly != typeof(PyBodyAuthoring).Assembly && type.Assembly != typeof(PyTimelineScene).Assembly
                    && !(item is PlayableDirector) && !(item is TlAlsoPlays)) continue;
                if (item is PyWheelVisuals wheels)
                {
                    if (!wheels.isActiveAndEnabled) continue;
                    var owner = wheels.GetComponent<PyVehicleAuthoring>();
                    var problem = wheels.Problem(owner ? owner.Vehicle : null);
                    if (problem != null) throw new InvalidOperationException(item.name + " wheel visuals. " + problem);
                    continue;
                }
                if (!item.isActiveAndEnabled)
                    throw new InvalidOperationException(item.name + " has a disabled " + type.Name + ". Export active actors only.");
                if (!(item is PyBodyAuthoring || item is PyCharacterAuthoring || item is PyVehicleAuthoring || item is PyJointAuthoring || item is PyWorldAuthoring || item is PyTimelineScene || item is PyTimelinePresets || item is PyCharacterPresets
                    || item is PyContactCueAuthoring || item is PlayableDirector || item is TlAlsoPlays))
                    throw new InvalidOperationException(type.Name + " on " + item.name + " is unsupported in a physics rig.");
                if (item is PyContactCueAuthoring source)
                {
                    var problem = source.Problem();
                    if (problem != null) throw new InvalidOperationException(source.name + ". " + problem);
                    extended |= Array.Exists(source.Rules, rule => rule.Action != PyContactAction.Start);
                }
                if (item is PyJointAuthoring joint && (!joint.BodyA || !joint.BodyB || joint.BodyA == joint.BodyB ||
                    !joint.BodyA.transform.IsChildOf(scene.transform) || !joint.BodyB.transform.IsChildOf(scene.transform)))
                    throw new InvalidOperationException("Assign two different bodies from this scene on " + item.name + ".");
                if (item is PyVehicleAuthoring vehicle && (!vehicle.Vehicle || vehicle.Vehicle.Wheels == null ||
                    vehicle.Vehicle.Wheels.Length == 0 || vehicle.Vehicle.Wheels.Length > VehicleSimulation.MaxWheelsPerVehicle ||
                    vehicle.Vehicle.TorqueCurve == null || vehicle.Vehicle.TorqueCurve.Length == 0 ||
                    vehicle.Vehicle.ForwardGears == null || vehicle.Vehicle.ForwardGears.Length == 0))
                    throw new InvalidOperationException("Assign a Py vehicle with wheels, engine curve and forward gears on " + item.name + ".");
                if (item is PyCharacterAuthoring character && !character.Character)
                    throw new InvalidOperationException("Assign a Py character on " + item.name + ".");
                if (item is PyBodyAuthoring body && !body.Body)
                    throw new InvalidOperationException("Assign a Py body on " + item.name + ".");
                if (item is PyCharacterPresets palette && palette.Problem() is string issue)
                    throw new InvalidOperationException(item.name + ". " + issue);
                if (item is PyTimelinePresets presets && (presets.Presets == null || presets.Presets.Any(p => !p)))
                    throw new InvalidOperationException("Assign every Timeline preset on " + item.name + ".");
            }
            return extended;
        }

        static void CheckBindings(PyTimelineScene scene, PyTimelineSimulation.Actor[] actors, EntityManager entities, Dictionary<Entity, int> ids)
        {
            var bound = new HashSet<Transform>(actors.Select(actor => actor.Transform));
            foreach (var item in scene.GetComponentsInChildren<Behaviour>())
                if ((item is PyBodyAuthoring || item is PyCharacterAuthoring || item is PyVehicleAuthoring || item is PyContactCueAuthoring) && !bound.Contains(item.transform))
                    throw new InvalidOperationException("No baked body on " + item.name + ".");
            var byTransform = actors.ToDictionary(actor => actor.Transform);
            foreach (var director in scene.GetComponentsInChildren<PlayableDirector>())
            {
                var t = director.transform;
                if (!(director.playableAsset is TimelineAsset root))
                    throw new InvalidOperationException("Assign a Tl Timeline on " + t.name + ".");
                CheckTimeline(entities, byTransform, director, root);
                if (t.TryGetComponent<TlAlsoPlays>(out var also))
                    foreach (var timeline in also.Timelines.Concat(also.PlayOnAwake))
                        CheckTimeline(entities, byTransform, director, timeline);
            }
            foreach (var actor in actors)
            {
                var e = actor.Entity;
                var t = actor.Transform;
                if (!t.TryGetComponent<PyContactCueAuthoring>(out var source)) continue;
                if (!entities.HasBuffer<PyContactCue>(e) || entities.GetBuffer<PyContactCue>(e).Length != source.Rules.Length)
                    throw new InvalidOperationException("The contact rules on " + t.name + " failed to bake.");
                var cues = entities.GetBuffer<PyContactCue>(e, true);
                for (int i = 0; i < cues.Length; i++)
                {
                    var cue = cues[i];
                    if ((cue.Policy.RequireOther && !ids.ContainsKey(cue.OnlyOther)) ||
                        (cue.Policy.Receiver == PyContactReceiver.Target && !ids.ContainsKey(cue.Target)))
                        throw new InvalidOperationException("Contact targets on " + t.name + " must be bodies in the same scene.");
                    if (cue.Policy.Action == PyContactAction.Signal)
                    {
                        if (!entities.HasBuffer<PyContactSignal>(e))
                            throw new InvalidOperationException("Missing signal buffer on " + t.name + ".");
                        continue;
                    }
                    bool found = false;
                    foreach (var receiver in actors)
                    {
                        var target = receiver.Entity;
                        if (cue.Policy.Receiver == PyContactReceiver.Other
                            ? target == e || (cue.Policy.RequireOther && target != cue.OnlyOther)
                            : target != (cue.Policy.Receiver == PyContactReceiver.Self ? e : cue.Target)) continue;
                        if (!entities.HasBuffer<TimelineRequest>(target)) continue;
                        CheckTimeline(entities, byTransform, receiver.Transform.GetComponent<PlayableDirector>(), source.Rules[i].Timeline);
                        found = true;
                    }
                    if (!found) throw new InvalidOperationException("Add a receiving Timeline director for rule " + (i + 1) + " on " + t.name + ".");
                }
            }
        }

        static void CheckTimeline(EntityManager entities, Dictionary<Transform, PyTimelineSimulation.Actor> actors,
            PlayableDirector director, TimelineAsset timeline)
        {
            if (!director) throw new InvalidOperationException("Add a Timeline director to the contact receiver.");
            var seen = new HashSet<TimelineAsset>();
            var chains = new List<TlClipChain>();
            while (true)
            {
                if (!timeline) throw new InvalidOperationException("Assign each Timeline on " + director.name + ".");
                if (!seen.Add(timeline)) return;
                bool any = false;
                if (TlDirectorTimelines.AllMarkers(timeline).Any())
                    throw new InvalidOperationException("Timeline markers are unsupported on " + timeline.name + ".");
                foreach (var track in timeline.GetOutputTracks())
                {
                    if (track == timeline.markerTrack || track.mutedInHierarchy) continue;
                    if (!(track is TlTrack tl)) throw new InvalidOperationException("Unsupported track " + track.name + " on " + timeline.name + ".");
                    var receiver = PyPhysicsBlocks.Receiver(director, tl);
                    if (!actors.TryGetValue(receiver.transform, out var actor) || !entities.HasBuffer<TlTimelineSet>(actor.Entity))
                        throw new InvalidOperationException($"Assign a baked physics Target for {track.name} on {director.name}.");
                    foreach (var clip in track.GetClips())
                    {
                        if (!(clip.asset is TlClip asset) || asset.Data == null || tl.Template == null || tl.Template.ClipType != asset.Data.ClipType)
                            throw new InvalidOperationException("Repair the clip binding on " + timeline.name + " / " + track.name + ".");
                        chains.Clear();
                        asset.Data.Chains(chains);
                        if (chains.Count > 0) throw new InvalidOperationException("Parameter bindings are unsupported on " + timeline.name + ".");
                        CheckClip(entities, actor, asset.Data);
                        any = true;
                    }
                }
                if (!any) throw new InvalidOperationException("No active physics clips on " + timeline.name + ".");
                var settings = TlDirectorTimelines.Settings(timeline);
                if (settings == null || settings.End != TlEnd.Next) return;
                timeline = settings.Next;
            }
        }

        static void CheckClip(EntityManager entities, PyTimelineSimulation.Actor actor, TlClipData data)
        {
            var e = actor.Entity;
            var type = data.ClipType;
            if (type == typeof(JointEnabledClip) || type == typeof(JointResetClip) || type == typeof(JointMotorClip)
                || type == typeof(JointServoClip) || type == typeof(JointLimitsClip))
            {
                if (!entities.HasComponent<PyJoint>(e) || !entities.HasComponent<JointTimelineState>(e))
                    throw new InvalidOperationException("Add a joint to the Timeline owner " + actor.Transform.name + ".");
                var kind = entities.GetComponentData<PyJoint>(e).Constraint.Type;
                bool drive = kind == JointType.Prismatic || kind == JointType.Hinge;
                if (((type == typeof(JointMotorClip) || type == typeof(JointServoClip)) && !drive) ||
                    (type == typeof(JointLimitsClip) && !drive && (kind != JointType.Distance ||
                        data.GetType().GetField(nameof(JointLimitsClip.Disable))?.GetValue(data) is true)))
                    throw new InvalidOperationException(data.MenuName + " cannot control the joint on " + actor.Transform.name + ".");
                return;
            }
            if (entities.HasComponent<PyVehicleDefinition>(e))
            {
                if ((type == typeof(AccelerationClip) || type == typeof(SteeringClip) || type == typeof(BrakeClip) || type == typeof(HandbrakeClip))
                    && entities.HasComponent<DrivingState>(e)) return;
                throw new InvalidOperationException(data.MenuName + " cannot run on the vehicle " + actor.Transform.name + ".");
            }
            if (entities.HasComponent<PyCharacterDefinition>(e))
            {
                if (type == typeof(ShapeClip) && entities.HasComponent<BodyOptions>(e))
                {
                    int count = actor.CapsuleRequests ? entities.GetBuffer<PyCharacterPreset>(e, true).Length : 0;
                    if (data is global::Tl.Generated.Py_Timeline_ShapeClip_TlData shape && (uint)shape.Preset <= (uint)count) return;
                    throw new InvalidOperationException($"Choose a Character preset from 0 to {count} on {actor.Transform.name}.");
                }
                if ((type == typeof(MovementClip) || type == typeof(JumpClip)) && entities.HasComponent<DrivingState>(e)) return;
                if ((type == typeof(DashClip) || type == typeof(RollClip) || type == typeof(InteractClip) ||
                    type == typeof(ToggleFlightClip) || type == typeof(HoldJumpClip) || type == typeof(CrouchClip) || type == typeof(LookClip))
                    && entities.HasComponent<PyPlatformerDefinition>(e) && entities.HasComponent<AbilityState>(e)) return;
                throw new InvalidOperationException(data.MenuName + " cannot run on " + actor.Transform.name +
                    ". Check the character's Platformer profile and receiving Timeline.");
            }
            if (!entities.HasComponent<PyBodyDefinition>(e))
                throw new InvalidOperationException(data.MenuName + " needs a body on " + actor.Transform.name + ".");
            var mode = entities.GetComponentData<PyBodyDefinition>(e).Mode;
            bool supported;
            if (type == typeof(PlatformMoveClip) || type == typeof(PlatformRotateClip))
                supported = mode == PyBodyMode.Kinematic && entities.HasComponent<PlatformMotionState>(e);
            else if (type == typeof(ForceClip) || type == typeof(TorqueClip) || type == typeof(ImpulseClip) ||
                type == typeof(AngularImpulseClip) || type == typeof(VelocityChangeClip))
                supported = mode == PyBodyMode.Dynamic && entities.HasComponent<BodyForces>(e);
            else if (type == typeof(GravityClip) || type == typeof(DampingClip) || type == typeof(CollisionClip) ||
                type == typeof(ShapeClip) || type == typeof(ColliderClip) || type == typeof(SurfaceClip) || type == typeof(LayersClip))
            {
                supported = actor.Binding && entities.HasComponent<BodyOptions>(e) &&
                    (mode == PyBodyMode.Dynamic || (type != typeof(GravityClip) && type != typeof(DampingClip)));
                if (type.GetField(nameof(ShapeClip.Preset)) != null)
                {
                    var preset = data.GetType().GetField(nameof(ShapeClip.Preset))?.GetValue(data);
                    if (!(preset is int index) || index < 0 || !entities.HasBuffer<PyTimelinePreset>(e) ||
                        index > entities.GetBuffer<PyTimelinePreset>(e, true).Length)
                        throw new InvalidOperationException("Invalid preset on " + actor.Transform.name + " for " + data.MenuName + ".");
                }
            }
            else supported = false;
            if (!supported) throw new InvalidOperationException(data.MenuName + " cannot run on " + actor.Transform.name +
                ". Check the body mode and add the receiving Timeline to Also Plays.");
        }

        static void WriteActor(BinaryWriter w, PyTimelineSimulation.Actor actor, PyTimelineScene scene, EntityManager entities,
            Pose pose, Dictionary<Entity, int> ids, TlLibrary library, bool extended, bool capsules)
        {
            var e = actor.Entity;
            w.Write(AnimationUtility.CalculateTransformPath(actor.Transform, scene.transform));
            if (entities.HasComponent<PyVehicleDefinition>(e))
            {
                w.Write((byte)4);
                Write(w, pose);
                WriteVehicle(w, entities, e);
            }
            else if (entities.HasComponent<PyCharacterDefinition>(e))
            {
                w.Write((byte)3);
                Write(w, pose);
                WriteCharacter(w, entities, e);
                if (capsules)
                {
                    if (actor.CapsuleRequests)
                    {
                        var slots = entities.GetBuffer<PyCharacterPreset>(e, true);
                        w.Write(slots.Length);
                        foreach (var slot in slots)
                        {
                            w.Write(slot.Radius);
                            w.Write(slot.Height);
                        }
                    }
                    else w.Write(0);
                }
            }
            else
            {
                var b = entities.GetComponentData<PyBodyDefinition>(e);
                w.Write((byte)b.Mode);
                Write(w, b.Pose);
                Write(w, pose);
                WriteShape(w, b);
                w.Write(b.Mass);
                Write(w, b.InitialLinearVelocity);
                Write(w, b.InitialAngularVelocity);
                w.Write(b.LinearDamping);
                w.Write(b.AngularDamping);
                w.Write(b.GravityFactor);
                w.Write(b.ReportTriggers);
                w.Write(b.OverrideMotion);
            }
            w.Write(entities.HasBuffer<TimelineRequest>(e));
            WriteStarts(w, e, entities);
            if (entities.HasBuffer<PyTimelinePreset>(e))
            {
                var presets = entities.GetBuffer<PyTimelinePreset>(e, true);
                w.Write(presets.Length);
                foreach (var slot in presets) WriteShape(w, slot.Definition);
            }
            else w.Write(0);
            if (!entities.HasBuffer<PyContactCue>(e))
            {
                w.Write(0);
                return;
            }
            var cues = entities.GetBuffer<PyContactCue>(e, true);
            w.Write(cues.Length);
            foreach (var cue in cues)
            {
                bool signal = cue.Policy.Action == PyContactAction.Signal;
                ushort id = signal ? (ushort)0 : library.IdOf(cue.Timeline.Asset.ToHash128());
                if (!signal && id == 0) throw new InvalidOperationException("Unregistered contact Timeline on " + actor.Transform.name + ".");
                w.Write(id);
                w.Write(cue.Policy.RequireOther ? ids[cue.OnlyOther] : -1);
                w.Write(cue.Policy.Receiver == PyContactReceiver.Target ? ids[cue.Target] : -1);
                w.Write(cue.Policy.OtherLayers);
                w.Write(cue.Policy.InstanceKey);
                w.Write((byte)cue.Policy.When);
                w.Write((byte)cue.Policy.Contacts);
                w.Write((byte)cue.Policy.Receiver);
                if (extended)
                {
                    w.Write((byte)cue.Policy.Action);
                    w.Write(cue.Policy.SignalId);
                }
            }
        }

        static void WriteVehicle(BinaryWriter w, EntityManager entities, Entity e)
        {
            var d = entities.GetComponentData<PyVehicleDefinition>(e);
            var s = d.Spec;
            var wheels = entities.GetBuffer<PyWheel>(e, true);
            var table = entities.GetBuffer<PyVehicleTable>(e, true);
            if (s.Disabled != 0 || s.FirstWheel != 0 || s.WheelCount != wheels.Length || s.WheelCount < 1 ||
                s.WheelCount > VehicleSimulation.MaxWheelsPerVehicle || s.Substeps < 1 || s.Substeps > 48 ||
                d.LinearDamping < 0 || d.AngularDamping < 0 || s.EngineInertia <= 0 || s.EngineMaxAngularVelocity <= 0 ||
                s.FinalDriveRatio <= 0 || s.VirtualScale <= 0 || d.Mass <= 0 || d.HalfExtents.x <= 0 || d.HalfExtents.y <= 0 || d.HalfExtents.z <= 0 ||
                s.TorqueCurveCount < 1 || s.ForwardGearCount < 1 || s.ReverseGearCount < 1 || s.TorqueCurveStart != 0 ||
                s.ForwardGearStart != s.TorqueCurveCount || s.ReverseGearStart != s.ForwardGearStart + s.ForwardGearCount ||
                s.ReverseGearStart + s.ReverseGearCount != table.Length)
                throw new InvalidOperationException("Expected an active Py chassis with a complete engine and gearbox table.");
            Write(w, d.HalfExtents);
            Write(w, d.CenterOfMass);
            w.Write(d.Filter.BelongsTo);
            w.Write(d.Filter.CollidesWith);
            w.Write(d.Filter.GroupIndex);
            w.Write(d.Mass);
            w.Write(d.LinearDamping);
            w.Write(d.AngularDamping);
            w.Write(s.Substeps);
            Write(w, s.Dimensions);
            w.Write(s.VirtualScale);
            w.Write(s.EngineMaxAngularVelocity);
            w.Write(s.EngineIdleAngularVelocity);
            w.Write(s.EngineMaxTorque);
            w.Write(s.EngineInertia);
            w.Write((byte)s.EngineSpeedSource);
            w.Write(s.EngineStartsOnThrottle);
            w.Write(s.AutomaticTransmission);
            w.Write(s.SwapThrottleAndBrakeInReverse);
            w.Write(s.FinalDriveRatio);
            w.Write(s.ShiftUpAngularVelocity);
            w.Write(s.ShiftDownAngularVelocity);
            w.Write(s.SteerSpeed);
            w.Write(s.SteerSensitivityLowSpeed);
            w.Write(s.SteerSensitivityHighSpeed);
            w.Write(s.SteerSensitivityReferenceSpeed);
            w.Write(s.MaxBrakeTorque);
            w.Write(s.SpeedLimit);
            w.Write(s.DragCoefficient);
            Write(w, s.DragOffset);
            w.Write(s.DownforceCoefficient);
            Write(w, s.DownforceOffset);
            w.Write(s.TorqueCurveCount);
            w.Write(s.ForwardGearCount);
            w.Write(s.ReverseGearCount);
            foreach (var entry in table) w.Write(entry.Value);
            w.Write(wheels.Length);
            foreach (var wheel in wheels)
            {
                var spec = wheel.Spec;
                if (spec.Shape != WheelShapes.Ray || spec.Radius <= 0 || spec.Width <= 0 || spec.Mass <= 0 ||
                    spec.SuspensionMaxLength <= 0 || spec.AxlePair < -1 || spec.AxlePair >= wheels.Length)
                    throw new InvalidOperationException("Use raycast wheels with positive dimensions and a valid axle pair.");
                Write(w, new Pose(spec.SuspensionRotation, spec.SuspensionPosition));
                w.Write(spec.Radius);
                w.Write(spec.Width);
                w.Write(spec.Mass);
                w.Write(spec.SuspensionMaxLength);
                w.Write(spec.SpringStiffness);
                w.Write(spec.SpringDamping);
                w.Write(spec.AntiRollStiffness);
                w.Write(spec.Friction.PeakSlip);
                w.Write(spec.Friction.PeakGrip);
                w.Write(spec.Friction.TailSlip);
                w.Write(spec.Friction.TailGrip);
                w.Write(spec.FrictionCircleStrength);
                w.Write(spec.AxlePair);
                w.Write(spec.MaxSteerAngle);
                w.Write(spec.Ackermann);
                w.Write(spec.MotorShare);
                w.Write(spec.BrakeShare);
                w.Write(spec.HandbrakeShare);
                w.Write(spec.SpinResistanceTorque);
                w.Write(spec.Filter.BelongsTo);
                w.Write(spec.Filter.CollidesWith);
                w.Write(spec.Filter.GroupIndex);
            }
        }

        static void WriteCharacter(BinaryWriter w, EntityManager entities, Entity e)
        {
            var definition = entities.GetComponentData<PyCharacterDefinition>(e);
            var control = entities.GetComponentData<PyCharacterControl>(e);
            w.Write(definition.Radius);
            w.Write(definition.Height);
            w.Write(definition.Filter.BelongsTo);
            w.Write(definition.Filter.CollidesWith);
            w.Write(definition.Filter.GroupIndex);
            Write(w, control.Gravity);
            w.Write(definition.Properties.EvaluateGrounding);
            w.Write(definition.Properties.SnapToGround);
            w.Write(definition.Properties.GroundSnappingDistance);
            w.Write(definition.Properties.EnhancedGroundPrecision);
            w.Write(definition.Properties.MaxGroundedSlopeDotProduct);
            w.Write(definition.Properties.DetectMovementCollisions);
            w.Write(definition.Properties.DecollideFromOverlaps);
            w.Write(definition.Properties.ProjectVelocityOnInitialOverlaps);
            w.Write(definition.Properties.MaxContinuousCollisionsIterations);
            w.Write(definition.Properties.MaxOverlapDecollisionIterations);
            w.Write(definition.Properties.DiscardMovementWhenExceedMaxIterations);
            w.Write(definition.Properties.KillVelocityWhenExceedMaxIterations);
            w.Write(definition.Properties.DetectObstructionsForParentBodyMovement);
            w.Write(definition.Properties.SimulateDynamicBody);
            w.Write(definition.Properties.Mass);
            w.Write(control.Control.RotationSharpness);
            w.Write(control.Control.GroundMaxSpeed);
            w.Write(control.Control.GroundedMovementSharpness);
            w.Write(control.Control.AirAcceleration);
            w.Write(control.Control.AirMaxSpeed);
            w.Write(control.Control.AirDrag);
            w.Write(control.Control.JumpSpeed);
            w.Write(control.Control.PreventAirAccelerationAgainstUngroundedHits);
            w.Write(control.Control.RotateWithParent);
            w.Write(control.Steps.StepHandling);
            w.Write(control.Steps.MaxStepHeight);
            w.Write(control.Steps.ExtraStepChecksDistance);
            w.Write(control.Steps.CharacterWidthForStepGroundingCheck);
            w.Write(control.Steps.PreventGroundingWhenMovingTowardsNoGrounding);
            w.Write(control.Steps.HasMaxDownwardSlopeChangeAngle);
            w.Write(control.Steps.MaxDownwardSlopeChangeAngle);
            w.Write(control.Steps.ConstrainVelocityToGroundPlane);
            bool hasProfile = entities.HasComponent<PyPlatformerDefinition>(e);
            w.Write(hasProfile);
            if (!hasProfile) return;
            var profile = entities.GetComponentData<PyPlatformerDefinition>(e);
            w.Write(profile.CrouchHeight);
            w.Write((ushort)profile.Settings.Abilities);
            w.Write(profile.Settings.GroundMaxSpeed);
            w.Write(profile.Settings.GroundSharpness);
            w.Write(profile.Settings.CrouchMaxSpeed);
            w.Write(profile.Settings.AirAcceleration);
            w.Write(profile.Settings.AirMaxSpeed);
            w.Write(profile.Settings.AirDrag);
            w.Write(profile.Settings.RotationSharpness);
            w.Write(profile.Settings.UpSharpness);
            w.Write(profile.Settings.Radius);
            w.Write(profile.Settings.CenterHeight);
            w.Write(profile.Settings.JumpSpeed);
            w.Write(profile.Settings.AirJumpSpeed);
            w.Write(profile.Settings.HeldJumpAcceleration);
            w.Write(profile.Settings.MaxHeldJumpTime);
            w.Write(profile.Settings.CoyoteTime);
            w.Write(profile.Settings.JumpBufferTime);
            w.Write(profile.Settings.AirJumps);
            w.Write(profile.Settings.AirDashes);
            w.Write(profile.Settings.ClimbTag);
            w.Write(profile.Settings.JumpPadTag);
            w.Write(profile.Settings.DashSpeed);
            w.Write(profile.Settings.DashDuration);
            w.Write(profile.Settings.DashCooldown);
            w.Write(profile.Settings.DashEndSpeed);
            w.Write(profile.Settings.WallRunMinSpeed);
            w.Write(profile.Settings.WallRunMaxTime);
            w.Write(profile.Settings.WallRunGravityFactor);
            w.Write(profile.Settings.WallRunVerticalDrag);
            w.Write(profile.Settings.WallReach);
            w.Write(profile.Settings.WallMaxUpDot);
            w.Write(profile.Settings.WallJumpOut);
            w.Write(profile.Settings.WallJumpUp);
            w.Write(profile.Settings.WallCooldown);
            w.Write(profile.Settings.LedgeHandHeight);
            w.Write(profile.Settings.LedgeAbove);
            w.Write(profile.Settings.LedgeBelow);
            w.Write(profile.Settings.LedgeReach);
            w.Write(profile.Settings.LedgeInset);
            w.Write(profile.Settings.LedgeMaxRiseSpeed);
            w.Write(profile.Settings.LedgeClimbSpeed);
            w.Write(profile.Settings.LedgeMinHang);
            w.Write(profile.Settings.ClimbSpeed);
            w.Write(profile.Settings.ClimbReach);
            w.Write(profile.Settings.ClimbJumpOut);
            w.Write(profile.Settings.ClimbJumpUp);
            w.Write(profile.Settings.SwimMaxSpeed);
            w.Write(profile.Settings.SwimSharpness);
            w.Write(profile.Settings.SwimUpSpeed);
            w.Write(profile.Settings.SwimDrag);
            w.Write(profile.Settings.Buoyancy);
            w.Write(profile.Settings.SubmergeDepth);
            w.Write(profile.Settings.SwimSurfaceDepth);
            w.Write(profile.Settings.SwimJumpSpeed);
            w.Write(profile.Settings.SwimJumpDepth);
            w.Write(profile.Settings.FlyMaxSpeed);
            w.Write(profile.Settings.FlySharpness);
            w.Write(profile.Settings.JumpPadSpeed);
            w.Write(profile.Settings.RopeRange);
            w.Write(profile.Settings.RopeAirAcceleration);
            w.Write(profile.Settings.RopeJumpSpeed);
            w.Write(profile.Settings.GlideFallSpeed);
            w.Write(profile.Settings.GlideSpeed);
            w.Write(profile.Settings.GlideSharpness);
            w.Write(profile.Settings.GlideTurnRate);
            w.Write(profile.Settings.GlideGravityFactor);
            w.Write(profile.Settings.GlideBrake);
            w.Write(profile.Settings.RollSpeed);
            w.Write(profile.Settings.RollDuration);
            w.Write(profile.Settings.RollCooldown);
            w.Write(profile.Settings.RollFriction);
            w.Write(profile.Settings.RollMaxSpeed);
            w.Write(profile.Settings.RollTurnRate);
            w.Write(profile.Settings.ShimmySpeed);
            w.Write(profile.Settings.ShimmyLead);
            w.Write(profile.Settings.ShimmyMinNormalDot);
        }

        static void WriteStarts(BinaryWriter w, Entity e, EntityManager entities)
        {
            var starts = new List<(ushort Id, ushort At)>();
            if (entities.HasComponent<TlPlayOnAwake>(e))
            {
                var set = entities.GetBuffer<TlTimelineSet>(e, true);
                var start = entities.GetComponentData<TlPlayOnAwake>(e);
                if (start.Slot >= 0) starts.Add((set[start.Slot].Id, start.At));
                if (entities.HasBuffer<TlAlsoPlayOnAwake>(e))
                    foreach (var also in entities.GetBuffer<TlAlsoPlayOnAwake>(e, true)) starts.Add((set[also.Slot].Id, 0));
            }
            w.Write(starts.Count);
            foreach (var start in starts)
            {
                if (start.Id == 0) throw new InvalidOperationException("Unregistered Timeline on " + e + ".");
                w.Write(start.Id);
                w.Write(start.At);
            }
        }

        static List<(PyTimelineSimulation.Actor Owner, PyJoint Link)> ReadJoints(PyTimelineScene scene, EntityManager entities)
        {
            var sources = scene.GetComponentsInChildren<PyJointAuthoring>().ToDictionary(j => j.gameObject.GetEntityId());
            using var query = entities.CreateEntityQuery(ComponentType.ReadOnly<PyJoint>(), ComponentType.ReadOnly<EntityGuid>());
            using var rows = query.ToEntityArray(Allocator.Temp);
            if (rows.Length != sources.Count) throw new InvalidOperationException("One or more scene joints failed to bake.");
            var result = new List<(PyTimelineSimulation.Actor Owner, PyJoint Link)>();
            foreach (var e in rows)
            {
                var guid = entities.GetComponentData<EntityGuid>(e);
                if (!sources.TryGetValue(guid.OriginatingEntityId, out var source))
                    throw new InvalidOperationException("Cannot map a baked Py joint to its authoring component.");
                var owner = new PyTimelineSimulation.Actor { Entity = e, Transform = source.transform };
                result.Add((owner, entities.GetComponentData<PyJoint>(e)));
            }
            return result;
        }

        static PyJointOrder JointOrder(PyJoint link, Dictionary<Entity, int> ids)
        {
            if (!ids.TryGetValue(link.BodyA, out int a) || !ids.TryGetValue(link.BodyB, out int b) || a == b)
                throw new InvalidOperationException("A joint must connect two different baked bodies in this scene.");
            return new PyJointOrder(link, a, b);
        }

        static void WriteJoint(BinaryWriter w, Entity owner, PyJoint link, EntityManager entities, Dictionary<Entity, int> ids)
        {
            bool shared = ids.TryGetValue(owner, out var row);
            w.Write(shared ? row : -1);
            if (!shared) WriteStarts(w, owner, entities);
            var key = JointOrder(link, ids);
            w.Write(key.BodyA);
            w.Write(key.BodyB);
            var j = link.Constraint;
            w.Write((byte)j.Type);
            w.Write(j.Enabled);
            w.Write(j.EnableLimit);
            w.Write(j.EnableMotor);
            w.Write(j.EnableDrive);
            Write(w, j.FrameA);
            Write(w, j.FrameB);
            w.Write(j.MinDistance);
            w.Write(j.MaxDistance);
            w.Write(j.LowerAngle);
            w.Write(j.UpperAngle);
            w.Write(j.MotorSpeed);
            w.Write(j.MaxMotorTorque);
            w.Write(j.BreakImpulse);
            w.Write(j.Drive.TargetPosition);
            w.Write(j.Drive.Stiffness);
            w.Write(j.Drive.Damping);
            w.Write(j.Drive.MaxForce);
        }

        static void WriteShape(BinaryWriter w, PyBodyDefinition b)
        {
            w.Write((byte)b.Shape);
            Write(w, b.Center);
            Write(w, b.Size);
            w.Write(b.Filter.BelongsTo);
            w.Write(b.Filter.CollidesWith);
            w.Write(b.Filter.GroupIndex);
            w.Write(b.Material.Friction);
            w.Write(b.Material.Restitution);
            w.Write((byte)b.Material.FrictionCombine);
            w.Write((byte)b.Material.RestitutionCombine);
            w.Write((byte)b.Material.Response);
            w.Write(b.Material.CustomTags);
        }

        static void Write(BinaryWriter w, Pose p)
        {
            Write(w, p.pos);
            w.Write(p.rot.x);
            w.Write(p.rot.y);
            w.Write(p.rot.z);
            w.Write(p.rot.w);
        }

        static void Write(BinaryWriter w, V3 v)
        {
            w.Write(v.x);
            w.Write(v.y);
            w.Write(v.z);
        }

        static void Publish(string path, byte[] bytes, byte[] rig)
        {
            var library = Path.GetFullPath(path);
            var output = Path.ChangeExtension(library, ".pyrig");
            var directory = Path.GetDirectoryName(library);
            Directory.CreateDirectory(directory);
            var prefix = Path.Combine(directory, ".pyrig-" + Guid.NewGuid().ToString("N"));
            var backup = prefix + ".backup";
            try
            {
                File.WriteAllBytes(prefix + ".tlib", bytes);
                File.WriteAllBytes(prefix + ".pyrig", rig);
                bool replacing = File.Exists(library);
                if (replacing) File.Replace(prefix + ".tlib", library, backup);
                else File.Move(prefix + ".tlib", library);
                try
                {
                    if (File.Exists(output)) File.Replace(prefix + ".pyrig", output, null);
                    else File.Move(prefix + ".pyrig", output);
                }
                catch
                {
                    if (replacing) File.Replace(backup, library, null);
                    else File.Delete(library);
                    throw;
                }
                if (replacing) File.Delete(backup);
            }
            finally
            {
                File.Delete(prefix + ".tlib");
                File.Delete(prefix + ".pyrig");
            }
        }
    }
}
