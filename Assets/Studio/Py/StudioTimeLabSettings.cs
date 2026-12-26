using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    public sealed class StudioTimeLabSettings : ScriptableObject
    {
        [Header("Physics at 60 Hz (ticks, kg, N s, m/s and metres)")]
        public TimeLabRules Physics = new TimeLabRules();
        [Range(1, 20)] public int MaxSteps = 8;
        [Header("Controls")]
        public InputActionReference Point;
        public InputActionReference Press;
        public InputActionReference Move;
        public Key Freeze = Key.F;
        public Key Ghost = Key.G;
        public Key Rewind = Key.R;
        public Key Room = Key.LeftShift;
        public Key Reset = Key.Space;
        public string Guide = "Move WASD    G phase    F freeze    Click hit    R rewind    Shift R room    Space reset";
        public string Goal = "Freeze the boulder and click it five times";
        public string Open = "Door down! Roll onto the green pad";
        public string Win = "Escaped! Hold Shift + R to undo";
        [Header("Camera and clock face")]
        public Material Paint;
        public Color Brass = new Color(1, 0.64f, 0.13f);
        public Color Ink = new Color(0.08f, 0.12f, 0.22f);
        public Color Tile = new Color(0.22f, 0.34f, 0.43f);
        public Color Ice = new Color(0.08f, 0.58f, 1);
        public Color Mint = new Color(0.18f, 1, 0.69f);
        public Color Vermilion = new Color(1, 0.23f, 0.1f);
        public Color Signal = new Color(1, 0.93f, 0.56f);
        public float Pitch = 39;
        public float HalfWidth = 10.2f;
        public Vector3 Focus = new Vector3(0, 1, 0);
        public Vector3 Exit = new Vector3(7, 0, -2);
        public float ExitRadius = 1.35f;
        public float PickRadius = 0.83f;
    }
}
