#if UNITY_ANDROID && STUDIO_PHONE_FIELDS
using System;
using Gi.Entities;
using Gi.Entities.Samples.Read;
using Gi.Entities.Samples.Stealth;
using Gi.Entities.Samples.Territory;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Phone.Fields
{
    public sealed class PhoneFieldView : MonoBehaviour
    {
        static readonly Color32 Sky = new(63, 199, 255, 255);
        static readonly Color32 Red = new(255, 89, 71, 255);
        static readonly Color32 Paper = new(251, 248, 224, 255);
        static readonly Color32 Yellow = new(255, 226, 78, 255);
        static readonly Color32 Aqua = new(119, 255, 222, 255);

        Camera view;
        World world;
        EntityManager manager;
        EntityQuery actors;
        EntityQuery guards;
        EntityQuery emitters;
        FieldMarkers marks;
        Label hint;
        Button cycle;
        Gamepad pad;
        MonoBehaviour readout;
        Entity muted;
        Entity[] sources;
        int next;
        string sample;
        float refresh;
        bool originalCells;
        bool focused = true;
        bool moving;
        bool running;
        bool reported;
        bool active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Enter;
            SceneManager.sceneLoaded += Enter;
        }

        static void Enter(Scene scene, LoadSceneMode mode)
        {
            if (scene.buildIndex <= 0 || mode != LoadSceneMode.Single) return;
            var host = FindAnyObjectByType<PhoneLauncher>();
            if (host == null || host.SquareFields == null || Array.IndexOf(host.SquareFields, scene.buildIndex) < 0) return;
            var camera = Camera.main;
            if (camera != null) camera.gameObject.AddComponent<PhoneFieldView>().Bind(host, camera, scene.name);
        }

        void Bind(PhoneLauncher host, Camera camera, string nameOfScene)
        {
            view = camera;
            sample = nameOfScene;
            world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated) return;
            active = true;
            manager = world.EntityManager;
            originalCells = GiDebugConfig.DrawCells.Data;
            GiDebugConfig.DrawCells.Data = true;
            if (sample == "Crowd")
            {
                Debug.Log($"PHONE field {sample} cells={GiDebugConfig.DrawCells.Data}");
                return;
            }
            if (host.Menu == null) return;
            var root = host.Menu.rootVisualElement;
            switch (sample)
            {
                case "Read":
                    actors = Positions<ReadMote>();
                    break;
                case "Territory":
                    actors = Positions<TerritoryBanner>();
                    emitters = manager.CreateEntityQuery(ComponentType.ReadOnly<GiEmitter>());
                    cycle = new Button(SwitchEmitter) { text = "Pause a source" };
                    cycle.style.position = Position.Absolute;
                    cycle.style.alignSelf = Align.Center;
                    cycle.style.width = 270;
                    cycle.style.height = 54;
                    cycle.style.bottom = 24;
                    cycle.SetEnabled(false);
                    root.Add(cycle);
                    break;
                case "Stealth":
                    actors = Positions<StealthPlayer>();
                    guards = Positions<StealthGuard>();
                    break;
                default:
                    return;
            }

            marks = new FieldMarkers();
            root.Insert(0, marks);
            hint = new Label { pickingMode = PickingMode.Ignore };
            hint.style.position = Position.Absolute;
            hint.style.alignSelf = Align.Center;
            hint.style.backgroundColor = (Color)new Color32(14, 26, 40, 244);
            hint.style.color = (Color)Paper;
            hint.style.fontSize = 21;
            hint.style.letterSpacing = 0;
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hint.style.height = 50;
            hint.style.top = 14;
            hint.style.paddingLeft = hint.style.paddingRight = 20;
            hint.style.borderBottomLeftRadius = hint.style.borderBottomRightRadius = 14;
            hint.style.borderTopLeftRadius = hint.style.borderTopRightRadius = 14;
            root.Add(hint);
        }

        EntityQuery Positions<T>() where T : unmanaged, IComponentData =>
            manager.CreateEntityQuery(ComponentType.ReadOnly<LocalTransform>(), ComponentType.ReadOnly<T>());

        void LateUpdate()
        {
            if (marks == null || !world.IsCreated) return;
            if (readout == null && sample != "Read")
            {
                readout = sample == "Stealth" ? FindAnyObjectByType<StealthReadout>() : FindAnyObjectByType<TerritoryReadout>();
                if (readout != null) readout.enabled = false;
            }

            marks.ClearPoints();
            using var transforms = actors.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            bool update = Time.unscaledTime >= refresh;
            switch (sample)
            {
                case "Read": Read(transforms, update); break;
                case "Territory": Territory(transforms, update); break;
                case "Stealth": Stealth(transforms, update); break;
            }
            if (update)
            {
                var safe = Screen.safeArea;
                float scale = 720f / Mathf.Max(1, Mathf.Min(safe.width, safe.height));
                hint.style.top = 14 + (Screen.height - safe.yMax) * scale;
                if (cycle != null) cycle.style.bottom = 24 + safe.yMin * scale;
                refresh = Time.unscaledTime + .2f;
            }
            if (!reported && marks.Count > 0)
            {
                Debug.Log($"PHONE field {sample} markers={marks.Count} cells={GiDebugConfig.DrawCells.Data}");
                reported = true;
            }
            marks.MarkDirtyRepaint();
        }

        void Read(NativeArray<LocalTransform> transforms, bool update)
        {
            using var motes = actors.ToComponentDataArray<ReadMote>(Allocator.Temp);
            int lit = 0;
            for (int i = 0; i < motes.Length; i++)
            {
                bool signal = motes[i].Field > 0;
                if (signal) lit++;
                marks.Place(view, transforms[i].Position, signal ? Yellow : Aqua, signal ? 4.5f : 3f);
            }
            if (update) hint.text = $"{lit} of {motes.Length} motes in range  ·  Yellow marks a signal";
        }

        void Territory(NativeArray<LocalTransform> transforms, bool update)
        {
            if (sources == null && !emitters.IsEmpty)
            {
                using var live = emitters.ToEntityArray(Allocator.Temp);
                sources = live.ToArray();
                cycle.SetEnabled(true);
            }
            using var banners = actors.ToComponentDataArray<TerritoryBanner>(Allocator.Temp);
            int red = 0, blue = 0;
            for (int i = 0; i < banners.Length; i++)
            {
                var value = banners[i].Strength;
                if (value > 3) red++;
                if (value < -3) blue++;
                marks.Place(view, transforms[i].Position, value < -3 ? Sky : value > 3 ? Red : Paper, 5);
            }
            if (update) hint.text = $"Red {red}   ·   Blue {blue}   ·   Border {banners.Length - red - blue}";
        }

        void RestoreEmitter()
        {
            if (muted != Entity.Null && manager.HasComponent<GiEmitter>(muted))
                manager.SetComponentEnabled<GiEmitter>(muted, true);
            muted = Entity.Null;
        }

        void SwitchEmitter()
        {
            if (sources == null || !world.IsCreated) return;
            RestoreEmitter();
            if (next == sources.Length)
            {
                next = 0;
                cycle.text = "Pause a source";
                return;
            }
            var target = sources[next++];
            if (!manager.HasComponent<GiEmitter>(target) || !manager.IsComponentEnabled<GiEmitter>(target)) return;
            muted = target;
            manager.SetComponentEnabled<GiEmitter>(target, false);
            cycle.text = next < sources.Length ? $"Paused {next}  ·  Next source" : "Restore all";
        }

        void Stealth(NativeArray<LocalTransform> transforms, bool update)
        {
            using var sentries = guards.ToEntityArray(Allocator.Temp);
            int alerted = 0;
            foreach (var guard in sentries)
            {
                bool alarm = manager.IsComponentEnabled<StealthAlert>(guard);
                if (alarm) alerted++;
                marks.Place(view, manager.GetComponentData<LocalTransform>(guard).Position, alarm ? Red : Sky, 10);
            }
            if (transforms.Length == 0) return;
            Vector3 position = transforms[0].Position;
            marks.Place(view, position, Yellow, 13);
            Steer(position);
            if (update)
                hint.text = running ? $"Running  ·  {alerted} guards alerted" : $"Hold to move  ·  Reach farther to run  ·  {alerted} alert";
        }

        void Steer(Vector3 position)
        {
            var pointer = UnityEngine.InputSystem.Pointer.current;
            if (pointer == null || !pointer.press.isPressed || !focused)
            {
                StopMoving();
                return;
            }
            var ray = view.ScreenPointToRay(pointer.position.ReadValue());
            if (!new Plane(Vector3.up, position).Raycast(ray, out var distance))
            {
                StopMoving();
                return;
            }
            var offset = ray.GetPoint(distance) - position;
            var delta = new Vector2(offset.x, offset.z);
            running = delta.sqrMagnitude > 144;
            var input = new GamepadState { leftStick = Vector2.ClampMagnitude(delta, 1) };
            if (pad == null || !pad.added) pad = InputSystem.AddDevice<Gamepad>();
            moving = true;
            InputSystem.QueueStateEvent(pad, input.WithButton(GamepadButton.South, running));
        }

        void StopMoving()
        {
            if (!moving) return;
            moving = running = false;
            if (pad != null && pad.added) InputSystem.QueueStateEvent(pad, default(GamepadState));
        }

        void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            if (!focused) StopMoving();
        }

        void OnDisable()
        {
            if (!active) return;
            active = false;
            if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
            pad = null;
            if (world.IsCreated)
            {
                RestoreEmitter();
                if (marks != null) actors.Dispose();
                if (sample == "Stealth" && marks != null) guards.Dispose();
                if (cycle != null) emitters.Dispose();
            }
            marks?.RemoveFromHierarchy();
            hint?.RemoveFromHierarchy();
            cycle?.RemoveFromHierarchy();
            if (readout != null) readout.enabled = true;
            GiDebugConfig.DrawCells.Data = originalCells;
        }
    }
}
#endif
