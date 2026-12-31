using System;
using Inp;
using Inp.UnityHost;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;
using static Inp.UnityHost.StarterMoves;
using InputEvent = Inp.InputEvent;

namespace Studio.InputLab
{
    [DefaultExecutionOrder(150)]
    public sealed class InputLabView : MonoBehaviour
    {
        public InputSession Session;
        public InputSeat Controls;
        public InputLabSettings Settings;

        readonly string[] keys = new string[7];
        readonly string[] moves = new string[10];
        readonly string[] history = new string[9];
        readonly bool[] claimed = new bool[9];
        GUIStyle text;
        string counterHint, chainHint, flurryHint, controlsHint;
        string switchLabel, clearLabel, blockLabel, assistLabel;
        string deliveryLabel, comboLabel;
        LabState state;
        bool guarding;
        int events;

        public LabState Current => Session.Simulation.EntityManager.GetComponentData<LabState>(Session.Entity);

        void Start()
        {
            if (!Session || !Session.IsLive || !Settings || !Controls || !Controls.Profile)
                throw new InvalidOperationException("Assign the session, seat and settings on Input Lab.");
            LabState.Attach(Session.Simulation.EntityManager, Session.Entity, Settings);
            foreach (var binding in Controls.Profile.Bindings)
            {
                if (binding.Action >= keys.Length) continue;
                var action = binding.Source.action;
                keys[binding.Action] = BindingLabel(action);
            }
            foreach (var check in Session.Program.Checks)
                if (check.Rule.Id < moves.Length) moves[check.Rule.Id] = check.Name;
            switchLabel = keys[Switch] + "   Switch";
            clearLabel = keys[Clear] + "   Clear";
            blockLabel = keys[StarterMoves.Block] + "   Block";
            assistLabel = keys[Assist] + "   Show combo";
            chainHint = $"{keys[StarterMoves.Light]}   +   {keys[Heavy]}";
            flurryHint = $"{keys[StarterMoves.Light]}   ×   3";
            counterHint = $"Hold {keys[Guard]}   +   {keys[Heavy]}";
            controlsHint = $"{keys[StarterMoves.Light]}  Light       {keys[Heavy]}  Heavy       {keys[Guard]}  Guard";
        }

        static string BindingLabel(InputAction action)
        {
            if (action.bindings.Count == 0) return action.name;
            return Application.isBatchMode ? action.bindings[0].ToDisplayString() : action.GetBindingDisplayString(0);
        }

        public bool Send(ushort action, bool down)
        {
            if (!Session || !Session.IsLive || !Controls || Controls.Session != Session) return false;
            var manager = Session.Simulation.EntityManager;
            if (!manager.GetComponentData<InputRuntime>(Session.Entity).State.Connected(Controls.Seat, Controls.Generation))
                return false;
            var tick = manager.GetComponentData<InputClock>(Session.Entity).NextTick;
            return InputSimulation.Enqueue(manager, Session.Entity, tick, new InputEvent
            {
                Seat = Controls.Seat, Generation = Controls.Generation, Value = Sample.Button(action, down)
            });
        }

        public bool Tap(ushort action) => Send(action, true) && Send(action, false);

        void ReadHistory(in Inp.World simulation)
        {
            guarding = simulation.TryRead(0, Guard, out var guard) && guard.Held != 0;
            events = 0;
            for (int i = simulation.HistoryCount(0) - 1; i >= 0 && events < history.Length; i--)
            {
                if (!simulation.TryHistory(0, i, out var item) || item.Value.Phase != Phase.Down || item.Value.Action > Guard) continue;
                history[events] = item.Value.Action == Guard ? "G" : keys[item.Value.Action];
                claimed[events++] = item.Consumed != 0;
            }
        }

        static string PluralSuffix(long count) => count == 1 ? string.Empty : "s";

        void ReadState()
        {
            var next = Current;
            if (deliveryLabel == null || next.LastRecipients != state.LastRecipients || next.Delivered != state.Delivered)
                deliveryLabel = $"{next.LastRecipients} recipient{PluralSuffix(next.LastRecipients)}      /      {next.Delivered} hit{PluralSuffix(next.Delivered)} delivered";
            if (comboLabel == null || next.SpecialMoves != state.SpecialMoves)
                comboLabel = $"{next.SpecialMoves} combo{PluralSuffix(next.SpecialMoves)}";
            state = next;
        }

        void OnGUI()
        {
            if (!Session || !Session.IsLive || !Settings || !Controls) return;
            var manager = Session.Simulation.EntityManager;
            if (!manager.HasComponent<LabState>(Session.Entity)) return;
            ReadState();
            var clock = manager.GetComponentData<InputClock>(Session.Entity);
            var runtime = manager.GetComponentData<InputRuntime>(Session.Entity);
            ReadHistory(runtime.State);
            var units = manager.GetBuffer<LabUnit>(Session.Entity, true);
            if (text == null) text = new GUIStyle(GUI.skin.label) { clipping = TextClipping.Clip, padding = new RectOffset() };
            var original = GUI.matrix;
            var originalColor = GUI.color;
            GUI.color = Color.white;
            var safe = Screen.safeArea;
            if (safe.width < 1 || safe.height < 1) safe = new Rect(0, 0, Screen.width, Screen.height);
            bool narrow = safe.width < safe.height * 1.14f;
            float width = narrow ? 620 : 1080;
            float height = narrow ? 1180 : 650;
            float scale = Mathf.Min(safe.width / width, safe.height / height);
            GUI.matrix = Matrix4x4.TRS(new Vector3(safe.center.x - scale * width / 2, Screen.height - safe.center.y - scale * height / 2, 0),
                Quaternion.identity, new Vector3(scale, scale, 1));
            try
            {
                DrawHeader(width, clock);
                DrawField(units);
                DrawHistory();
                DrawMoves(narrow ? 20 : 620, narrow ? 637 : 97, narrow ? 580 : 440);
            }
            finally
            {
                GUI.matrix = original;
                GUI.color = originalColor;
            }
        }

        void DrawHeader(float width, InputClock clock)
        {
            Box(20, 23, 6, 48, Settings.Accent, 3);
            Label(41, 15, 230, 54, "Input Lab", 37, Settings.Ink, true);
            string status = clock.Overflow != 0 ? "Queue full" : clock.LastStatus != Status.Ok ? clock.LastStatus.ToString() :
                state.DeliveryStatus != Status.Ok ? state.DeliveryStatus.ToString() :
                clock.RanInBurst != 0 ? "BURST  /  LIVE" : "ECS  /  LIVE";
            Label(width - 345, 24, 325, 26, status, 15, Settings.Accent, true, TextAnchor.MiddleRight);
            Label(width - 345, 48, 325, 24, $"Seat 01     /     Tick {clock.NextTick}", 15, Settings.Muted, false, TextAnchor.MiddleRight);
        }

        void DrawField(DynamicBuffer<LabUnit> units)
        {
            Box(20, 97, 580, 343, Settings.Surface, 17);
            string target = state.Target == 1 ? "Fighter 01" : state.Target == 2 ? "Fighter 02" : $"Squad of {state.SquadSize}";
            Label(43, 109, 330, 41, target, 24, Settings.Ink, true);
            if (Button(427, 112, 151, 36, switchLabel, false)) Tap(Switch);
            Box(39, 165, 542, 184, Settings.Background, 10);
            for (int i = 1; i < 18; i++) Box(40 + 30 * i, 170, 1, 174, Settings.Surface);
            for (int i = 1; i < 6; i++) Box(43, 166 + 30 * i, 533, 1, Settings.Surface);
            for (int i = 0; i < 2; i++)
            {
                float x = 116 + i * 140;
                bool selected = state.Target == i + 1;
                var unit = units[i];
                float flash = Flash(unit);
                Color ink = selected ? Settings.Accent : Settings.Muted;
                if (selected) Ring(x, 250, 83, guarding ? Settings.Impact : ink, 3);
                if (flash > 0) Ring(x, 250, 88 + (1 - flash) * 32, Color.Lerp(Settings.Surface, Settings.Impact, flash), 2);
                Fighter(x + flash * 10, 250, Color.Lerp(ink, Settings.Impact, flash), flash);
                Label(x - 63, 306, 126, 27, $"0{i + 1}   /   {unit.Hits}", 14, ink, true, TextAnchor.MiddleCenter);
            }
            int columns = Mathf.CeilToInt(Mathf.Sqrt(state.SquadSize));
            float pitch = Mathf.Min(15, 144f / columns);
            float rows = Mathf.Ceil((float)state.SquadSize / columns);
            for (int i = 0; i < state.SquadSize; i++)
            {
                float flash = Flash(units[i + 2]);
                float x = 450 + (i % columns - (columns - 1) * 0.5f) * pitch;
                float y = 245 + (i / columns - (rows - 1) * 0.5f) * pitch;
                Color ink = state.Target == 3 ? Settings.Accent : Settings.Muted;
                float size = pitch * (0.5f + 0.24f * flash);
                Box(x - size / 2 + flash * 5, y - size / 2, size, size, Color.Lerp(ink, Settings.Impact, flash), size / 2);
            }
            Label(345, 317, 210, 25, $"SQUAD   /   {state.SquadSize}", 13, state.Target == 3 ? Settings.Accent : Settings.Muted, true, TextAnchor.MiddleCenter);
            string move = state.LastMove == 0 ? "Ready" : NameOf(state.LastMove);
            long remaining = state.BlockUntil - state.LastTick - 1;
            if (remaining > 0) move = $"Blocked   /   {remaining} tick{PluralSuffix(remaining)}";
            else if (state.AssistUntil > state.LastTick + 1) move = "Supplying combo";
            else if (guarding) move = "Guard held";
            Label(43, 360, 360, 38, move, 25, Settings.Accent, true);
            Label(43, 398, 440, 26, deliveryLabel, 16, Settings.Muted);
            Label(407, 368, 169, 42, comboLabel, 17, Settings.Ink, true, TextAnchor.MiddleRight);
        }

        void DrawHistory()
        {
            Box(20, 456, 580, 164, Settings.Surface, 17);
            Label(43, 467, 300, 37, "Input history", 19, Settings.Ink, true);
            Label(305, 469, 270, 36, "Newest on the right", 15, Settings.Muted, false, TextAnchor.MiddleRight);
            for (int i = 0; i < history.Length; i++)
            {
                int at = history.Length - 1 - i;
                float x = 43 + i * 60;
                Color key = at >= events ? Settings.Background : claimed[at] ? Settings.Muted : Settings.Accent;
                Box(x, 516, 52, 48, key, 8);
                if (at < events) Label(x, 516, 52, 48, history[at], 18, Settings.Background, true, TextAnchor.MiddleCenter);
            }
            Label(43, 574, 533, 33, "Mint is available. Gray is consumed. G marks a guard.", 15, Settings.Muted);
        }

        void DrawMoves(float x, float y, float w)
        {
            Box(x, y, w, 523, Settings.Surface, 17);
            Label(x + 22, y + 12, w - 44, 40, "Try a move", 24, Settings.Ink, true);
            Label(x + 22, y + 53, w - 44, 28, controlsHint, 15, Settings.Muted);
            Recipe(x, y + 96, w, Chain, chainHint);
            Recipe(x, y + 147, w, Flurry, flurryHint);
            Recipe(x, y + 198, w, Counter, counterHint);
            float bw = (w - 54) / 2;
            if (Button(x + 22, y + 266, bw, 48, "Light", false)) Tap(StarterMoves.Light);
            if (Button(x + 32 + bw, y + 266, bw, 48, "Heavy", false)) Tap(Heavy);
            if (Button(x + 22, y + 324, bw, 48, guarding ? "Release guard" : "Hold guard", guarding)) Send(Guard, !guarding);
            if (Button(x + 32 + bw, y + 324, bw, 48, clearLabel, false)) Tap(Clear);
            if (Button(x + 22, y + 382, bw, 48, blockLabel, false)) Tap(StarterMoves.Block);
            if (Button(x + 32 + bw, y + 382, bw, 48, assistLabel, true)) Tap(Assist);
            string hint = state.Target == 1 ? "Switch twice to select the squad." :
                state.Target == 2 ? "Switch once to select the squad." : "Try a move with the whole squad.";
            Label(x + 22, y + 446, w - 44, 27, hint, 16, Settings.Ink, true);
            Label(x + 22, y + 474, w - 44, 28, state.Target == 3 ?
                "Each dot receives the same move." : "Show combo supplies two timed presses.", 15, Settings.Muted);
        }

        void Recipe(float x, float y, float width, uint id, string keysText)
        {
            bool active = state.LastMove == id;
            Box(x + 22, y, width - 44, 43, Settings.Background, 7);
            Label(x + 34, y, width / 2 - 22, 43, NameOf(id), 16, active ? Settings.Impact : Settings.Ink, true);
            Label(x + width / 2, y, width / 2 - 36, 43, keysText, 15, Settings.Accent, true, TextAnchor.MiddleRight);
        }

        string NameOf(uint id) => id < moves.Length && !string.IsNullOrEmpty(moves[id]) ? moves[id] : $"Move {id}";

        float Flash(LabUnit unit) => unit.HitTick < 0 ? 0 : Mathf.Clamp01(1 - (state.LastTick - unit.HitTick) / (float)Settings.ImpactTicks);

        void Fighter(float x, float y, Color ink, float flash)
        {
            Box(x - 20, y - 10, 36, 31, ink, 10);
            Box(x - 14, y - 29, 29, 25, ink, 9);
            Box(x - 2, y - 21, 17, 6, Settings.Background, 2);
            Box(x + 11 + flash * 16, y - 11, 13, 16, ink, 6);
            Box(x - 21, y + 20, 14, 6, ink, 3);
            Box(x + 4, y + 20, 14, 6, ink, 3);
        }

        void Ring(float x, float y, float size, Color color, float thickness)
        {
            GUI.DrawTexture(new Rect(x - size / 2, y - size / 2, size, size), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0, color, thickness, size / 2);
        }

        bool Button(float x, float y, float w, float h, string title, bool accent)
        {
            var rect = new Rect(x, y, w, h);
            bool hovered = rect.Contains(Event.current.mousePosition);
            Color fill = accent ? Settings.Accent : Settings.Background;
            Box(x, y, w, h, hovered ? Color.Lerp(fill, Settings.Ink, 0.17f) : fill, 8);
            Label(x, y, w, h, title, 16, accent ? Settings.Background : Settings.Ink, true, TextAnchor.MiddleCenter);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        static void Box(float x, float y, float width, float height, Color color, float radius = 0)
        {
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture,
                ScaleMode.StretchToFill, true, 0, color, 0, radius);
        }

        void Label(float x, float y, float width, float height, string value, int size,
            Color color, bool bold = false, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = alignment;
            text.normal.textColor = color;
            GUI.Label(new Rect(x, y, width, height), value, text);
        }
    }
}
