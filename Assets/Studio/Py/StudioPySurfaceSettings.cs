using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [Serializable]
    public sealed class StudioPySurface
    {
        [Tooltip("The surface's name, shown on the panel and used by Pairs.")]
        public string Name = "Grass";
        [Tooltip("How much crates grip this surface. py combines it with the crate's friction by a geometric mean unless Pairs names the two.")]
        [Min(0f)] public float Friction = 0.7f;
        [Tooltip("How much crates bounce off this surface, from 0 to 1.")]
        [Range(0f, 1f)] public float Restitution;
        [Tooltip("How much of its grip a car tyre keeps on this surface, from 0 (none) to 1 (all).")]
        [Range(0f, 1f)] public float TyreGrip = 0.9f;
        public Color Colour = new Color(0.32f, 0.62f, 0.28f);
    }

    [Serializable]
    public sealed class StudioPyCrateKind
    {
        [Tooltip("The crate's name, shown on the panel and used by Pairs.")]
        public string Name = "Wood";
        [Tooltip("How much this crate grips the ground.")]
        [Min(0f)] public float Friction = 0.5f;
        [Range(0f, 1f)] public float Restitution;
        [Tooltip("Kilograms.")]
        [Min(0.01f)] public float Mass = 20f;
        [Tooltip("Width, height and depth, in metres.")]
        public Vector3 Size = Vector3.one;
        public Color Colour = new Color(0.8f, 0.55f, 0.3f);
    }

    [Serializable]
    public sealed class StudioPySurfacePair
    {
        [Tooltip("A name from Surfaces.")]
        public string Surface = "Ice";
        [Tooltip("A name from Crates.")]
        public string Crate = "Rubber";
        [Tooltip("The friction py uses for this one pair, instead of combining the two values.")]
        [Min(0f)] public float Friction = 0.9f;
        [Range(0f, 1f)] public float Restitution;
    }

    [CreateAssetMenu(menuName = "Studio/Py Surfaces settings")]
    public sealed class StudioPySurfaceSettings : ScriptableObject
    {
        [Header("Field")]
        [Tooltip("One lane per surface, side by side, all in one py mesh. Each triangle carries its lane's surface.")]
        public List<StudioPySurface> Surfaces = new List<StudioPySurface>
        {
            new StudioPySurface { Name = "Ice", Friction = 0.05f, TyreGrip = 0.15f, Colour = new Color(0.72f, 0.88f, 0.98f) },
            new StudioPySurface { Name = "Mud", Friction = 1.5f, TyreGrip = 0.45f, Colour = new Color(0.36f, 0.26f, 0.17f) },
            new StudioPySurface { Name = "Grass", Friction = 0.7f, TyreGrip = 0.9f, Colour = new Color(0.32f, 0.62f, 0.28f) },
        };
        [Tooltip("Width of each lane, in metres.")]
        [Min(4f)] public float LaneWidth = 6f;
        [Tooltip("Length of the lanes, in metres. A wall closes the far end.")]
        [Min(10f)] public float LaneLength = 40f;
        [Tooltip("Size of one square of the field mesh, in metres. Two triangles make one square.")]
        [Min(0.25f)] public float CellSize = 2f;

        [Header("Crates and cars")]
        [Tooltip("Every lane gets one crate of each kind, side by side.")]
        public List<StudioPyCrateKind> Crates = new List<StudioPyCrateKind>
        {
            new StudioPyCrateKind { Name = "Wood", Friction = 0.5f, Mass = 20f, Size = Vector3.one, Colour = new Color(0.8f, 0.55f, 0.3f) },
            new StudioPyCrateKind { Name = "Rubber", Friction = 0.9f, Mass = 20f, Size = Vector3.one, Colour = new Color(0.2f, 0.2f, 0.22f) },
        };
        [Tooltip("Friction and bounce for one surface and one crate kind, used instead of combining their values. Rubber on ice grips here.")]
        public List<StudioPySurfacePair> Pairs = new List<StudioPySurfacePair> { new StudioPySurfacePair() };
        [Tooltip("Puts a py car in every lane.")]
        public bool Cars = true;
        [Tooltip("The speed every crate and car starts with, along its lane, in metres per second.")]
        [Min(0f)] public float LaunchSpeed = 8f;
        [Tooltip("How hard the cars brake from the start, from 0 to 1.")]
        [Range(0f, 1f)] public float CarBrake = 1f;
        [Tooltip("Where the bodies start along the lanes, in metres from the near end.")]
        [Min(0f)] public float StartDistance = 3f;

        [Header("Input")]
        [Tooltip("Launches everything again. The builder assigns Player/Jump (Space).")]
        public InputActionReference Relaunch;

        [Header("Presentation")]
        [Tooltip("The material the field copies once per surface, before taking the surface's colour.")]
        public Material SurfaceMaterial;
        [Tooltip("The material crates and cars copy before taking their colour.")]
        public Material BodyMaterial;
        public Color CarColour = new Color(0.85f, 0.2f, 0.2f);
        public Color WheelColour = new Color(0.1f, 0.1f, 0.1f);
        public Color WallColour = new Color(0.4f, 0.42f, 0.46f);
        [Tooltip("Where the camera stands, in metres.")]
        public Vector3 CameraPosition = new Vector3(0f, 16f, -14f);
        [Tooltip("The point the camera looks at, in metres.")]
        public Vector3 CameraTarget = new Vector3(0f, 0f, 14f);
        public Color Background = new Color(0.075f, 0.082f, 0.098f);
        [Range(8, 40)] public int FontSize = 14;
        [Min(120f)] public float PanelWidth = 470f;
        [Min(80f)] public float PanelHeight = 230f;
        public string Title = "py: surfaces per triangle";
        [TextArea] public string Help = "One py mesh carries ice, mud and grass. Every crate and car starts at the same speed. Rubber on ice uses a pair override.";

        [Header("Engine")]
        [Range(1, 16)] public int Workers = 2;
        [Range(1, 16)] public int MostTicksPerFrame = 4;
    }
}
