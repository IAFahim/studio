using System;

namespace Py.Timeline
{
    [Flags]
    public enum PyContactMoment : byte
    {
        Enter = 1,
        Stay = 2,
        Exit = 4
    }

    [Flags]
    public enum PyContactType : byte
    {
        Trigger = 1,
        Collision = 2
    }

    public enum PyContactReceiver : byte
    {
        Self,
        Other,
        Target
    }

    public enum PyContactAction : byte
    {
        Start,
        Stop,
        Signal
    }

    public struct ContactSignal
    {
        public long Tick;
        public int Id;
        public int Source;
        public int Other;
        public int Rule;
        public PyContactMoment When;
        public PyContactType Type;
        public float Impulse;
    }

    public struct ContactPolicy
    {
        public uint OtherLayers;
        public uint InstanceKey;
        public PyContactMoment When;
        public PyContactType Contacts;
        public PyContactReceiver Receiver;
        public bool RequireOther;
        public PyContactAction Action;
        public int SignalId;

        public static ContactPolicy TriggerEnter => new ContactPolicy
        {
            OtherLayers = uint.MaxValue,
            When = PyContactMoment.Enter,
            Contacts = PyContactType.Trigger
        };

        public readonly bool Matches(in ContactEvent hit, uint otherLayers, bool sameOwners, bool matchesOther, bool alreadySent)
        {
            if (alreadySent || (OtherLayers & otherLayers) == 0 || (RequireOther && !matchesOther)) return false;
            var type = hit.IsTrigger != 0 ? PyContactType.Trigger : PyContactType.Collision;
            if ((Contacts & type) == 0) return false;
            return (When & Moment(hit, sameOwners)) != 0;
        }

        static PyContactMoment Moment(in ContactEvent hit, bool sameOwners)
        {
            switch (hit.Kind)
            {
                case ContactKind.Enter: return PyContactMoment.Enter;
                case ContactKind.Stay: return sameOwners ? PyContactMoment.Stay : PyContactMoment.Enter;
                case ContactKind.Leave: return sameOwners ? PyContactMoment.Exit : 0;
                default: return 0;
            }
        }

        public readonly ContactSignal Signal(long tick, int rule, int source, int other, in ContactEvent hit, bool sameOwners) =>
            new ContactSignal
            {
                Tick = tick, Id = SignalId, Source = source, Other = other, Rule = rule,
                When = Moment(hit, sameOwners),
                Type = hit.IsTrigger != 0 ? PyContactType.Trigger : PyContactType.Collision,
                Impulse = hit.Impulse
            };

        public readonly int Destination(int self, int other, int target) =>
            Receiver == PyContactReceiver.Self ? self : Receiver == PyContactReceiver.Other ? other : target;
    }
}
