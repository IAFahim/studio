using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [Serializable]
    public sealed class StudioPyGrabCrate
    {
        [Tooltip("Shown on the panel while this crate is held.")]
        public string Name = "Crate";
        [Tooltip("Where the crate's centre starts, in metres.")]
        public Vector3 Position;
        [Tooltip("Width, height and depth of the crate, in metres.")]
        public Vector3 Size = Vector3.one;
        [Tooltip("Kilograms. The grab lifts a crate only while its weight, mass times gravity, stays below Max Force.")]
        [Min(0.01f)] public float Mass = 10f;
        public Color Colour = new Color(0.95f, 0.6f, 0.25f);
    }

    [CreateAssetMenu(menuName = "Studio/Py Grab settings")]
    public sealed class StudioPyGrabSettings : ScriptableObject
    {
        [Header("World")]
        [Tooltip("Width and depth of the static floor, in metres.")]
        [Min(1f)] public float FloorSize = 24f;
        [Tooltip("How much the floor and the crates grip, from 0 to 1. py combines two surfaces with a geometric mean.")]
        [Range(0f, 1f)] public float Friction = 0.6f;
        [Tooltip("The crates py simulates. Add, remove or move entries, then press Play or Reset.")]
        public List<StudioPyGrabCrate> Crates = new List<StudioPyGrabCrate>
        {
            new StudioPyGrabCrate { Name = "Small crate", Position = new Vector3(-3f, 0.3f, 0f), Size = Vector3.one * 0.6f, Mass = 4f, Colour = new Color(0.98f, 0.76f, 0.3f) },
            new StudioPyGrabCrate { Name = "Crate", Position = new Vector3(-1f, 0.4f, 1f), Size = Vector3.one * 0.8f, Mass = 12f, Colour = new Color(0.95f, 0.55f, 0.2f) },
            new StudioPyGrabCrate { Name = "Long crate", Position = new Vector3(1.2f, 0.35f, -0.5f), Size = new Vector3(1.6f, 0.7f, 0.7f), Mass = 20f, Colour = new Color(0.86f, 0.45f, 0.18f) },
            new StudioPyGrabCrate { Name = "Heavy crate", Position = new Vector3(3.5f, 0.7f, 0.5f), Size = Vector3.one * 1.4f, Mass = 150f, Colour = new Color(0.45f, 0.5f, 0.6f) },
        };

        [Header("Grab")]
        [Tooltip("Spring stiffness in newtons per metre: how hard the grip pulls toward the pointer.")]
        [Min(0f)] public float Stiffness = 400f;
        [Tooltip("Damping in newton-seconds per metre: how much the pull resists speed, so a held crate does not swing.")]
        [Min(0f)] public float Damping = 40f;
        [Tooltip("The largest force the grab pulls with, in newtons. A crate whose weight is above it stays on the floor. 0 turns the pull off.")]
        [Min(0f)] public float MaxForce = 600f;
        [Tooltip("Turns a held crate back to its heading and keeps it level.")]
        public bool HoldLevel = true;
        [Tooltip("Stiffness of the level hold, in newton-metres per radian.")]
        [Min(0f)] public float LevelStiffness = 90f;
        [Tooltip("Damping of the level hold, in newton-metre-seconds per radian.")]
        [Min(0f)] public float LevelDamping = 9f;
        [Tooltip("The largest torque the level hold uses, in newton-metres.")]
        [Min(0f)] public float LevelMaxTorque = 40f;
        [Tooltip("The furthest a press can reach from the camera, in metres.")]
        [Min(1f)] public float Reach = 100f;

        [Header("Input")]
        [Tooltip("The pointer's position on screen. The builder assigns UI/Point from the project's input actions.")]
        public InputActionReference Point;
        [Tooltip("Hold over a crate to grab it, release to let go. The builder assigns UI/Click.")]
        public InputActionReference Press;
        [Tooltip("Puts every crate back where it started. The builder assigns Player/Interact (E).")]
        public InputActionReference PutBack;

        [Header("Presentation")]
        [Tooltip("The material each crate copies before taking its colour.")]
        public Material CrateMaterial;
        [Tooltip("The floor's material.")]
        public Material FloorMaterial;
        [Tooltip("Where the camera stands, in metres.")]
        public Vector3 CameraPosition = new Vector3(0f, 6f, -11f);
        [Tooltip("The point the camera looks at, in metres.")]
        public Vector3 CameraTarget = new Vector3(0f, 1f, 0.5f);
        public Color Background = new Color(0.075f, 0.082f, 0.098f);
        [Tooltip("Panel text size in points.")]
        [Range(8, 40)] public int FontSize = 14;
        [Tooltip("Panel width in pixels.")]
        [Min(120f)] public float PanelWidth = 430f;
        [Tooltip("Panel height in pixels.")]
        [Min(80f)] public float PanelHeight = 214f;
        public string Title = "py: soft grab";
        [TextArea] public string Help = "Hold the left button on a crate and drag. The grab is a spring with a force cap, so the heavy crate stays down.";

        [Header("Engine")]
        [Tooltip("The most threads one py step may use.")]
        [Range(1, 16)] public int Workers = 2;
        [Tooltip("The most py ticks one rendered frame may run before the demo drops the backlog.")]
        [Range(1, 16)] public int MostTicksPerFrame = 4;
    }
}
