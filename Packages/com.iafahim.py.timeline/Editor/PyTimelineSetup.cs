using System;
using System.Collections.Generic;
using System.IO;
using Py.Unity;
using Py.Vehicles;
using Tl.Generated;
using Tl.Unity;
using Tl.Unity.Editor;
using Unity.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;
using Float3 = Tl.Mathematics.float3;

namespace Py.Timeline
{
    public static class PyTimelineSetup
    {
        const string Action = "Create Physics Timeline";

        [MenuItem("CONTEXT/PyBodyAuthoring/" + Action)]
        static void FromBody(MenuCommand command) => CreateFor(((PyBodyAuthoring)command.context).gameObject);

        [MenuItem("CONTEXT/PyCharacterAuthoring/" + Action)]
        static void FromCharacter(MenuCommand command) => CreateFor(((PyCharacterAuthoring)command.context).gameObject);

        [MenuItem("CONTEXT/PyVehicleAuthoring/" + Action)]
        static void FromVehicle(MenuCommand command) => CreateFor(((PyVehicleAuthoring)command.context).gameObject);

        [MenuItem("GameObject/py/" + Action, false, 10)]
        [MenuItem("Studio/py/" + Action)]
        static void FromSelection()
        {
            if (Selection.gameObjects.Length != 1)
            {
                EditorUtility.DisplayDialog(Action, "Select a single py Body, Character, Vehicle or primitive in the Hierarchy.", "OK");
                return;
            }
            CreateFor(Selection.activeGameObject);
        }

        static void CreateFor(GameObject actor)
        {
            var problem = BlockedReason(actor);
            if (problem != null)
            {
                EditorUtility.DisplayDialog(Action, problem, "OK");
                return;
            }
            string file = actor.name;
            foreach (var c in Path.GetInvalidFileNameChars()) file = file.Replace(c, '_');
            string placement = !actor.transform.parent && !actor.GetComponent<PyWorldAuthoring>()
                ? "The selected object will be grouped under a new py Timeline Scene. "
                : "The existing hierarchy will stay in place. ";
            string starter = actor.GetComponent<PyCharacterAuthoring>() ? "Movement uses the existing Character asset." :
                actor.GetComponent<PyVehicleAuthoring>() ? "Acceleration uses the existing Vehicle asset." :
                "A missing py Body asset will be created beside this Timeline.";
            string path = EditorUtility.SaveFilePanelInProject(Action, file + " Physics", "playable",
                placement + starter + " Missing World Settings will be saved beside this Timeline.");
            if (string.IsNullOrEmpty(path)) return;
            if (!TryCreate(actor, path, out var director, out var error))
            {
                EditorUtility.DisplayDialog(Action, error, "OK");
                return;
            }
            Selection.activeGameObject = actor;
            TimelineEditor.GetOrCreateWindow().SetTimeline(director);
            string next = actor.scene.isSubScene ? "Save this SubScene to bake it." :
                "For ECS playback, put the whole py Timeline Scene hierarchy in an open SubScene.";
            var scene = actor.GetComponentInParent<PyTimelineScene>();
            string preview = scene && scene.isActiveAndEnabled && scene.Preview ? "Scrub the new Timeline to preview the motion." :
                "Enable the py Timeline Scene component and Preview to scrub this Timeline.";
            string ground = actor.GetComponent<PyVehicleAuthoring>() ? "Put a static py Body below the wheels in this Timeline Scene." :
                actor.GetComponent<PyCharacterAuthoring>() ? "Place the character’s feet on a py Body in this Timeline Scene." :
                "Put reacting py bodies under the same py Timeline Scene.";
            Debug.Log(preview + " " + ground + " " + next + " Undo restores the hierarchy and keeps the new assets.", actor);
        }

        public static string BlockedReason(GameObject actor)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Exit Play Mode before creating a Physics Timeline.";
            if (!actor) return "Select a py Body, Character, Vehicle or primitive in the Hierarchy.";
            if (EditorUtility.IsPersistent(actor) || PrefabStageUtility.GetPrefabStage(actor) != null)
                return "Select a prefab instance in a scene or open SubScene. This command leaves the prefab asset unchanged.";
            if (!actor.scene.IsValid() || !actor.scene.isLoaded || actor.GetComponent<SubScene>())
                return "Open the SubScene for editing and select the actor inside it.";
            if (!actor.activeInHierarchy) return "Enable this object and its parents so the Timeline can preview it.";
            if (actor.TryGetComponent<PlayableDirector>(out var director) && (director.playableAsset || actor.GetComponents<PlayableDirector>().Length > 1))
                return "This object already has a Timeline or multiple directors. Open its existing Timeline and add a Physics track, or choose another body.";
            var body = actor.GetComponent<PyBodyAuthoring>();
            var character = actor.GetComponent<PyCharacterAuthoring>();
            var vehicle = actor.GetComponent<PyVehicleAuthoring>();
            bool controller = character || vehicle;
            if (actor.TryGetComponent<PyContactCueAuthoring>(out var cue) && cue.Sensor)
                return "A contact Sensor already owns this physics body. Choose a separate actor.";
            if (controller)
            {
                if (body || (character && vehicle)) return "Keep only one py Body, Character or Vehicle on this object.";
                if (director && !director.enabled) return "Enable the Playable Director before adding a Timeline.";
                if (actor.GetComponent<PyWorldAuthoring>()) return "Use a stationary py World above this moving actor.";
                if (cue && cue.Problem() is string issue) return "Contact Timeline. " + issue;
                var problem = character ? CharacterProblem(character) : VehicleProblem(vehicle);
                if (problem != null) return problem;
                foreach (var child in actor.GetComponentsInChildren<Transform>(true))
                    if (child != actor.transform && (HasActor(child) || child.GetComponent<SubScene>() || child.GetComponent<PyWorldAuthoring>()))
                        return "Keep visual children on this actor and place other physics actors under the stationary py World.";
                for (var parent = actor.transform.parent; parent; parent = parent.parent)
                    if (HasActor(parent)) return "Place this controller beside the other physics actor under a stationary py World.";
            }
            else if (!body && !actor.GetComponent<MeshFilter>() && !actor.GetComponent<Collider>())
                return "Select a primitive or add a py Body, Character or Vehicle first.";
            if (body && body.Body && body.Body.Mode == PyBodyMode.Static)
                return "Static bodies stay fixed. Choose a Dynamic body for Impulse or a Kinematic body for Move. Duplicate a shared asset before changing its Mode.";
            if (body && body.Body && body.Body.Mode == PyBodyMode.Dynamic && (!float.IsFinite(body.Body.Mass) || body.Body.Mass <= 0f))
                return "Set a positive finite mass on this py Body before adding an Impulse.";
            PyWorldAuthoring world = null;
            foreach (var root in actor.scene.GetRootGameObjects())
                foreach (var candidate in root.GetComponentsInChildren<PyWorldAuthoring>(true))
                {
                    if (world) return "Keep one py World in this scene before creating a Physics Timeline.";
                    world = candidate;
                }
            if (world && !actor.transform.IsChildOf(world.transform))
                return $"Place this actor under the existing py World '{world.name}' in the same scene. Include any bodies that should react under that root.";
            if (controller && world && !world.enabled) return "Enable the py World before creating a Physics Timeline.";
            if (!controller && !world && !actor.transform.parent && actor.transform.childCount != 0)
                return "Place this hierarchy under a stationary py World root first. The setup keeps your existing children and parenting intact.";
            if (!world && actor.transform.parent && PrefabUtility.IsPartOfPrefabInstance(actor.transform.root.gameObject))
                return "Place the prefab instance under a stationary py World root in this scene first.";
            return null;
        }

        static bool HasActor(Transform target) =>
            target.GetComponent<PyBodyAuthoring>() || target.GetComponent<PyCharacterAuthoring>() ||
            target.GetComponent<PyVehicleAuthoring>() || target.GetComponent<PyContactCueAuthoring>();

        static bool Positive(float value) => float.IsFinite(value) && value > 0f;

        static string CharacterProblem(PyCharacterAuthoring source)
        {
            if (!source.enabled) return "Enable the py Character before adding Movement.";
            var character = source.Character;
            if (!character) return "Assign a py Character asset before adding Movement.";
            if (!Positive(character.Radius) || !Positive(character.Height) || !Positive(character.Mass))
                return "Set a positive finite radius, height and mass on the Character asset.";
            return null;
        }

        static string VehicleProblem(PyVehicleAuthoring source)
        {
            if (!source.enabled) return "Enable the py Vehicle before adding Acceleration.";
            var car = source.Vehicle;
            if (!car) return "Assign a py Vehicle asset before adding Acceleration.";
            if (car.Wheels == null || car.Wheels.Length == 0 || car.Wheels.Length > VehicleSimulation.MaxWheelsPerVehicle)
                return $"Assign 1 to {VehicleSimulation.MaxWheelsPerVehicle} wheels on the Vehicle asset.";
            if (car.TorqueCurve == null || car.TorqueCurve.Length == 0 || car.ForwardGears == null || car.ForwardGears.Length == 0 ||
                Array.Exists(car.TorqueCurve, value => !float.IsFinite(value)) || Array.Exists(car.ForwardGears, value => !Positive(value)))
                return "Assign a finite torque curve and positive forward gears on the Vehicle asset.";
            if (!Positive(car.Mass) || !Positive(car.Size.x) || !Positive(car.Size.y) || !Positive(car.Size.z))
                return "Set a positive finite mass and chassis size on the Vehicle asset.";
            if (!Positive(car.WheelRadius) || !Positive(car.WheelWidth) || !Positive(car.WheelMass) || !Positive(car.SuspensionLength))
                return "Set positive wheel dimensions, mass and suspension length on the Vehicle asset.";
            foreach (var wheel in car.Wheels)
                if (wheel.AxlePair < -1 || wheel.AxlePair >= car.Wheels.Length)
                    return "Choose a valid axle pair or -1 for an unpaired wheel.";
            if (!Positive(car.EngineMaxTorque) || !Array.Exists(car.TorqueCurve, Positive) ||
                !Array.Exists(car.Wheels, wheel => Positive(wheel.MotorShare)))
                return "Acceleration needs engine torque and a positive Motor Share on a driven wheel.";
            return source.TryGetComponent<PyWheelVisuals>(out var visuals) && visuals.enabled ? visuals.Problem(car) : null;
        }

        public static bool TryCreate(GameObject actor, string path, out PlayableDirector director, out string error)
        {
            director = null;
            error = BlockedReason(actor);
            if (error != null) return false;
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !path.EndsWith(".playable", StringComparison.OrdinalIgnoreCase) || path.Contains("/../") || path.Contains("\\") ||
                !AssetDatabase.IsValidFolder(Path.GetDirectoryName(path)?.Replace('\\', '/')) ||
                File.Exists(path) || File.Exists(path + ".meta") || AssetDatabase.LoadMainAssetAtPath(path))
            {
                error = "Choose an unused .playable file name in an existing Assets folder.";
                return false;
            }
            string stem = path.Substring(0, path.Length - ".playable".Length);
            var made = new List<Object>();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Action);
            try
            {
                var body = actor.GetComponent<PyBodyAuthoring>();
                var character = actor.GetComponent<PyCharacterAuthoring>();
                var vehicle = actor.GetComponent<PyVehicleAuthoring>();
                bool controller = character || vehicle;
                var source = body ? body.Body : null;
                if (!controller && !source)
                {
                    source = ScriptableObject.CreateInstance<PyBodyAsset>();
                    FitPrimitive(actor, source);
                    Save(source, AssetDatabase.GenerateUniqueAssetPath(stem + " Body.asset"), made);
                }
                var world = actor.GetComponentInParent<PyWorldAuthoring>();
                var settings = world ? world.Settings : null;
                if (!settings)
                {
                    settings = ScriptableObject.CreateInstance<PyWorldAsset>();
                    Save(settings, AssetDatabase.GenerateUniqueAssetPath(stem + " World Settings.asset"), made);
                }
                var timeline = TlTimelines.CreateAsset();
                Save(timeline, path, made);
                AddStarter(timeline, source, character, vehicle);
                if (!world)
                {
                    var root = actor.transform.root.gameObject;
                    if (root == actor)
                    {
                        root = new GameObject("py Timeline Scene");
                        if (root.scene != actor.scene) SceneManager.MoveGameObjectToScene(root, actor.scene);
                        Undo.RegisterCreatedObjectUndo(root, Action);
                        Undo.SetTransformParent(actor.transform, root.transform, Action);
                    }
                    world = Undo.AddComponent<PyWorldAuthoring>(root);
                }
                if (!world.Settings)
                {
                    Undo.RecordObject(world, Action);
                    world.Settings = settings;
                    Record(world);
                }
                if (!world.GetComponent<PyTimelineScene>()) Undo.AddComponent<PyTimelineScene>(world.gameObject);
                if (!controller)
                {
                    if (!body) body = Undo.AddComponent<PyBodyAuthoring>(actor);
                    if (!body.Body)
                    {
                        Undo.RecordObject(body, Action);
                        body.Body = source;
                        Record(body);
                    }
                    if (!actor.GetComponent<PyTimelinePresets>()) Undo.AddComponent<PyTimelinePresets>(actor);
                }
                director = actor.GetComponent<PlayableDirector>();
                if (!director)
                {
                    director = Undo.AddComponent<PlayableDirector>(actor);
                    director.playOnAwake = true;
                }
                Undo.RecordObject(director, Action);
                if (controller) director.playOnAwake = true;
                director.playableAsset = timeline;
                Record(director);
                Undo.FlushUndoRecordObjects();
                EditorSceneManager.MarkSceneDirty(actor.scene);
                Undo.CollapseUndoOperations(group);
                Undo.IncrementCurrentGroup();
                return true;
            }
            catch (Exception exception)
            {
                Undo.RevertAllDownToGroup(group);
                foreach (var asset in made)
                {
                    var created = AssetDatabase.GetAssetPath(asset);
                    if (!string.IsNullOrEmpty(created) && AssetDatabase.LoadMainAssetAtPath(created) == asset)
                        AssetDatabase.DeleteAsset(created);
                }
                director = null;
                error = "Could not create the Physics Timeline. " + exception.Message;
                return false;
            }
        }

        static void Record(Component component)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(component))
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        static void Save(ScriptableObject asset, string path, List<Object> made)
        {
            if (string.IsNullOrEmpty(path) || File.Exists(path) || File.Exists(path + ".meta"))
                throw new IOException("Choose a new asset path for " + path);
            AssetDatabase.CreateAsset(asset, path);
            if (!AssetDatabase.Contains(asset)) throw new IOException("Unity could not save " + path);
            made.Add(asset);
        }

        static void AddStarter(TimelineAsset timeline, PyBodyAsset source, PyCharacterAuthoring character, PyVehicleAuthoring vehicle)
        {
            bool move = source && source.Mode == PyBodyMode.Kinematic;
            TlClipData data;
            if (character) data = new Py_Timeline_MovementClip_TlData { Forward = 1f };
            else if (vehicle) data = new Py_Timeline_AccelerationClip_TlData { Throttle = 1f };
            else if (move)
                data = new Py_Timeline_PlatformMoveClip_TlData
                {
                    ToOffset = new Float3(3f, 0f, 0f), Hold = true, UseCurve = true,
                    Ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f)
                };
            else
                data = new Py_Timeline_ImpulseClip_TlData { NewtonSeconds = new Float3(3f * source.Mass, 6f * source.Mass, 0f) };
            var track = timeline.CreateTrack<TlTrack>(null, data.MenuName);
            track.Template = data.CreateDefault();
            var clip = track.CreateClip<TlClip>();
            clip.start = move ? 0d : 0.1d;
            clip.duration = move || character || vehicle ? 1.5d : 0.1d;
            ((TlClip)clip.asset).Data = data;
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = 2d;
            EditorUtility.SetDirty(clip.asset);
            EditorUtility.SetDirty(track);
            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssetIfDirty(timeline);
            Undo.ClearUndo(clip.asset);
            Undo.ClearUndo(track);
            Undo.ClearUndo(timeline);
        }

        static void FitPrimitive(GameObject actor, PyBodyAsset asset)
        {
            var mesh = actor.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            if (actor.TryGetComponent<SphereCollider>(out var sphere))
            {
                asset.Shape = PyShapeKind.Sphere;
                asset.Center = sphere.center;
                asset.Radius = sphere.radius;
            }
            else if (mesh && mesh.name == "Cylinder")
            {
                asset.Shape = PyShapeKind.Cylinder;
                asset.Center = mesh.bounds.center;
                asset.Radius = Mathf.Max(mesh.bounds.extents.x, mesh.bounds.extents.z);
                asset.Height = mesh.bounds.size.y;
            }
            else if (actor.TryGetComponent<CapsuleCollider>(out var capsule) && capsule.direction == 1)
            {
                asset.Shape = PyShapeKind.Capsule;
                asset.Center = capsule.center;
                asset.Radius = capsule.radius;
                asset.Height = capsule.height;
            }
            else if (actor.TryGetComponent<BoxCollider>(out var box))
            {
                asset.Center = box.center;
                asset.BoxSize = box.size;
            }
            else if (mesh)
            {
                asset.Center = mesh.bounds.center;
                asset.BoxSize = Vector3.Max(mesh.bounds.size, Vector3.one * 0.01f);
            }
        }
    }
}
