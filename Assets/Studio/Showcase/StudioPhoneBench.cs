using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Studio.Showcase
{
    public sealed class StudioPhoneBench : MonoBehaviour
    {
        static readonly string[] SystemNames =
        {
            "TimelineSimulationGroup", "TlSimulationGroup", "TimelineAdvanceSystem",
            "GiSystemGroup", "GiProcessSystem", "GiSenseSystem",
            "AnimationSystemGroup", "MotionSystem", "PlaybackSystem",
            "BondArenaStepGroup", "BondFollowSystem",
        };

        public StudioShowcase Showcase;

        readonly List<double> frames = new List<double>(3600);
        readonly List<double> steps = new List<double>(3600);
        readonly List<double> commands = new List<double>(3600);
        readonly List<SystemTiming> timing = new List<SystemTiming>();
        double start;

        void Start()
        {
            Showcase.PhoneBench = this;
            Application.targetFrameRate = 60;
            var handles = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var handle in handles)
            {
                var name = ProfilerRecorderHandle.GetDescription(handle).Name;
                foreach (var candidate in SystemNames)
                {
                    if (!name.EndsWith(candidate, StringComparison.Ordinal)) continue;
                    var recorder = new ProfilerRecorder(handle, 1, ProfilerRecorderOptions.SumAllSamplesInFrame);
                    if (recorder.Valid)
                    {
                        recorder.Start();
                        timing.Add(new SystemTiming(name, recorder));
                    }
                    break;
                }
            }
            start = Time.realtimeSinceStartupAsDouble;
            Debug.Log("phone CPH2819 (SD680) Studio benchmark started");
        }

        internal void Record(long stepTicks, long commandTicks)
        {
            if (Time.realtimeSinceStartupAsDouble - start < 5) return;
            var tickUs = 1e6 / Stopwatch.Frequency;
            steps.Add(stepTicks * tickUs);
            commands.Add(commandTicks * tickUs);
        }

        void LateUpdate()
        {
            var elapsed = Time.realtimeSinceStartupAsDouble - start;
            if (elapsed < 5) return;
            frames.Add(Time.unscaledDeltaTime * 1e6);
            foreach (var system in timing)
                if (system.Recorder.Count > 0 && system.Recorder.LastValue > 0)
                    system.Samples.Add(system.Recorder.LastValue / 1000.0);
            if (elapsed < 60) return;
            Report("frame", frames);
            Report("sv_driver_step", steps);
            Report("bond_send_commands", commands);
            foreach (var system in timing) Report(system.Name, system.Samples);
            foreach (var name in SystemNames)
                if (!timing.Exists(system => system.Name.EndsWith(name, StringComparison.Ordinal) && system.Samples.Count > 0))
                    Debug.Log($"phone CPH2819 (SD680) system={name} unavailable");
            Debug.Log("phone CPH2819 (SD680) Studio benchmark finished");
            enabled = false;
            Application.Quit(steps.Count > 0 ? 0 : 1);
        }

        void OnDestroy()
        {
            foreach (var system in timing) system.Recorder.Dispose();
        }

        static void Report(string name, List<double> samples)
        {
            if (samples.Count == 0) return;
            samples.Sort();
            var last = samples.Count - 1;
            var median = (samples[last / 2] + samples[samples.Count / 2]) / 2;
            Debug.Log(FormattableString.Invariant($"phone CPH2819 (SD680) system={name} samples={samples.Count} median_us={median:F3} max_us={samples[last]:F3}"));
        }

        sealed class SystemTiming
        {
            internal readonly string Name;
            internal ProfilerRecorder Recorder;
            internal readonly List<double> Samples = new List<double>(3600);

            internal SystemTiming(string name, ProfilerRecorder recorder)
            {
                Name = name;
                Recorder = recorder;
            }
        }
    }
}
