using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Exploration;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Exploration;

/// <summary>What a step forward came to.</summary>
public enum StepResult
{
    Moved,
    Wall,
    Locked,

}

/// <summary>
/// The party in a 3D area: where it stands, which way it faces (0 north, 2 east, 4 south, 6 west), whether it is
/// searching, and the clock its steps advance (OVL14.PAS, HandleWildernessKeys, DoWildernessMenu and MoveParty).
/// </summary>
/// <param name="doorKind">What stands on a side of a cell (OVL29.PAS:DoorKindAt): 0 a wall, 1 open, 2 or 3 locked.</param>
public sealed class PartyExploration(Func<int, int, int, byte> doorKind)
{
    private const int MapSize = 16;
    private const byte Open = 1, Locked = 2, Held = 3;

    // PoR's memorized spell for the door menu (OVL14.PAS, KnockSpell).
    private const byte KnockSpell = 31;

    // The sides Bash and Pick have opened, or that came to a wall, until another map is loaded (the source changes the
    // loaded map).
    private readonly Dictionary<(int Column, int Row, int Facing), byte> doors = [];

    // OVL14.PAS:DoorMenuFlags: Bash and Pick are offered again after a step.
    private bool bashOpen = true;
    private bool pickOpen = true;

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
        ForgetDoors();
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

    /// <summary>What stands on a side of a cell, with the doors the party has opened.</summary>
    public byte DoorKind(int column, int row, int facing) =>
        doors.TryGetValue((column, row, facing), out var kind) ? kind : doorKind(column, row, facing);

    /// <summary>Another map is loaded: its doors are as the file has them.</summary>
    public void ForgetDoors()
    {
        doors.Clear();
        bashOpen = pickOpen = true;
    }

    /// <summary>
    /// The choices before the locked door ahead (OVL14.PAS, DoWildernessMenu), or null when there is none. With nothing
    /// left to try, the door counts as a wall from here on.
    /// </summary>
    // DECIDED (user, 2026-12-29): Knock is offered only when it is memorized, as in CoK; PoR OVL14.PAS:530-537 offers it
    // at a held door, to no effect, to any party with a magic-user.
    public DoorOptions? DoorMenu(IReadOnlyList<PoolCharacter> party)
    {
        ArgumentNullException.ThrowIfNull(party);
        if (DoorKind(Column, Row, Facing) is not (Locked or Held))
        {
            return null;
        }
        var options = new DoorOptions(
            bashOpen,
            pickOpen && party.Any(member => member.Level(CharacterClass.Thief) > 0),
            party.Any(member => KnockSlot(member) >= 0));
        if (options == default)
        {
            doors[(Column, Row, Facing)] = 0;
            return null;
        }
        return options;
    }

    /// <summary>The Bash, Pick or Knock the player chose; true when the door is open now.</summary>
    public bool TryDoor(char choice, IReadOnlyList<PoolCharacter> party, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(party);
        var opened = false;
        switch (choice)
        {
            case 'B':
                var bash = LockedDoorRules.Bash(
                    [.. party.Select(member => (member.Score(Ability.Strength), member.ExceptionalStrength))],
                    DoorKind(Column, Row, Facing) == Held, random);
                bashOpen &= !bash.ClearsBash;
                opened = bash.Opener is not null;
                break;
            case 'P':
                // A held lock cannot be picked; the try only uses up the choice.
                if (DoorKind(Column, Row, Facing) == Locked)
                {
                    opened = LockedDoorRules.Pick(
                        [.. party.Select(member => ((int)member.ThiefSkills[OpenLocks], member.Status == CreatureStatus.Okay))],
                        random).Opener is not null;
                }
                pickOpen = false;
                break;
            case 'K':
                foreach (var member in party)
                {
                    if (KnockSlot(member) is var slot and >= 0)
                    {
                        // DECIDED (user, 2026-12-29): OVL14.PAS:DoKnock empties the slot; the spell stays memorized.
                        member.MemorizedSpells[slot] = new(KnockSpell, true);
                        opened = true;
                        break;
                    }
                }
                break;
        }
        if (opened)
        {
            SetOpen(Column, Row, Facing);
            SetOpen(Column + StepColumn, Row + StepRow, (Facing + 4) % 8);
        }
        return opened;
    }

    private const int OpenLocks = 1;

    private static int KnockSlot(PoolCharacter member) =>
        Array.FindIndex(member.MemorizedSpells, held => held.Spell == KnockSpell && !held.Pending);

    private int StepColumn => Facing == 2 ? 1 : Facing == 6 ? -1 : 0;

    private int StepRow => Facing == 4 ? 1 : Facing == 0 ? -1 : 0;

    private void SetOpen(int column, int row, int facing)
    {
        if (column is >= 0 and < MapSize && row is >= 0 and < MapSize)
        {
            doors[(column, row, facing)] = Open;
        }
    }

    /// <summary>The step ahead is open and would leave the map (OVL14.PAS:ClampPartyPosition).</summary>
    public bool StepLeavesMap => DoorKind(Column, Row, Facing) != 0 &&
        (Column + StepColumn is < 0 or >= MapSize || Row + StepRow is < 0 or >= MapSize);

    /// <summary>Faces a compass direction, as the arrows do on the map of the land (OVL14.PAS:441-450).</summary>
    public void Face(int facing) => Facing = facing;

    /// <summary>A square of the map of the land takes twelve hours (OVL14.PAS:CheckMapCell).</summary>
    public void March()
    {
        Clock.Advance(GameClockUnit.Hour, 12);
        MinutesPassed?.Invoke(12 * 60);
    }

    public void TurnLeft() => Facing = (Facing + 6) % 8;

    public void TurnRight() => Facing = (Facing + 2) % 8;

    public void TurnAround() => Facing = (Facing + 4) % 8;

    /// <summary>The Search command (OVL14.PAS:375).</summary>
    public void ToggleSearch() => Searching = !Searching;

    /// <summary>The Look command (OVL14.PAS:377-383): ten minutes pass.</summary>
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

    /// <summary>The rounds of a fight, a minute each, during which the fight itself aged the party.</summary>
    public void PassFight(int rounds) => Clock.Advance(GameClockUnit.Minute, rounds);

    public StepResult Forward()
    {
        var kind = DoorKind(Column, Row, Facing);
        if (kind == 0)
        {
            return StepResult.Wall;
        }
        if (kind != Open)
        {
            return StepResult.Locked;
        }
        // OVL14.PAS:MoveParty (276-300): a step off one edge comes in at the other; the area's step script, which runs
        // first, has had the chance to take the party elsewhere.
        Column = (Column + StepColumn + MapSize) % MapSize;
        Row = (Row + StepRow + MapSize) % MapSize;
        bashOpen = pickOpen = true;
        // OVL14.PAS:MoveParty: a minute a step, ten while searching.
        Clock.Advance(Searching ? GameClockUnit.TenMinutes : GameClockUnit.Minute, 1);
        MinutesPassed?.Invoke(Searching ? 10 : 1);
        return StepResult.Moved;
    }
}
