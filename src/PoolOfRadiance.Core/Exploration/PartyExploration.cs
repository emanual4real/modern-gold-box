using ModernGoldBox.Core;

namespace PoolOfRadiance.Core.Exploration;

/// <summary>What a step forward came to.</summary>
public enum StepResult
{
    Moved,
    Wall,
    Locked,

    /// <summary>The step would leave the 16x16 map.</summary>
    LeftMap,
}

/// <summary>
/// The party in a 3D area: where it stands, which way it faces (0 north, 2 east, 4 south, 6 west), whether it is
/// searching, and the clock its steps advance (OVL14.PAS, HandleWildernessKeys, DoWildernessMenu and MoveParty).
/// </summary>
/// <param name="doorKind">What stands on a side of a cell (OVL29.PAS:DoorKindAt): 0 a wall, 1 open, 2 or 3 locked.</param>
public sealed class PartyExploration(Func<int, int, int, byte> doorKind)
{
    private const int MapSize = 16;

    // OVL11.PAS:91-93, StartGame.
    public int Column { get; private set; } = 15;

    public int Row { get; private set; } = 1;

    public int Facing { get; private set; } = 6;

    public bool Searching { get; private set; }

    public GameClock Clock { get; private set; } = new();

    /// <summary>Told the minutes each step or look takes, for what times out as they pass.</summary>
    public Action<int>? MinutesPassed { get; set; }

    /// <summary>Puts the party where a saved game has it (OVL17.PAS:LoadGame).</summary>
    public void Restore(int column, int row, int facing, bool searching, IReadOnlyList<long> clock)
    {
        Clock = new GameClock(clock);
        Column = column;
        Row = row;
        Facing = facing;
        Searching = searching;
    }

    /// <summary>Puts the party where a script moved or turned it, kept on the 16x16 map.</summary>
    public void Place(int column, int row, int facing)
    {
        Column = Math.Clamp(column, 0, MapSize - 1);
        Row = Math.Clamp(row, 0, MapSize - 1);
        Facing = facing;
    }

    public void TurnLeft() => Facing = (Facing + 6) % 8;

    public void TurnRight() => Facing = (Facing + 2) % 8;

    public void TurnAround() => Facing = (Facing + 4) % 8;

    /// <summary>The Search command (OVL14.PAS:375).</summary>
    public void ToggleSearch() => Searching = !Searching;

    /// <summary>The Look command (OVL14.PAS:377-383): ten minutes pass.</summary>
    // Unimplemented: the area's search script, which Look runs (phase 3).
    public void Look()
    {
        Clock.Advance(GameClockUnit.TenMinutes, 1);
        MinutesPassed?.Invoke(10);
    }

    /// <summary>Minutes pass where the party stands.</summary>
    public void Pass(int minutes)
    {
        Clock.Advance(GameClockUnit.Minute, minutes);
        MinutesPassed?.Invoke(minutes);
    }

    public StepResult Forward()
    {
        var kind = doorKind(Column, Row, Facing);
        if (kind == 0)
        {
            return StepResult.Wall;
        }
        // Unimplemented: Bash, Pick and Knock on a locked door (OVL14.PAS, DoWildernessMenu); they need characters
        // (phase 2), so a locked door only stops the party.
        if (kind != 1)
        {
            return StepResult.Locked;
        }
        var column = Column + (Facing == 2 ? 1 : Facing == 6 ? -1 : 0);
        var row = Row + (Facing == 4 ? 1 : Facing == 0 ? -1 : 0);
        // Unimplemented: the area's step script, which decides what leaving the map does (OVL14.PAS:ClampPartyPosition,
        // phase 3). Without it the party stays on the map.
        if (column is < 0 or >= MapSize || row is < 0 or >= MapSize)
        {
            return StepResult.LeftMap;
        }
        Column = column;
        Row = row;
        // OVL14.PAS:MoveParty: a minute a step, ten while searching.
        Clock.Advance(Searching ? GameClockUnit.TenMinutes : GameClockUnit.Minute, 1);
        MinutesPassed?.Invoke(Searching ? 10 : 1);
        return StepResult.Moved;
    }
}
