using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [CreateAssetMenu(menuName = "Studio/Parcel Factory Settings")]
    public sealed class StudioParcelFactorySettings : ScriptableObject
    {
        [Header("Line")]
        public ParcelRules Rules = new ParcelRules();
        [Header("Controls")]
        public InputActionReference Point;
        public InputActionReference Click;
        public InputActionReference Exchange;
        [Min(.1f)] public float CarryHeight = 1.65f;
        [Header("Workshop")]
        public Material Paint;
        public Color Coral = new Color(1, .12f, .07f);
        public Color Blue = new Color(.04f, .46f, 1);
        public Color Ink = new Color(.07f, .14f, .21f);
        public Color Mint = new Color(.14f, .77f, .68f);
        public Color Gold = new Color(1, .61f, .06f);
        public Color Cream = new Color(1, .94f, .76f);
        public Color Sky = new Color(.56f, .83f, .86f);
        public Vector3 CameraPosition = new Vector3(-5, 14, 18);
        public Vector3 Focus = new Vector3(-.65f, 0, .55f);
        [Min(1)] public float HalfHeight = 4.25f;
    }
}
