using Py.Unity;
using Tl.Generated;
using Tl.Unity;
using UnityEditor;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace Py.Timeline
{
    [CustomEditor(typeof(PyJointAuthoring), isFallback = true), CanEditMultipleObjects]
    public sealed class PyJointTimelineInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (targets.Length != 1) return;
            var joint = (PyJointAuthoring)target;
            var a = joint.BodyA;
            var b = joint.BodyB;
            if (!a || !b || a == b)
                Warn("Assign two different Py Body components to Body A and Body B.");
            else if (!a.Body || !b.Body)
                Warn("Assign a body asset at both ends of the joint.");
            else if (a.Body.Mode != PyBodyMode.Dynamic && b.Body.Mode != PyBodyMode.Dynamic)
                Warn("Make at least one body dynamic so the joint can move it.");
            else if (joint.gameObject.scene != a.gameObject.scene || joint.gameObject.scene != b.gameObject.scene)
                Warn("Keep the joint and both bodies in the same SubScene.");

            var scene = joint.GetComponentInParent<PyTimelineScene>();
            var directors = scene ? scene.GetComponentsInChildren<PlayableDirector>() : joint.GetComponents<PlayableDirector>();
            if (directors.Length == 0)
            {
                EditorGUILayout.HelpBox("To animate the joint, choose this joint as the Target of a Physics/Joint track.", MessageType.Info);
                return;
            }
            var actuation = joint.Kind == PyJointKind.Hinge || joint.Kind == PyJointKind.Prismatic;
            var distance = joint.Kind == PyJointKind.Rope || joint.Kind == PyJointKind.Distance;
            string units = joint.Kind == PyJointKind.Hinge
                ? "Use degrees for Servo and Limits, degrees per second for Motor and newton metres for Max Effort."
                : actuation ? "Use metres for Servo and Limits, metres per second for Motor and newtons for Max Effort."
                : distance ? "Set Limits in metres. Use zero Minimum for a slack rope."
                : "Use Enabled to release or reconnect this joint.";
            EditorGUILayout.HelpBox(units + " Clips restore the previous settings when they end. Hold keeps a setting until another clip replaces it or Reset releases it. Reset leaves broken joints alone.", MessageType.Info);
            foreach (var director in directors) CheckTracks(joint, director, actuation, distance);
        }

        static void CheckTracks(PyJointAuthoring joint, PlayableDirector director, bool actuation, bool distance)
        {
            if (!(director.playableAsset is TimelineAsset timeline)) return;
            foreach (var track in timeline.GetOutputTracks())
            {
                if (!(track is TlTrack tl) || track.mutedInHierarchy || PyPhysicsBlocks.TargetOf(director, tl) != joint.gameObject) continue;
                foreach (var clip in track.GetClips())
                {
                    if (!(clip.asset is TlClip source)) continue;
                    var data = source.Data;
                    if (!actuation && (data is Py_Timeline_JointMotorClip_TlData || data is Py_Timeline_JointServoClip_TlData))
                        Warn($"{clip.displayName} needs a hinge or prismatic joint.");
                    else if (data is Py_Timeline_JointMotorClip_TlData motor && motor.MaxEffort <= 0 && string.IsNullOrEmpty(motor.MaxEffort_Param))
                        Warn($"Raise Max Effort above zero for {clip.displayName} to drive the joint.");
                    else if (data is Py_Timeline_JointServoClip_TlData servo && servo.Stiffness <= 0 && string.IsNullOrEmpty(servo.Stiffness_Param))
                        Warn($"Raise Stiffness above zero for {clip.displayName} to pull toward its Target.");
                    else if (data is Py_Timeline_JointLimitsClip_TlData limits)
                    {
                        if (!actuation && !distance) Warn($"{clip.displayName} needs a hinge, prismatic, distance or rope joint.");
                        else if (distance && limits.Disable && string.IsNullOrEmpty(limits.Disable_Param))
                            Warn("Distance and rope joints always use a length. Turn off Enabled to release the joint.");
                    }
                }
            }
        }

        static void Warn(string text) => EditorGUILayout.HelpBox(text, MessageType.Warning);
    }
}
