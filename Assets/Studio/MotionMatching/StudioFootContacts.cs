using SA;
using SA.Layers;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace Studio.MotionMatching
{
    public sealed class StudioFootContacts : MonoBehaviour
    {
        [Header("Requested speeds in metres per second")]
        [Min(.1f)] public float Walk = 1.4f;
        [Min(.1f)] public float Jog = 3.2f;
        [Min(.1f)] public float Sprint = 5.5f;
        [Header("Motion warp")]
        [Tooltip("Horizontal distance to the left and right targets in metres.")]
        [Range(0, .65f)] public float Distance = .44f;
        [Tooltip("Turn in degrees over the active motion cycle.")]
        [Range(0, 80)] public float Turn = 46;
        World world;
        EntityQuery feet;
        GUIStyle label;
        GUIStyle button;
        GUIStyle selected;
        Entity actor;
        float left;
        float right;
        bool active;
        bool locked;
        bool manual;
        bool canWarp;
        int destination;
        float3 origin;
        quaternion rotation;
        float speed;
        string request;
        string progress;
        int lastStep = -1;

        public bool Active => active;
        public bool Locked => locked;
        public bool Manual => manual;
        public float Speed => speed;
        public Entity Actor => actor;

        public void Bind(World value)
        {
            if (world != null && world.IsCreated) feet.Dispose();
            active = false;
            actor = Entity.Null;
            world = value;
            if (world != null && world.IsCreated)
                feet = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<StudioWalkClock>(),
                    ComponentType.ReadOnly<FootLockState>(), ComponentType.ReadOnly<FootLockConfig>(),
                    ComponentType.ReadOnly<MotionBlackboard>(), ComponentType.ReadOnly<LocalTransform>());
        }

        void Start()
        {
            if (world == null) Bind(World.DefaultGameObjectInjectionWorld);
        }

        void LateUpdate()
        {
            active = world != null && world.IsCreated && feet.CalculateEntityCount() == 1;
            if (!active) return;
            feet.CompleteDependency();
            var entity = feet.GetSingletonEntity();
            var manager = world.EntityManager;
            if (entity != actor)
            {
                actor = entity;
                var start = manager.GetComponentData<LocalTransform>(actor);
                origin = start.Position;
                rotation = start.Rotation;
                destination = 0;
                lastStep = -1;
                request = null;
            }
            var state = manager.GetComponentData<FootLockState>(actor);
            var board = manager.GetComponentData<MotionBlackboard>(actor);
            var clock = manager.GetComponentData<StudioWalkClock>(actor);
            left = state.LeftAnchor.LockWeight;
            right = state.RightAnchor.LockWeight;
            locked = manager.GetComponentData<FootLockConfig>(actor).Enabled != 0;
            if (speed != board.DesiredSpeed || manual != clock.Manual || request == null)
            {
                manual = clock.Manual;
                speed = board.DesiredSpeed;
                request = $"{(manual ? "Manual" : "Auto")}   ·   {speed:0.0} m/s";
            }
            if (lastStep != board.ActiveCandidateIndex || progress == null)
            {
                lastStep = board.ActiveCandidateIndex;
                progress = lastStep < 0 ? "Matching a pose" : $"Match   {lastStep + 1}";
            }
            canWarp = manager.HasComponent<MotionWarpTarget>(actor) && board.ActiveClipIndex >= 0;
            if (!canWarp || !manager.IsComponentEnabled<MotionWarpTarget>(actor)) return;
            var warp = manager.GetComponentData<MotionWarpTarget>(actor);
            if (warp.WatchClip.Index != board.ActiveClipIndex) SetDestination(manager, destination, board.ActiveClipIndex);
        }

        bool TryGetActor(out EntityManager manager)
        {
            manager = default;
            if (!active || world == null || !world.IsCreated ||
                feet.CalculateEntityCount() != 1 || feet.GetSingletonEntity() != actor)
                return false;
            manager = world.EntityManager;
            return true;
        }

        public void AskFor(float metresPerSecond)
        {
            if (!TryGetActor(out var manager)) return;
            var clock = manager.GetComponentData<StudioWalkClock>(actor);
            clock.Manual = metresPerSecond >= 0;
            clock.Speed = StudioWalkStep.FiniteNonNegativeOrZero(metresPerSecond);
            manager.SetComponentData(actor, clock);
        }

        public void ToggleLock()
        {
            if (!TryGetActor(out var manager)) return;
            var config = manager.GetComponentData<FootLockConfig>(actor);
            config.Enabled = (byte)(config.Enabled == 0 ? 1 : 0);
            manager.SetComponentData(actor, config);
        }

        public void SetDestination(int side)
        {
            if (!canWarp || !TryGetActor(out var manager) || !manager.HasComponent<MotionWarpTarget>(actor)) return;
            SetDestination(manager, side, manager.GetComponentData<MotionBlackboard>(actor).ActiveClipIndex);
        }

        void SetDestination(EntityManager manager, int side, int index)
        {
            if (!manager.HasBuffer<ClipAsset>(actor)) return;
            var clips = manager.GetBuffer<ClipAsset>(actor, true).AsNativeArray().AsReadOnlySpan();
            if ((uint)index >= (uint)clips.Length) return;
            destination = math.clamp(side, -1, 1);
            manager.SetComponentData(actor, new MotionWarpTarget
            {
                TargetPosition = origin + math.mul(rotation, new float3(destination * Distance, 0, 0)),
                TargetRotation = math.mul(rotation, quaternion.RotateY(math.radians(destination * Turn))),
                WarpTranslation = 1, WarpRotation = 1, PreserveVerticalOffset = 1, MaxTranslationPerStep = .055f,
                WatchClip = Names.ClipAt(clips, index), StartPhase = .05f, EndPhase = .93f
            });
            manager.SetComponentEnabled<MotionWarpTarget>(actor, true);
        }

        void OnGUI()
        {
            if (!active) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                button = new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
                selected = new GUIStyle(button);
                selected.normal.textColor = new Color(.55f, 1, .89f);
            }
            var safe = Screen.safeArea;
            float scale = Mathf.Min(safe.width, safe.height) / 720f;
            label.fontSize = button.fontSize = selected.fontSize = Mathf.RoundToInt(21 * scale);
            float center = safe.center.x;
            float top = Screen.height - safe.yMax;
            DrawFoot("Left foot", center - 163 * scale, top, scale, left);
            DrawFoot("Right foot", center + 5 * scale, top, scale, right);
            float width = Mathf.Min(940 * scale, safe.width - 32 * scale);
            float x = center - width * .5f;
            float y = Screen.height - safe.yMin - 196 * scale;
            Fill(new Rect(x, y, width, 178 * scale), new Color(.033f, .075f, .12f, .93f));
            GUI.Label(new Rect(x, y, width * .55f, 42 * scale), request, label);
            GUI.Label(new Rect(x + width * .55f, y, width * .45f, 42 * scale), progress, label);
            float step = width / 5;
            var rect = new Rect(x + 4 * scale, y + 44 * scale, step - 8 * scale, 58 * scale);
            SpeedButton("Auto", -1, step, ref rect);
            SpeedButton("Stand", 0, step, ref rect);
            SpeedButton("Walk", Walk, step, ref rect);
            SpeedButton("Jog", Jog, step, ref rect);
            SpeedButton("Sprint", Sprint, step, ref rect);
            step = width / (canWarp ? 4 : 1);
            rect = new Rect(x + 4 * scale, y + 110 * scale, step - 8 * scale, 58 * scale);
            if (GUI.Button(rect, locked ? "Lock on" : "Lock off", locked ? selected : button)) ToggleLock();
            if (!canWarp) return;
            MoveButton("Warp left", 1, step, ref rect);
            MoveButton("Centre", 0, step, ref rect);
            MoveButton("Warp right", -1, step, ref rect);
        }

        void SpeedButton(string title, float value, float step, ref Rect rect)
        {
            bool on = manual ? Mathf.Approximately(speed, value) : value < 0;
            if (GUI.Button(rect, title, on ? selected : button)) AskFor(value);
            rect.x += step;
        }

        void MoveButton(string title, int to, float step, ref Rect rect)
        {
            rect.x += step;
            if (GUI.Button(rect, title, to == destination ? selected : button)) SetDestination(to);
        }

        static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void DrawFoot(string text, float x, float top, float scale, float weight)
        {
            var rect = new Rect(x, top + 24 * scale, 158 * scale, 52 * scale);
            Fill(rect, new Color(.045f, .065f, .11f, .94f));
            GUI.Label(rect, text, label);
            rect.y = rect.yMax;
            rect.width *= Mathf.Clamp01(weight);
            rect.height = 7 * scale;
            if (rect.width > 0) Fill(rect, new Color(.18f, .9f, .65f));
        }

        void OnDestroy() => Bind(null);
    }
}
