using Tl;

namespace Combat;

[TlState]
public partial struct Immunity
{
    public int Mask;
}

public struct ImmunityTrack : ITlTrack<ImmunityClip>
{
    [Feeds(typeof(While<Immunity>))]
    public static Immunity Protect(in TlFrame<ImmunityClip> frame) => new() { Mask = frame.Clip.ChannelMask };
}
