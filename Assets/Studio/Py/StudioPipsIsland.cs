using Py.Character;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [DisallowMultipleComponent]
    public sealed class StudioPipsIsland : MonoBehaviour
    {
        public StudioPipsIslandSettings Settings;
        public Camera View;
        public IslandRun Run { get; private set; }
        public bool Touring { get; private set; }
        IslandView art;
        InputAction move, jump, rope, reset, tour, restart;
        float elapsed;
        bool jumpEdge, ropeEdge;
        GUIStyle banner;
        float best;

        public void PlaceCamera()
        {
            View.orthographic = true;
            View.orthographicSize = Settings.HalfHeight;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Sky;
            View.transform.SetPositionAndRotation(new Vector3(Settings.LookAhead, 2, -30), Quaternion.identity);
        }

        void Start()
        {
            if (!Settings || !View || !Settings.Paint || !Settings.Move || !Settings.Jump ||
                !Settings.Rope || !Settings.Restart || !Settings.Tour)
            {
                Debug.LogError("Assign the island settings, camera, paint and five actions on Pip's Island.", this);
                return;
            }
            if (Settings.Course.Problem() is string error)
            {
                Debug.LogError(error, Settings);
                return;
            }
            move = Settings.Move.action.Clone();
            jump = Settings.Jump.action.Clone();
            rope = Settings.Rope.action.Clone();
            restart = Settings.Restart.action.Clone();
            reset = new InputAction("Return to flag", InputActionType.Button, Settings.ReturnBinding);
            tour = Settings.Tour.action.Clone();
            EnableControls();
            Restart(false);
        }

        void OnEnable() => EnableControls();

        void EnableControls()
        {
            move?.Enable();
            jump?.Enable();
            rope?.Enable();
            restart?.Enable();
            reset?.Enable();
            tour?.Enable();
        }

        void OnDisable()
        {
            move?.Disable();
            jump?.Disable();
            rope?.Disable();
            restart?.Disable();
            reset?.Disable();
            tour?.Disable();
            jumpEdge = ropeEdge = false;
        }

        public void Restart(bool watch)
        {
            var next = new IslandRun(Settings.Course);
            Run?.Dispose();
            Run = next;
            Touring = watch;
            elapsed = 0;
            jumpEdge = ropeEdge = false;
            PlaceCamera();
            art ??= new IslandView(transform, Settings);
            art.Draw(Run, View);
        }

        public void ResetToFlag()
        {
            if (Touring || Run.Finished) Restart(false);
            else
            {
                Run.ReturnToFlag();
                elapsed = 0;
                jumpEdge = ropeEdge = false;
                art.Draw(Run, View);
            }
        }

        void Update()
        {
            if (Run == null) return;
            if (tour.WasPressedThisFrame())
            {
                Restart(true);
                return;
            }
            if (restart.WasPressedThisFrame())
            {
                Restart(false);
                return;
            }
            if (reset.WasPressedThisFrame())
            {
                ResetToFlag();
                return;
            }
            jumpEdge |= jump.WasPressedThisFrame();
            ropeEdge |= rope.WasPressedThisFrame();
            float axis = move.ReadValue<Vector2>().x;
            elapsed = Mathf.Min(elapsed + Time.deltaTime * (Touring ? Settings.TourRate : 1), IslandRun.Delta * Settings.StepLimit);
            int steps = (int)(elapsed / IslandRun.Delta);
            elapsed -= steps * IslandRun.Delta;
            for (int i = 0; i < steps && !Run.Finished; i++)
            {
                if (Touring) Run.TourStep();
                else Run.Step(axis, jumpEdge || jump.IsPressed(), ropeEdge || rope.IsPressed());
                jumpEdge = ropeEdge = false;
                if (Run.Finished && !Touring && (best == 0 || Run.Ticks * IslandRun.Delta < best))
                    best = Run.Ticks * IslandRun.Delta;
            }
            art.Draw(Run, View);
        }

        string Hint()
        {
            if (Run.Finished) return "FLAG REACHED    /    R   Race again";
            if (Run.Landed) return "Hold D around the moon";
            if (Run.Launched) return "Moon landing";
            if (Run.Mode == PlatformerMode.LedgeHang || Run.Mode == PlatformerMode.LedgeClimb) return "Hold D to pull up";
            if (Run.Mode == PlatformerMode.Rope) return "Tap Space below the hook";
            if (Run.Mode == PlatformerMode.Swim) return "D to swim   /   Tap Space at the rocks";
            float x = Run.Feet.x;
            var c = Settings.Course;
            if (x < c.BeachEnd + 1) return "Hold D to climb   /   2 for a tour";
            if (x < c.BayRock) return "Hold Space at the rim to glide";
            if (x < c.Shore) return "Release Space to dive";
            if (x < c.Takeoff) return "Jump from the tip   /   E in the air";
            if (x < c.Landing) return "E to catch   /   Space to release";
            if (x < c.Ledge - 2) return "Run right   /   Space at the gold stripes";
            if (x < c.Ledge) return Run.Kicked ? "Release Space and hold D" : "Tap Space now";
            return "Run onto the pad";
        }

        void OnGUI()
        {
            if (Run == null || (Touring && !Run.Finished) || Event.current.type != EventType.Repaint) return;
            banner ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            banner.fontSize = Mathf.Clamp(Screen.height / 32, 14, 34);
            float height = banner.fontSize * 2;
            GUI.Box(new Rect(0, 0, Screen.width, height),
                $"PIP'S ISLAND     {Run.Ticks * IslandRun.Delta:0.00} s      R  Flag     1  Start     2  Tour", banner);
            GUI.Box(new Rect(0, Screen.height - height, Screen.width, height),
                Hint() + (best > 0 ? $"    Best {best:0.00} s" : ""), banner);
        }

        void OnDestroy()
        {
            move?.Dispose();
            jump?.Dispose();
            rope?.Dispose();
            restart?.Dispose();
            reset?.Dispose();
            tour?.Dispose();
            Run?.Dispose();
            Run = null;
            art?.Dispose();
        }
    }
}