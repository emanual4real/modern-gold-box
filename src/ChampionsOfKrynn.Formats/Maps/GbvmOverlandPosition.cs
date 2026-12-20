using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Formats.World;

namespace ChampionsOfKrynn.Formats.Maps;

/// <summary>
/// The overland cursor in the zone-0 words partyX and partyY
/// (types.pas:468-471), so a script write moves the cursor and an
/// overland step is seen by the scripts, as in the source
/// (explore.pas:294-302; mapcurs.pas:29-41).
/// </summary>
public sealed class GbvmOverlandPosition : IOverlandPositionStore
{
    public static readonly ushort PartyXAddress =
        KrynnWorldLayout.Zone0Address(KrynnWorldLayout.Zone0.PartyX);
    public static readonly ushort PartyYAddress =
        KrynnWorldLayout.Zone0Address(KrynnWorldLayout.Zone0.PartyY);

    private readonly GbvmMemory memory;

    public GbvmOverlandPosition(GbvmMemory memory) =>
        this.memory = memory ??
            throw new ArgumentNullException(nameof(memory));

    public int X
    {
        get => memory.ReadWord(PartyXAddress);
        set => memory.WriteWord(PartyXAddress, unchecked((ushort)value));
    }

    public int Y
    {
        get => memory.ReadWord(PartyYAddress);
        set => memory.WriteWord(PartyYAddress, unchecked((ushort)value));
    }
}
