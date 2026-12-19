namespace ChampionsOfKrynn.Core.Exploration;

/// <summary>
/// Where the overland party cursor is kept: zone0^.partyX and
/// zone0^.partyY (types.pas:468-471, GBVM words $4BC3 and $4BC4), which
/// explore.pas:MovePartyWilderness (lines 294-302) and the scripts both
/// read and write, and mapcurs.pas (lines 29-41) draws from.
/// </summary>
public interface IOverlandPositionStore
{
    int X { get; set; }

    int Y { get; set; }
}

/// <summary>An overland position held apart from the GBVM words.</summary>
public sealed class OverlandPositionFields : IOverlandPositionStore
{
    public int X { get; set; }

    public int Y { get; set; }
}
