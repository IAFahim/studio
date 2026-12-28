using System;
using Py.Character;
using Tl;

namespace Py.Timeline;

public sealed partial class PhysicsRig
{
    public sealed class Checkpoint : IDisposable
    {
        readonly PhysicsRig owner;
        internal readonly PlaybackImage Playback = new();
        internal readonly BodyCommands[] Commands;
        internal readonly int[] Capsules;
        internal readonly Joint[] Joints;
        internal readonly long[] SentAt;
        internal readonly PlatformMotionState[] Platforms;
        internal readonly BodyOptions[] Options;
        internal readonly BodyForces[] Forces;
        internal readonly DrivingState[] Driving;
        internal readonly AbilityState[] Abilities;
        internal readonly JointTimelineState[] Controls;
        internal readonly RigVehicles.Snapshot? Vehicles;
        internal PlatformerSnapshot Characters;
        internal Buf<byte> World;
        internal long ActiveTicks;
        internal long ContactStarts;
        internal long LastEvents;
        bool disposed;

        public long Tick { get; internal set; } = -1;
        public int PhysicsBytes => World.Length;
        public long PlaybackBytes => Playback.Length;

        internal Checkpoint(PhysicsRig owner)
        {
            this.owner = owner;
            int n = owner.data.PlayerCount;
            Capsules = owner.characters?.Selected.Length > 0 ? new int[owner.characters.Selected.Length] : [];
            Commands = new BodyCommands[owner.data.OptionOrder.Length];
            Joints = new Joint[owner.JointCount];
            int cues = 0;
            foreach (var actor in owner.data.Actors) cues += actor.Cues.Length;
            SentAt = new long[cues];
            Platforms = new PlatformMotionState[n];
            Options = new BodyOptions[n];
            Forces = new BodyForces[n];
            Driving = new DrivingState[n];
            Abilities = new AbilityState[n];
            Controls = new JointTimelineState[n];
            if (owner.vehicles != null) Vehicles = new RigVehicles.Snapshot(owner.vehicles);
        }

        internal void Validate(PhysicsRig rig)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (rig != owner) throw new ArgumentException("A checkpoint belongs to one running physics rig.");
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Playback.Dispose();
            Characters.Dispose();
            World.Dispose();
        }
    }

    public Checkpoint Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var snapshot = new Checkpoint(this);
        try
        {
            Capture(snapshot);
            return snapshot;
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }
    }

    public unsafe void Capture(Checkpoint snapshot)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(snapshot);
        snapshot.Validate(this);
        snapshot.Tick = -1;
        players.Save(snapshot.Playback);
        kinds.Column<PlatformMotionState>().CopyTo(snapshot.Platforms);
        kinds.Column<BodyOptions>().CopyTo(snapshot.Options);
        kinds.Column<BodyForces>().CopyTo(snapshot.Forces);
        kinds.Column<DrivingState>().CopyTo(snapshot.Driving);
        kinds.Column<AbilityState>().CopyTo(snapshot.Abilities);
        kinds.Column<JointTimelineState>().CopyTo(snapshot.Controls);
        snapshot.World.Resize(world.SnapshotSize);
        world.Capture(snapshot.World.Ptr);
        characters?.Selected.CopyTo(snapshot.Capsules, 0);
        characters?.Save(world, ref snapshot.Characters);
        if (vehicles != null) snapshot.Vehicles!.Save(vehicles);
        for (int i = 0; i < snapshot.Commands.Length; i++) snapshot.Commands[i] = data.Actors[data.OptionOrder[i]].Commands;
        for (int i = 0; i < JointCount; i++) snapshot.Joints[i] = data.Joints[i].Value;
        int next = 0;
        if (data.HasCues)
            foreach (var actor in data.Actors)
                foreach (ref readonly var cue in actor.Cues.AsSpan()) snapshot.SentAt[next++] = cue.SentAt;
        snapshot.ContactStarts = ContactStarts;
        snapshot.ActiveTicks = ActiveTicks;
        snapshot.LastEvents = lastEvents;
        snapshot.Tick = Tick;
    }

    public unsafe void Restore(Checkpoint snapshot)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(snapshot);
        snapshot.Validate(this);
        if (snapshot.Tick < 0) throw new InvalidOperationException("The checkpoint was not captured successfully.");
        players.Restore(snapshot.Playback);
        snapshot.Platforms.AsSpan().CopyTo(kinds.Column<PlatformMotionState>());
        snapshot.Options.AsSpan().CopyTo(kinds.Column<BodyOptions>());
        snapshot.Forces.AsSpan().CopyTo(kinds.Column<BodyForces>());
        snapshot.Driving.AsSpan().CopyTo(kinds.Column<DrivingState>());
        snapshot.Abilities.AsSpan().CopyTo(kinds.Column<AbilityState>());
        snapshot.Controls.AsSpan().CopyTo(kinds.Column<JointTimelineState>());
        world.Restore(snapshot.World.Ptr);
        if (characters != null) snapshot.Capsules.CopyTo(characters.Selected, 0);
        characters?.Restore(world, snapshot.Characters);
        if (vehicles != null) snapshot.Vehicles!.Restore(vehicles);
        for (int i = 0; i < snapshot.Commands.Length; i++) data.Actors[data.OptionOrder[i]].Commands = snapshot.Commands[i];
        for (int i = 0; i < JointCount; i++) data.Joints[i].Value = snapshot.Joints[i];
        int next = 0;
        if (data.HasCues)
            foreach (var actor in data.Actors)
            {
                actor.Signals?.Clear();
                foreach (ref var cue in actor.Cues.AsSpan()) cue.SentAt = snapshot.SentAt[next++];
            }
        ContactStarts = snapshot.ContactStarts;
        ActiveTicks = snapshot.ActiveTicks;
        lastEvents = snapshot.LastEvents;
    }

    public unsafe ulong StateDigest()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var hash = TlStateHash.Begin();
        hash.Lane(world.Digest());
        hash.Lane((ulong)ActiveTicks);
        hash.Lane((ulong)ContactStarts);
        hash.Lane((ulong)lastEvents);
        var view = players.View;
        for (int i = 0; i < data.PlayerCount; i++) hash.Slots(view, players, i);
        var pending = players.Pending;
        hash.Int(pending->Count);
        for (int i = 0; i < pending->Count; i++)
        {
            ref readonly var request = ref pending->Item(i);
            hash.Int(request.Entity);
            hash.Int(request.Slot);
            hash.Word(request.Timeline | (uint)request.At << 16);
            hash.Int((int)request.Op);
            hash.Word(request.InstanceKey);
        }
        HashColumn<PlatformMotionState>(ref hash);
        HashColumn<BodyOptions>(ref hash);
        HashColumn<BodyForces>(ref hash);
        HashColumn<DrivingState>(ref hash);
        HashColumn<AbilityState>(ref hash);
        HashColumn<JointTimelineState>(ref hash);
        foreach (int id in data.OptionOrder) hash.Column(data.Actors[id].Commands);
        foreach (ref readonly var joint in data.Joints.AsSpan()) hash.Column(joint.Value);
        if (data.HasCues)
            foreach (var actor in data.Actors)
                foreach (ref readonly var cue in actor.Cues.AsSpan()) hash.Lane((ulong)cue.SentAt);
        characters?.Hash(ref hash);
        vehicles?.Hash(ref hash);
        return hash.Value;
    }

    void HashColumn<T>(ref TlStateHash hash) where T : unmanaged
    {
        foreach (ref readonly var value in kinds.Column<T>()) hash.Column(value);
    }
}
