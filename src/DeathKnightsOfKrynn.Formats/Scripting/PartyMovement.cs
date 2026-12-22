using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The party's turns and steps in the 3D view (explore.pas: the arrow row of
/// MapMainMenu, lines 92-113, MoveForward, ResolveMovement and
/// MovePartyForward3D), acting on the machine's memory.
/// </summary>
// Unimplemented: the step sound (explore.pas:48) and its 50 ms pause; and
// ageing and effect time-outs when the clock advances (gametime.pas:TimeOutEffects,
// ValidateClock lines 144-163 age the party at year 256).
public sealed class PartyMovement(ScriptMachine machine)
{
    public const ushort SearchFlagsAddress = 0x7ECA;
    public const ushort MoveLockedAddress = 0x7EC9;
    public const ushort LeaveMapAddress = 0x7ED5;
    public const ushort WildXAddress = 0x4BC3;
    public const ushort WildYAddress = 0x4BC4;
    public const ushort PreviousXAddress = 0x4BF0;
    public const ushort PreviousYAddress = 0x4BF1;
    public const ushort AutomapLockAddress = 0x4BFB;
    public const ushort WildOnAddress = 0x4CF7;
    private const ushort InDungeonAddress = 0x4BE6;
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

    /// <summary>zone0^.inDungeon = 0: the party is on the overland map (eclvm.pas:1752).</summary>
    public bool Overland => Memory[InDungeonAddress] == 0;

    /// <summary>zone0^.wildOn = 1: overland travel is live (charhlp.pas:521, explore.pas:149).</summary>
    public bool WildernessOn => Memory[WildOnAddress] == 1;

    /// <summary>The first bit of the search flags: the party is searching, so a step takes ten minutes (explore.pas:59).</summary>
    public bool Searching => (Memory[SearchFlagsAddress] & SearchMask) != 0;

    /// <summary>The Search word of the map menu (explore.pas:119-122): searching on or off.</summary>
    public void ToggleSearch() => Memory[SearchFlagsAddress] = (byte)(Memory[SearchFlagsAddress] ^ SearchMask);

    /// <summary>
    /// The Look word of the map menu (explore.pas:123-128): the second bit of the search flags and a turn (ten minutes) of time. The
    /// script machine's <see cref="ScriptMachine.Look"/> then runs the after-move script once.
    /// </summary>
    public void BeginLook()
    {
        Memory[SearchFlagsAddress] = (byte)(Memory[SearchFlagsAddress] | 0x02);
        AdvanceTime(2);
    }

    /// <summary>The overland menu's arrow keys, which set only the facing (explore.pas:174-183); the step follows.</summary>
    public void FaceOverland(int direction) => Memory.Facing = (MapFacing)(direction & 7);

    /// <summary>
    /// The arrow row's Up as the game plays it: the before-move script, the
    /// step, then the after-move script (eclvm.pas:GameLoop). Nothing happens
    /// until the events are enumerated.
    /// </summary>
    public IEnumerable<ScriptEvent> StepWithScripts()
    {
        if (Overland)
        {
            // OVERLAND: no MoveForward; ResolveMovement moves the party marker (explore.pas:233-235).
            return machine.MoveParty(ResolveOverland);
        }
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

    /// <summary>explore.pas:ResolveMovement, OVERLAND branch (233-235), and MovePartyWilderness (66-81).</summary>
    // PORT DEFECT: the source also hides and redraws the party cursor on the overland map (MapCurs) and prints the status line; the
    // screens do that.
    private void ResolveOverland()
    {
        if (Memory[MoveLockedAddress] == SuppressedMovement)
        {
            Memory[MoveLockedAddress] = 0;
            return;
        }
        Memory[PreviousXAddress] = Memory[WildXAddress];
        Memory[PreviousYAddress] = Memory[WildYAddress];
        var facing = (int)Memory.Facing & 7;
        var nx = Memory[WildXAddress] + OverlandDeltaX[facing];
        var ny = Memory[WildYAddress] + OverlandDeltaY[facing];
        // ShortInt arithmetic, then clamped to columns 0..37 and rows 0..14.
        nx = Math.Clamp(nx, 0, 37);
        ny = Math.Clamp(ny, 0, 14);
        Memory[WildXAddress] = (byte)nx;
        Memory[WildYAddress] = (byte)ny;
        // GameTime.AdvanceTime(12, 3): twelve hours.
        AdvanceTime(3, 12);
    }

    // gdconsts.pas:directionX and directionY, lines 1497-1499.
    private static readonly int[] OverlandDeltaX = [0, 1, 1, 1, 0, -1, -1, -1];
    private static readonly int[] OverlandDeltaY = [-1, -1, 0, 1, 1, 1, 0, -1];

    /// <summary>gametime.pas:AdvanceTime, lines 176-191: <paramref name="amount"/> of one unit.</summary>
    private void AdvanceTime(int unit, int amount = 1)
    {
        var clock = new int[7];
        for (var index = 0; index < clock.Length; index++)
        {
            clock[index] = Memory[(ushort)(ClockAddress + index)];
        }
        clock[unit] += amount;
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
