using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [CreateAssetMenu(menuName = "Studio/Raft Rapids Settings")]
    public sealed class StudioRaftRapidsSettings : ScriptableObject
    {
        [Header("River and vehicles")]
        public RapidsPhysics Physics = new RapidsPhysics();
        [Header("Controls")]
        public InputActionReference Sail;
        public InputActionReference Move;
        public InputActionReference Point;
        public InputActionReference Press;
        public Key Mend = Key.G;
        public Key Restart = Key.R;
        public bool ShowControls = true;
        [Header("Canyon")]
        public Material Paint;
        public Color Water = new Color(0.03f, 0.72f, 0.78f);
        public Color Foam = new Color(0.79f, 1, 0.94f);
        public Color Cliff = new Color(0.83f, 0.31f, 0.17f);
        public Color Sand = new Color(1, 0.76f, 0.42f);
        public Color Pine = new Color(0.04f, 0.34f, 0.29f);
        public Color Bark = new Color(0.45f, 0.18f, 0.075f);
        public Color Rock = new Color(0.17f, 0.2f, 0.3f);
        public Color Canvas = new Color(1, 0.09f, 0.035f);
        public Color Gold = new Color(1, 0.68f, 0.035f);
        [Header("Chase camera")]
        public Vector3 Offset = new Vector3(5, 8, -10);
        public float Lead = 1.6f;
        [Min(1)] public float HalfHeight = 4.6f;
        [Min(1)] public int MaxSteps = 12;
    }
}
