using Py;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [DisallowMultipleComponent]
    public sealed class StudioRaftRapids : MonoBehaviour
    {
        public StudioRaftRapidsSettings Settings;
        public Camera View;
        public RapidsSimulation River { get; private set; }
        RapidsView canyon;
        InputAction sail;
        InputAction move;
        InputAction point;
        InputAction press;
        float accumulator;
        float elapsed;
        float transfer;
        GUIStyle banner;

        void Start()
        {
            if (!Settings || !View || !Settings.Paint || !Settings.Move || !Settings.Sail || !Settings.Point || !Settings.Press)
            {
                Debug.LogError("Assign River Settings, paint, camera and the four input actions to Raft Rapids.", this);
                return;
            }
            PlaceCamera();
            sail = Settings.Sail.action.Clone();
            move = Settings.Move.action.Clone();
            point = Settings.Point.action.Clone();
            press = Settings.Press.action.Clone();
            EnableControls();
            Restart();
        }

        public void PlaceCamera()
        {
            if (!View || !Settings) return;
            View.orthographic = true;
            View.orthographicSize = Settings.HalfHeight;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Foam;
            Follow(Vector3.zero);
        }

        void Follow(Vector3 target)
        {
            target += Vector3.forward * Settings.Lead;
            View.transform.position = target + Settings.Offset;
            View.transform.LookAt(target);
        }

        void OnEnable() => EnableControls();

        void EnableControls()
        {
            sail?.Enable();
            move?.Enable();
            point?.Enable();
            press?.Enable();
        }

        void OnDisable()
        {
            sail?.Disable();
            move?.Disable();
            point?.Disable();
            press?.Disable();
        }

        public void Restart()
        {
            var previous = River;
            River = new RapidsSimulation(Settings.Physics);
            previous?.Dispose();
            canyon ??= new RapidsView(transform, Settings, River);
            accumulator = elapsed = transfer = 0;
            Step(0);
        }

        void Update()
        {
            if (River == null) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[Settings.Restart].wasPressedThisFrame)
            {
                Restart();
                return;
            }
            if (keyboard != null && keyboard[Settings.Mend].wasPressedThisFrame) River.Mend();
            if (sail.WasPressedThisFrame()) River.SetSail(!River.Raised);
            if (press.WasPressedThisFrame())
            {
                var ray = View.ScreenPointToRay(point.ReadValue<Vector2>());
                River.Pick(ToPy(ray.origin), ToPy(ray.direction));
            }
            float dt = River.World.FixedDelta;
            accumulator = Mathf.Min(accumulator + Time.deltaTime, dt * Settings.MaxSteps);
            int steps = (int)(accumulator / dt);
            accumulator -= steps * dt;
            var stick = move.ReadValue<Vector2>();
            Step(steps, stick.x, stick.y > 0);
        }

        static V3 ToPy(Vector3 p) => new V3(p.x, p.y, p.z);

        public void Step(int steps, float steer = 0, bool drive = false)
        {
            for (int i = 0; i < steps; i++) River.Step(steer, drive);
            elapsed += steps * River.World.FixedDelta;
            canyon.Draw(River, elapsed);
            var target = RapidsView.Point(River.Position(River.Deck));
            if (River.Landed)
            {
                transfer = Mathf.Min(1, transfer + steps * River.World.FixedDelta);
                target = Vector3.Lerp(target, RapidsView.Point(River.Position(River.Cart)), transfer);
            }
            Follow(target);
        }

        void OnGUI()
        {
            if (River == null || !Settings.ShowControls) return;
            banner ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, richText = true };
            banner.fontSize = Mathf.Clamp(Screen.width / 68, 10, 22);
            float height = banner.fontSize * 2;
            string status = River.Landed ? "Hold W to drive up the beach" :
                River.Broken > 0 ? "Hold on!    G   Mend the raft" :
                River.Raised ? "Sail up" : "The river carries you";
            GUI.Box(new Rect(0, 0, Screen.width, height), "<b>RAFT RAPIDS     /     <color=#FFCB51>" + status +
                "</color></b>" + (River.Tow >= 0 ? "      Crate in tow" : ""), banner);
            GUI.Box(new Rect(0, Screen.height - height, Screen.width, height),
                "Space   Sail       A D   Steer       Click   Tow a crate       G   Mend       W   Drive       R   Restart", banner);
        }

        void OnDestroy()
        {
            sail?.Dispose();
            move?.Dispose();
            point?.Dispose();
            press?.Dispose();
            canyon?.Dispose();
            River?.Dispose();
            River = null;
        }
    }
}
