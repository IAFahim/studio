using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    public sealed class StudioStuntDummiesSettings : ScriptableObject
    {
        [Header("Launch and fairground (metres, kg, degrees, turns per second)")]
        public StuntRules Physics = new StuntRules();
        [Min(1)] public float DragPixelsAt1080 = 340;
        [Range(0.05f, 1)] public float SlowMotion = 0.3f;
        [Min(1)] public int MaxSteps = 6;
        public Vector2 SpeedLimits = new Vector2(8, 18);
        public Vector2 AngleLimits = new Vector2(18, 72);
        public Vector2 TurnLimits = new Vector2(0, 0.7f);
        public float TurnChange = 0.04f;
        [Header("Controls")]
        public InputActionReference Point;
        public InputActionReference Press;
        public Key[] Volley = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
        public Key Slower = Key.LeftArrow;
        public Key Faster = Key.RightArrow;
        public Key Slow = Key.Space;
        public Key ResetRound = Key.R;
        public string Guide = "Drag to fire    /    1–5 volley    /    ← → arm speed    /    Click the rookie    /    Hold Space to slow    /    R reset";
        [Header("Show colours and camera")]
        public Material Paint;
        public Color Sky = new Color(0.075f, 0.37f, 0.72f);
        public Color Ink = new Color(0.045f, 0.08f, 0.19f);
        public Color Coral = new Color(1, 0.12f, 0.065f);
        public Color Sun = new Color(1, 0.74f, 0.04f);
        public Color Reef = new Color(0.01f, 0.68f, 0.65f);
        public Color Cream = new Color(1, 0.96f, 0.8f);
        public Vector3 Focus = new Vector3(0.8f, 3.55f, 0);
        public float Pitch = 13;
        [Tooltip("Thickness of the dummy suits relative to the physics bones.")]
        [Min(1)] public float SuitThickness = 1.65f;
        public float HalfWidth = 15.6f;
    }
}
