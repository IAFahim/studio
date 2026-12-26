using Py;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [DisallowMultipleComponent]
    public sealed class StudioLaggyRace : MonoBehaviour
    {
        public StudioLaggyRaceSettings Settings;
        public Camera View;
        public LaggyRace Run { get; private set; }
        public int DelayMs { get; private set; }
        public int LossPercent { get; private set; }
        LaggyCircuit art;
        InputAction move, prediction, restart, delay, point, click;
        float elapsed;
        int drag;
        bool racing;
        readonly float[] graph = new float[80];
        int cursor;
        GUIStyle type;
        string standings, network, error, result, delayValue, lossValue, speed;
        const int Width = 1280;
        const int Height = 720;

        public void PlaceCamera()
        {
            View.orthographic = true;
            View.orthographicSize = Settings.HalfHeight;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Grass;
            View.transform.SetPositionAndRotation(new Vector3(-Settings.Course.Radius, 30, -20),
                Quaternion.Euler(Settings.Pitch, 0, 0));
        }

        void Start()
        {
            if (!Settings || !View || !Settings.Paint || !Settings.Move || !Settings.Prediction ||
                !Settings.Restart || !Settings.Delay || !Settings.Point || !Settings.Click || !Settings.Course.Valid)
            {
                Debug.LogError("Assign a camera, paint, six input actions and valid course values in Race Settings on Laggy Race.", this);
                return;
            }
            move = Settings.Move.action.Clone();
            prediction = Settings.Prediction.action.Clone();
            restart = Settings.Restart.action.Clone();
            delay = Settings.Delay.action.Clone();
            point = Settings.Point.action.Clone();
            click = Settings.Click.action.Clone();
            OnEnable();
            DelayMs = Settings.DelayMs;
            LossPercent = Settings.LossPercent;
            Restart();
        }

        void OnEnable()
        {
            move?.Enable();
            prediction?.Enable();
            restart?.Enable();
            delay?.Enable();
            point?.Enable();
            click?.Enable();
        }

        void OnDisable()
        {
            move?.Disable();
            prediction?.Disable();
            restart?.Disable();
            delay?.Disable();
            point?.Disable();
            click?.Disable();
            drag = 0;
        }

        public void Restart()
        {
            bool predict = Run?.Predict ?? true;
            Run?.Dispose();
            Run = new LaggyRace(Settings.Course) { Predict = predict };
            racing = false;
            elapsed = 0;
            cursor = 0;
            System.Array.Clear(graph, 0, graph.Length);
            PlaceCamera();
            art ??= new LaggyCircuit(transform, Settings);
            art.Draw(Run, View);
            Labels();
        }

        public void SetNetwork(int milliseconds, int percent)
        {
            if (DelayMs == milliseconds && LossPercent == percent) return;
            DelayMs = Mathf.Clamp(milliseconds, 0, 300);
            LossPercent = Mathf.Clamp(percent, 0, 30);
            Labels();
        }

        float Scale => Mathf.Min(Screen.width / (float)Width, Screen.height / (float)Height);
        Vector2 Origin => new Vector2((Screen.width - Width * Scale) / 2, (Screen.height - Height * Scale) / 2);

        void Pointer()
        {
            var mouse = point.ReadValue<Vector2>();
            var at = (new Vector2(mouse.x, Screen.height - mouse.y) - Origin) / Scale;
            if (click.WasPressedThisFrame())
            {
                if (new Rect(24, 608, 292, 58).Contains(at)) drag = 1;
                if (new Rect(336, 608, 292, 58).Contains(at)) drag = 2;
                if (new Rect(654, 612, 239, 52).Contains(at)) Run.Predict = !Run.Predict;
                if (new Rect(1090, 612, 166, 52).Contains(at)) Restart();
            }
            if (drag == 1) SetNetwork(Mathf.RoundToInt(300 * (at.x - 38) / 264), LossPercent);
            if (drag == 2) SetNetwork(DelayMs, Mathf.RoundToInt(30 * (at.x - 350) / 264));
            if (!click.IsPressed()) drag = 0;
        }

        void Update()
        {
            if (Run == null) return;
            if (restart.WasPressedThisFrame())
            {
                Restart();
                return;
            }
            if (prediction.WasPressedThisFrame()) Run.Predict = !Run.Predict;
            if (delay.WasPressedThisFrame()) SetNetwork(DelayMs == 0 ? 300 : 0, LossPercent);
            if (Settings.ShowHud && Scale > 0) Pointer();
            var stick = move.ReadValue<Vector2>();
            if (stick.y > 0) racing = true;
            if (racing && !Run.Finished)
            {
                elapsed = Mathf.Min(elapsed + Time.deltaTime, Settings.StepLimit * LaggyRace.Delta);
                int steps = (int)(elapsed / LaggyRace.Delta);
                elapsed -= steps * LaggyRace.Delta;
                for (int i = 0; i < steps && !Run.Finished; i++)
                {
                    Run.Step(stick.x, Mathf.Clamp(stick.y * Mathf.Sqrt(2), -1, 1), DelayMs, LossPercent);
                    graph[cursor] = Mathf.Max(graph[cursor], Run.Correction);
                    if (Run.Tick % 3 == 0)
                    {
                        cursor = (cursor + 1) % graph.Length;
                        graph[cursor] = 0;
                    }
                    if (Run.Tick % 6 == 0 || Run.Finished) Labels();
                }
            }
            art.Draw(Run, View);
        }

        void Labels()
        {
            standings = $"LAP   {Run.Lap} / {LaggyRace.Laps}       POS   {Run.Place} / 2";
            speed = $"{Mathf.RoundToInt(Run.Speed * 3.6f)} km/h";
            network = $"Server gap   {Run.Gap:0.0} m     Lost   {Run.Lost}";
            delayValue = $"Delay     {DelayMs} ms each way";
            lossValue = $"Loss     {LossPercent}%";
            float peak = 0;
            for (int i = 0; i < graph.Length; i++) peak = Mathf.Max(peak, graph[i]);
            error = $"Peak correction    {peak * 100:0.0} cm";
            result = $"{(Run.Place == 1 ? "FIRST" : "SECOND")}     {Run.FinishTick * LaggyRace.Delta:0.00} s      R   Race again";
        }

        static void Fill(float x, float y, float width, float height, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        }

        void Label(float x, float y, float width, float height, int size, string title, Color color)
        {
            GUI.color = color;
            type.fontSize = size;
            GUI.Label(new Rect(x, y, width, height), title, type);
        }

        void Slider(float x, string title, float fraction, Color tint)
        {
            Label(x, 610, 264, 28, 20, title, Settings.Cream);
            Fill(x, 647, 264, 6, Settings.Asphalt);
            Fill(x, 647, fraction * 264, 6, tint);
            Fill(x + fraction * 264 - 6, 640, 12, 20, tint);
        }

        void OnGUI()
        {
            if (Run == null || !Settings.ShowHud || Scale <= 0 || Event.current.type != EventType.Repaint) return;
            type ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            var previous = GUI.matrix;
            var color = GUI.color;
            GUI.matrix = Matrix4x4.TRS(new Vector3(Origin.x, Origin.y, 0), Quaternion.identity, Vector3.one * Scale);
            var s = Settings;
            Fill(22, 20, 320, 82, s.Ink);
            Fill(22, 20, 9, 82, s.Player);
            Label(32, 24, 310, 40, 30, "LAGGY RACE", s.Player);
            Label(32, 62, 310, 32, 21, standings, s.Cream);
            Fill(924, 20, 334, 116, s.Ink);
            Label(930, 22, 320, 30, 19, network, s.Server);
            Label(930, 49, 320, 30, 18, error, s.Cream);
            Fill(940, 80, 300, 45, s.Asphalt);
            for (int i = 0; i < graph.Length; i++)
            {
                float h = 2 + 42 * Mathf.Clamp01(graph[(cursor + 1 + i) % graph.Length] / s.GraphHeight);
                Fill(940 + 300f * i / graph.Length, 125 - h, 300f / graph.Length, h, s.Player);
            }
            if (!racing || Run.Finished)
            {
                Fill(366, 24, 548, 57, s.Ink);
                Label(366, 24, 548, 57, 24, Run.Finished ? result : "Hold UP to race     /     Cyan is the server", s.Cream);
            }
            Fill(20, 600, 1240, 103, s.Ink);
            Slider(38, delayValue, DelayMs / 300f, s.Server);
            Slider(350, lossValue, LossPercent / 30f, s.Rival);
            Fill(654, 612, 239, 52, Run.Predict ? s.Lime : s.Player);
            Label(654, 612, 239, 52, 20, Run.Predict ? "P    Prediction ON" : "P    Prediction OFF", s.Ink);
            Label(900, 612, 184, 52, 26, speed, s.Player);
            Fill(1090, 612, 155, 52, s.Violet);
            Label(1090, 612, 155, 52, 20, "R   Restart", s.Cream);
            Label(20, 666, 1240, 32, 18, Settings.Controls, s.Cream);
            GUI.color = color;
            GUI.matrix = previous;
        }

        void OnDestroy()
        {
            move?.Dispose();
            prediction?.Dispose();
            restart?.Dispose();
            delay?.Dispose();
            point?.Dispose();
            click?.Dispose();
            Run?.Dispose();
            Run = null;
            art?.Dispose();
            art = null;
        }
    }
}
