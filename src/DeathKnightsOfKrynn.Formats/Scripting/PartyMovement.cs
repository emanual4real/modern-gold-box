using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The party's turns and steps in the 3D view (explore.pas: the arrow row of
/// MapMainMenu, lines 92-113, MoveForward, ResolveMovement and
/// MovePartyForward3D), acting on the machine's memory.
/// </summary>
// Unimplemented: the overland map's step (MovePartyWilderness, explore.pas:66-81)
// and menu; the step sound (explore.pas:48) and its 50 ms pause; the
// before-move and after-move script entries the game runs around a step; and
// ageing and effect time-outs when the clock advances (gametime.pas:TimeOutEffects,
// ValidateClock lines 144-163 age the party at year 256).
public sealed class PartyMovement(ScriptMachine machine)
{
    public const ushort SearchFlagsAddress = 0x7ECA;
    public const ushort MoveLockedAddress = 0x7EC9;
    public const ushort LeaveMapAddress = 0x7ED5;
    private const ushort ClockAddress = 0x4BC6;
    private const ushort MoonPhaseAddress = 0x4CF9;
    private const ushort MoonCounterAddress = 0x4CFC;
    private const byte SearchMask = 0x01;
    private const byte SuppressedMovement = 255;

    // gdconsts.pas:clockUnitScale, line 2013, and ClockDisplay's limits, gametime.pas:50-52.
    private static readonly int[] ClockScale = [10, 10, 6, 24, 30, 12, 256];
    private static readonly int[] MoonLimit = [8, 1, 6];

    private ScriptMemory Memory => machine.Memory;

    /// <summary>The arrow row's Left: a quarter turn.</summary>
    public void TurnLeft() => Turn(6);

    /// <summary>The arrow row's Right: a quarter turn.</summary>
    public void TurnRight() => Turn(2);

    /// <summary>The arrow row's Down: about face.</summary>
    public void TurnAround() => Turn(4);

    /// <summary>
    /// The arrow row's Up, then the step the script machine takes after the
    /// menu returns. Returns whether the party moved.
    /// </summary>
    public bool StepForward()
    {
        if (machine.Map is not { } map)
        {
            return false;
        }
        MoveForward(map);
        return ResolveMovement(map);
    }

    /// <summary>
    /// The arrow row's Up as the game plays it: the before-move script, the
    /// step, then the after-move script (eclvm.pas:GameLoop). Nothing happens
    /// until the events are enumerated.
    /// </summary>
    public IEnumerable<ScriptEvent> StepWithScripts()
    {
        if (machine.Map is { } map)
        {
            MoveForward(map);
        }
        return machine.MoveParty(() =>
        {
            if (machine.Map is { } current)
            {
                ResolveMovement(current);
            }
        });
    }

    private void Turn(int quarterTurns)
    {
        Memory.Facing = (MapFacing)(((int)Memory.Facing + quarterTurns) % 8);
        Memory.WallAhead = machine.Map is { } map
            ? map.WallType(OntoMap(Memory.X), OntoMap(Memory.Y), Memory.Facing)
            : (byte)0;
    }

    /// <summary>explore.pas:MoveForward, lines 28-43.</summary>
    private void MoveForward(GeoMap map)
    {
        Memory[LeaveMapAddress] = 0;
        if (map.BarrierType(OntoMap(Memory.X), OntoMap(Memory.Y), Memory.Facing) == 0)
        {
            return;
        }
        var (dx, dy) = Delta(Memory.Facing);
        var nextX = Memory.X + dx;
        var nextY = Memory.Y + dy;
        // The party is already on the edge, so the clamp leaves its place.
        if (nextX is > 15 or < 0 || nextY is > 15 or < 0)
        {
            Memory[LeaveMapAddress] = 1;
        }
    }

    /// <summary>explore.pas:ResolveMovement, lines 217-239, and MovePartyForward3D, 47-62.</summary>
    private bool ResolveMovement(GeoMap map)
    {
        if (Memory[MoveLockedAddress] == SuppressedMovement)
        {
            Memory[MoveLockedAddress] = 0;
            return false;
        }
        if (map.BarrierType(OntoMap(Memory.X), OntoMap(Memory.Y), Memory.Facing) != 1)
        {
            return false;
        }
        var (dx, dy) = Delta(Memory.Facing);
        Memory.X = OntoMap(Memory.X + dx);
        Memory.Y = OntoMap(Memory.Y + dy);
        Memory.WallAhead = map.WallType(Memory.X, Memory.Y, Memory.Facing);
        Memory.Event = map.EventAt(Memory.X, Memory.Y);
        // A minute, or ten while searching (explore.pas:57-58).
        if ((Memory[SearchFlagsAddress] & SearchMask) != 0)
        {
            AdvanceTime(2);
        }
        else
        {
            AdvanceTime(1);
        }
        return true;
    }

    /// <summary>gametime.pas:AdvanceTime, lines 176-191, for one unit.</summary>
    private void AdvanceTime(int unit)
    {
        var clock = new int[7];
        for (var index = 0; index < clock.Length; index++)
        {
            clock[index] = Memory[(ushort)(ClockAddress + index)];
        }
        clock[unit]++;
        // ValidateClock, lines 144-163. The year has nothing above it.
        for (var index = 0; index < 6; index++)
        {
            if (clock[index] >= ClockScale[index])
            {
                clock[index + 1]++;
                clock[index] -= ClockScale[index];
                if (index == 3)
                {
                    StepMoons();
                }
            }
        }
        for (var index = 0; index < clock.Length; index++)
        {
            // The year is a byte here (gametime.md): 256 is stored as 0.
            Memory[(ushort)(ClockAddress + index)] = (byte)clock[index];
        }
    }

    /// <summary>gametime.pas:ClockDisplay, lines 28-57: once a day.</summary>
    private void StepMoons()
    {
        for (var moon = 0; moon < 3; moon++)
        {
            var counter = (ushort)(MoonCounterAddress + moon);
            var phase = (ushort)(MoonPhaseAddress + moon);
            if (Memory[counter] >= MoonLimit[moon])
            {
                Memory[phase] = Memory[phase] >= 3 ? (byte)0 : (byte)(Memory[phase] + 1);
                Memory[counter] = 0;
            }
            else
            {
                Memory[counter]++;
            }
        }
    }

    // view3d.pas:GetMapEvent and GetWallType, lines 233-236: a coordinate off
    // the map is brought on to the far edge.
    private static int OntoMap(int coordinate) => coordinate > 15 ? 0 : coordinate < 0 ? 15 : coordinate;

    // gdconsts.pas:directionX and directionY, lines 1497-1499.
    private static (int X, int Y) Delta(MapFacing facing) => facing switch
    {
        MapFacing.North => (0, -1),
        MapFacing.East => (1, 0),
        MapFacing.South => (0, 1),
        _ => (-1, 0),
    };
}
