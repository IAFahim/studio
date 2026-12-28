using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [CreateAssetMenu(menuName = "Studio/Stampede Settings")]
    public sealed class StudioStampedeSettings : ScriptableObject
    {
        [Header("Park and runners (metres, seconds, kilograms)")]
        public ParkRules Park = new ParkRules();
        public Vector2 Destination = new Vector2(0, 36);
        [Range(1, 8)] public int MaxSteps = 3;
        [Header("Buttons")]
        public InputActionReference Point;
        public InputActionReference Press;
        public InputActionReference Jump;
        public InputActionReference Rest;
        [Header("Camera")]
        public Vector3 Close = new Vector3(-8, 6, 12);
        public Vector3 Wide = new Vector3(-12, 84, 62);
        [Min(0.1f)] public float Pullback = 3.3f;
        [Min(0.05f)] public float CameraEase = 0.35f;
        [Header("Colours")]
        public Material Paint;
        public Color Grass = new Color(0.46f, 0.82f, 0.38f);
        public Color Path = new Color(1, 0.79f, 0.48f);
        public Color Berry = new Color(1, 0.13f, 0.28f);
        public Color Mint = new Color(0.02f, 0.84f, 0.78f);
        public Color Lemon = new Color(1, 0.76f, 0.04f);
        public Color Ink = new Color(0.08f, 0.12f, 0.24f);
        public Color Sky = new Color(0.43f, 0.86f, 1);

        public string Problem()
        {
            if (!Paint || !Paint.enableInstancing) return "Assign Park Paint with GPU instancing enabled.";
            if (!Ready(Point) || !Ready(Press) || !Ready(Jump) || !Ready(Rest))
                return "Assign Point, Press, Jump and Rest in Park Settings, or choose Studio > Build Stampede to connect them.";
            if (Park.Fans < 100 || Park.Fans > 10000) return "Choose 100 to 10,000 Pips.";
            if (Park.Near <= 0 || Park.Far <= Park.Near) return "Set Far beyond Near and keep both distances positive.";
            if (Park.Spacing < 1 || Park.Spacing > 1.6f || Park.Rise <= 0 || Park.Rise > 0.35f)
                return "Set Spacing to 1–1.6 metres and Rise above zero up to 0.35 metres.";
            if (Park.Speed <= 0 || Park.JumpSpeed <= 0 || Park.BenchMass <= 0)
                return "Use positive speeds and bench mass.";
            if (Pullback <= 0 || CameraEase <= 0) return "Use positive camera times.";
            return null;
        }

        static bool Ready(InputActionReference button) => button && button.action != null;
    }
}
