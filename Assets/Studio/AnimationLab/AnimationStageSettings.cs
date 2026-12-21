using SA.Inbetween.Clips;
using UnityEngine;

namespace Studio.AnimationLab
{
    [CreateAssetMenu(menuName = "Studio/Animation Stage")]
    public sealed class AnimationStageSettings : ScriptableObject
    {
        [Header("Crowd")]
        [Tooltip("Visible cast sizes offered in the crowd panel, excluding the foreground character.")]
        public int[] Sizes = { 100, 1000, 5000, 10000, 60000 };
        [Min(1)] public int StartingCount = 100;
        public StageView StartingView = StageView.CloseUp;
        [Tooltip("Maximum independently evaluated skeletons in the shared pose mode.")]
        [Range(8, 256)] public int SharedPoses = 64;
        [Tooltip("Independent rig limit on phones and when increasing the crowd size with a live engine selected.")]
        [Range(100, 5000)] public int IndependentLimit = 1000;
        [Tooltip("On a desktop, select CPU or GPU after choosing a size to exceed the mobile limit. The available graphics buffers can lower this cap.")]
        [Range(100, 60000)] public int DesktopIndependentLimit = 60000;
        [Tooltip("Cache this many samples per second for each animation loop, up to 120 intervals per clip. The GPU blends adjacent frames.")]
        [Range(12, 60)] public int LoopSamplesPerSecond = 24;
        [Min(0.5f)] public float Spacing = 1.55f;
        [Min(0.1f)] public float CycleSeconds = 24;
        [Min(0.1f)] public float WaveLength = 16;
        [Range(0, 0.5f)] public float SpeedSpread = 0.15f;
        [Tooltip("Use a small live view of each animated pose when a character occupies fewer screen pixels than this height.")]
        [Range(0, 64)] public int AtlasHeight = 32;
        [Tooltip("Lighting direction toward the key light. The same direction lights the crowd and the main character.")]
        public Vector3 KeyLight = new Vector3(-0.5f, 0.8f, 0.58f);
        public Color Hero = new Color(0.90f, 0.93f, 0.99f);
        public Color Accent = new Color(1.00f, 0.51f, 0.19f);
        public Color Near = new Color(0.29f, 0.80f, 0.85f);
        public Color Far = new Color(0.38f, 0.52f, 0.94f);
        [Header("Movement")]
        public AnimationClip Idle;
        public AnimationClip Walk;
        public AnimationClip Run;
        public AnimationClip Sprint;
        public AnimationClip Gesture;
        public AnimationClip Punch;
        public AnimationClip Dance;
        public AnimationClip Flinch;
        public AnimationClip Spell;
        [Tooltip("Humanoid .saclip for the Shape page and tour. The builder converts Dance if this is empty.")]
        public SaClipAsset BakedClip;
        [Min(0.01f)] public float TransitionSeconds = 0.32f;
        [Min(0.01f)] public float ActionFade = 0.11f;
        [Header("Camera")]
        [Range(15, 75)] public float Lens = 36;
        [Min(0.5f)] public float ActorHeight = 1.8f;
        [Range(10, 65)] public float OverviewAngle = 31;
        [Range(1, 30)] public float CloseAngle = 9;
        [Min(2)] public float CloseDistance = 5.5f;
        [Header("GPU resources")]
        public ComputeShader Deform;
        public Material Crowd;
        public Material Impostors;
        public Mesh Quad;
        [Tooltip("The source mannequin mesh with all material sections in a single draw for High detail.")]
        public Mesh FullGeometry;
        [Tooltip("High detail picks the most detailed mesh that fits this vertex budget for the whole crowd.")]
        [Min(100000)] public int HighDetailVertices = 8000000;
        [Tooltip("Meshes ordered from the most detailed to the simplest. The last mesh covers distant actors.")]
        public Mesh[] Geometry;
        public float[] MinimumHeights = { 210, 105, 62, 40, 0 };
    }
}
