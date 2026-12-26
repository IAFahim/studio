using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    public sealed class StudioPinballSettings : ScriptableObject
    {
        [Header("Table and player")]
        public PinballRules Rules = new PinballRules();
        [Min(1)] public int MaxSteps = 24;

        [Header("Pinball buttons")]
        public InputActionReference Launch;
        public InputActionReference Left;
        public InputActionReference Right;
        public InputActionReference Nudge;
        public InputActionReference Multiball;
        [HideInInspector] public bool ButtonsAssigned;

        [Header("Midnight arcade")]
        public Material Paint;
        public Color Ink = new Color32(15, 12, 48, 255);
        public Color Field = new Color32(35, 32, 94, 255);
        public Color Violet = new Color32(100, 62, 198, 255);
        public Color Pink = new Color32(255, 44, 110, 255);
        public Color Mint = new Color32(35, 248, 225, 255);
        public Color Gold = new Color32(255, 190, 39, 255);
        public Color Pearl = new Color32(243, 252, 255, 255);
        [Min(0.01f)] public float FlashSeconds = 0.24f;
        [Range(0, 0.5f)] public float Swell = 0.22f;
        [Min(1)] public int PointsPerSecond = 660;
    }
}
