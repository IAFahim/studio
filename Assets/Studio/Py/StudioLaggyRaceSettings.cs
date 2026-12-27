using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [CreateAssetMenu(menuName = "Studio/Laggy Race")]
    public sealed class StudioLaggyRaceSettings : ScriptableObject
    {
        [Header("Track in metres, speed in metres per second")]
        public RaceCourse Course = new RaceCourse();
        [Header("Network in each direction")]
        [Range(0, 300)] public int DelayMs;
        [Range(0, 30)] public int LossPercent;
        [Tooltip("How many metres of correction fill the plot.")]
        [Min(0.01f)] public float GraphHeight = 0.3f;
        [Header("Controls")]
        public InputActionReference Move, Prediction, Restart, Delay, Point, Click;
        [Header("Chase camera")]
        [Range(9, 20)] public float HalfHeight = 12;
        [Range(30, 80)] public float Pitch = 53;
        public float Lead = 1.5f;
        public float Pan = 2;
        [Min(1)] public int StepLimit = 12;
        [Header("Neon orchard")]
        public Material Paint;
        public Color Asphalt = new Color32(49, 52, 85, 255);
        public Color Ink = new Color32(19, 20, 49, 255);
        public Color Grass = new Color32(19, 175, 133, 255);
        public Color Mud = new Color32(176, 95, 68, 255);
        public Color Player = new Color32(255, 166, 20, 255);
        public Color Server = new Color32(42, 239, 255, 255);
        public Color Rival = new Color32(242, 43, 96, 255);
        public Color Cream = new Color32(255, 250, 216, 255);
        public Color Lime = new Color32(204, 255, 65, 255);
        public Color Violet = new Color32(127, 80, 245, 255);
        [Header("HUD")]
        public bool ShowHud = true;
        [Tooltip("Use {0} for gas, {1} for brake, {2} and {3} for steering, {4} for prediction, {5} for delay and {6} for restart.")]
        public string Controls = DefaultControls;
        internal const string DefaultControls = "{0} Gas    {1} Brake    {2} / {3} Steer    {4} Prediction    {5} Delay    {6} Restart";
    }
}
