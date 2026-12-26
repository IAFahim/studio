using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [CreateAssetMenu(menuName = "Studio/Pip's Island")]
    public sealed class StudioPipsIslandSettings : ScriptableObject
    {
        [Header("Course in metres and seconds")]
        public IslandCourse Course = new IslandCourse();
        [Header("Controls")]
        public InputActionReference Move, Jump, Rope, Restart, Tour;
        public string ReturnBinding = "<Keyboard>/r";
        [Header("Sunset")]
        public Material Paint;
        public Color Sky = new Color32(88, 66, 169, 255);
        public Color Sea = new Color32(10, 188, 190, 255);
        public Color Leaf = new Color32(78, 214, 139, 255);
        public Color Rock = new Color32(65, 47, 103, 255);
        public Color Signal = new Color32(255, 60, 74, 255);
        [Min(3)] public float HalfHeight = 5.8f;
        [Min(0)] public float LookAhead = 2.6f;
        [Min(1)] public int StepLimit = 12;
        [Min(1)] public float TourRate = 1.5f;
    }
}