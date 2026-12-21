using System;
using Py.Character;
using Tl;
using Tl.Mathematics;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Py.Timeline;

public sealed partial class RigRollback
{
    const uint Magic = 0x31495250;
    const int HeaderBytes = 84;
    const int InputBytes = 48;
    const int FooterBytes = 8;

    public int MaxPacketBytes => HeaderBytes + InputBytes * InputLimit + FooterBytes;

    public int WriteFrame(long tick, Span<byte> packet)
    {
        if (!IsAuthority) throw new InvalidOperationException("Only the authority can publish a frame.");
        var slot = Read(tick);
        int size = HeaderBytes + slot.Count * InputBytes + FooterBytes;
        if (packet.Length < size) throw new ArgumentException("Frame buffer is too short.", nameof(packet));
        var f = slot.Frame;
        WriteUInt32LittleEndian(packet, Magic);
        WriteInt32LittleEndian(packet[4..], slot.Count);
        WriteUInt64LittleEndian(packet[8..], Asset.A);
        WriteUInt64LittleEndian(packet[16..], Asset.B);
        WriteUInt64LittleEndian(packet[24..], Asset.C);
        WriteUInt64LittleEndian(packet[32..], Asset.D);
        WriteUInt64LittleEndian(packet[40..], Session);
        WriteInt64LittleEndian(packet[48..], tick);
        WriteUInt32LittleEndian(packet[56..], f.Revision);
        WriteUInt64LittleEndian(packet[60..], f.Previous);
        WriteUInt64LittleEndian(packet[68..], f.State);
        WriteUInt64LittleEndian(packet[76..], f.Input);
        for (int i = 0; i < slot.Count; i++)
        {
            var row = packet.Slice(HeaderBytes + i * InputBytes, InputBytes);
            ref readonly var value = ref slot.Current[i];
            WriteInt32LittleEndian(row, value.Body);
            WriteInt32LittleEndian(row[4..], value.StartSlot);
            WriteSingleLittleEndian(row[8..], value.Driving.Steering);
            WriteSingleLittleEndian(row[12..], value.Driving.Throttle);
            WriteSingleLittleEndian(row[16..], value.Driving.Brake);
            WriteSingleLittleEndian(row[20..], value.Driving.Handbrake);
            WriteSingleLittleEndian(row[24..], value.Driving.Move.x);
            WriteSingleLittleEndian(row[28..], value.Driving.Move.z);
            WriteSingleLittleEndian(row[32..], value.Ability.Look.x);
            WriteSingleLittleEndian(row[36..], value.Ability.Look.y);
            WriteSingleLittleEndian(row[40..], value.Ability.Look.z);
            row[44] = (byte)value.Ability.Pressed;
            row[45] = (byte)value.Ability.Held;
            row[46] = (byte)(value.Driving.Jump ? 1 : 0);
            row[47] = 0;
        }
        int end = size - FooterBytes;
        WriteUInt64LittleEndian(packet[end..], Checksum(packet[..end]));
        return size;
    }

    public RigCorrection Apply(ReadOnlySpan<byte> packet)
    {
        Check();
        if (packet.Length < HeaderBytes + FooterBytes || ReadUInt32LittleEndian(packet) != Magic)
            return RigCorrection.Invalid;
        int count = ReadInt32LittleEndian(packet[4..]);
        if ((uint)count > (uint)InputLimit || packet.Length != HeaderBytes + InputBytes * count + FooterBytes ||
            ReadUInt64LittleEndian(packet[^FooterBytes..]) != Checksum(packet[..^FooterBytes])) return RigCorrection.Invalid;
        var frame = new RigFrame(RigAsset.Read(packet[8..]), ReadUInt64LittleEndian(packet[40..]), ReadInt64LittleEndian(packet[48..]),
            ReadUInt32LittleEndian(packet[56..]), ReadUInt64LittleEndian(packet[60..]), ReadUInt64LittleEndian(packet[68..]),
            ReadUInt64LittleEndian(packet[76..]));
        for (int i = 0; i < count; i++)
        {
            var row = packet.Slice(HeaderBytes + i * InputBytes, InputBytes);
            if (row[46] > 1 || row[47] != 0) return RigCorrection.Invalid;
            receive[i] = new RigInput(ReadInt32LittleEndian(row), new DrivingInput
            {
                Steering = ReadSingleLittleEndian(row[8..]), Throttle = ReadSingleLittleEndian(row[12..]),
                Brake = ReadSingleLittleEndian(row[16..]), Handbrake = ReadSingleLittleEndian(row[20..]),
                Move = new float3(ReadSingleLittleEndian(row[24..]), 0, ReadSingleLittleEndian(row[28..])),
                Jump = row[46] != 0
            }, new AbilityInput
            {
                Look = new float3(ReadSingleLittleEndian(row[32..]), ReadSingleLittleEndian(row[36..]), ReadSingleLittleEndian(row[40..])),
                Pressed = (PlatformerButtons)row[44], Held = (PlatformerButtons)row[45]
            }, ReadInt32LittleEndian(row[4..]));
        }
        return Apply(frame, receive.AsSpan(0, count));
    }

    static unsafe ulong Checksum(ReadOnlySpan<byte> data)
    {
        var hash = TlStateHash.Begin();
        fixed (byte* ptr = data) hash.Bytes(ptr, data.Length);
        return hash.Value;
    }
}
