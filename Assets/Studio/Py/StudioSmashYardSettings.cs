using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [CreateAssetMenu(menuName = "Studio/Smash Yard Settings")]
    public sealed class StudioSmashYardSettings : ScriptableObject
    {
        public YardPhysics Physics = new YardPhysics();
        public InputActionReference Point;
        public InputActionReference Press;
        public InputActionReference Blast;
        public Key Boulder = Key.Digit1;
        public Key Grenade = Key.Digit2;
        public Key Arrow = Key.Digit3;
        public Key Repair = Key.R;
        public Key Replay = Key.T;
        public Material Paint;
        public Color Clay = new Color(0.94f, 0.29f, 0.13f);
        public Color Honey = new Color(1f, 0.59f, 0.09f);
        public Color Glass = new Color(0.14f, 0.84f, 0.97f);
        public Color Timber = new Color(0.73f, 0.37f, 0.14f);
        public Color Sky = new Color(0.39f, 0.82f, 1f);
        public Color Concrete = new Color(0.94f, 0.83f, 0.64f);
        public Color Steel = new Color(0.07f, 0.16f, 0.23f);
        public Vector3 CameraPosition = new Vector3(0, 8f, -21f);
        public Vector3 LookAt = new Vector3(0, 1.45f, 0);
        public float HalfHeight = 5.5f;
        [Min(1)] public int MaxSteps = 8;
        [Range(0, 1)] public float Volume = 0.55f;
        [Range(0, 0.25f)] public float Shake = 0.08f;
        public float DustSeconds = 0.56f;
        public bool ShowControls = true;
    }
}
