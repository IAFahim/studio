using SA.Layers;
using Unity.Entities;
using UnityEngine;

namespace Studio.MotionMatching
{
    public sealed class StudioFootContacts : MonoBehaviour
    {
        World world;
        EntityQuery feet;
        GUIStyle label;
        float left;
        float right;
        bool active;

        public void Bind(World value)
        {
            if (world != null && world.IsCreated) feet.Dispose();
            world = value;
            if (world != null && world.IsCreated)
                feet = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<StudioWalkClock>(), ComponentType.ReadOnly<FootLockState>());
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
            var state = feet.GetSingleton<FootLockState>();
            left = state.LeftAnchor.LockWeight;
            right = state.RightAnchor.LockWeight;
        }

        void OnGUI()
        {
            if (!active || Event.current.type != EventType.Repaint) return;
            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            float scale = Mathf.Min(Screen.width, Screen.height) / 720f;
            label.fontSize = Mathf.RoundToInt(21 * scale);
            float center = Screen.width * 0.5f;
            DrawFoot("Left foot", center - 163 * scale, scale, left);
            DrawFoot("Right foot", center + 5 * scale, scale, right);
        }

        void DrawFoot(string text, float x, float scale, float weight)
        {
            var previous = GUI.color;
            var rect = new Rect(x, (Screen.height - Screen.safeArea.yMax) + 24 * scale, 158 * scale, 52 * scale);
            GUI.color = new Color(0.045f, 0.065f, 0.11f, 0.94f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(rect, text, label);
            rect.y = rect.yMax;
            rect.width *= Mathf.Clamp01(weight);
            rect.height = 7 * scale;
            GUI.color = new Color(0.18f, 0.9f, 0.65f);
            if (rect.width > 0) GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void OnDestroy() => Bind(null);
    }
}
