using System;
using System.Collections.Generic;
using Tl.Unity;
using UnityEngine;
using UnityEngine.Events;

namespace Py.Timeline
{
    [Serializable]
    public sealed class PySceneContactRule
    {
        public PyContactAction Action = PyContactAction.Signal;
        [Min(0)] public int SignalId = 1;
        public PyContactMoment When = PyContactMoment.Enter;
        public PyContactType Contacts = PyContactType.Trigger;
        public LayerMask OtherLayers = -1;
        public PySceneBody OnlyOther;
        public TlDirector TargetDirector;

        internal ContactPolicy Policy => new ContactPolicy
        {
            Action = Action,
            SignalId = SignalId,
            When = When,
            Contacts = Contacts,
            OtherLayers = (uint)OtherLayers.value,
            RequireOther = OnlyOther != null
        };
    }

    [DisallowMultipleComponent, AddComponentMenu("Py/Timeline/Scene Contact Cue")]
    public sealed class PySceneContactCue : MonoBehaviour
    {
        public PySceneContactRule[] Rules = { new PySceneContactRule() };
        public UnityEvent<ContactSignal> OnSignal = new UnityEvent<ContactSignal>();

        readonly Queue<ContactSignal> inbox = new Queue<ContactSignal>();

        public int PendingSignalCount => inbox.Count;

        public bool TryDequeueSignal(out ContactSignal signal)
        {
            if (inbox.Count > 0)
            {
                signal = inbox.Dequeue();
                return true;
            }
            signal = default;
            return false;
        }

        public int DrainSignals(List<ContactSignal> destination)
        {
            if (destination == null) throw new ArgumentNullException(nameof(destination));
            int count = inbox.Count;
            while (inbox.Count > 0)
                destination.Add(inbox.Dequeue());
            return count;
        }

        public void ClearSignals() => inbox.Clear();

        internal void Receive(in ContactSignal signal, PySceneContactRule rule)
        {
            if (rule.Action == PyContactAction.Signal)
            {
                inbox.Enqueue(signal);
                OnSignal?.Invoke(signal);
                return;
            }
            if (rule.TargetDirector == null) return;
            if (rule.Action == PyContactAction.Start) rule.TargetDirector.Play();
            else if (rule.Action == PyContactAction.Stop) rule.TargetDirector.Stop();
        }
    }
}
