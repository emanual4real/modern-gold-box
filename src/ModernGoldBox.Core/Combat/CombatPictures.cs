namespace ModernGoldBox.Core.Combat;

/// <summary>One picture of a missile's flight: the combat sprite cell (iconAnimations[cell, half]), and whether it is drawn mirrored.</summary>
/// <param name="Cell">The animation slot, 13 and up (COMSPR entry <c>Cell - 13</c>).</param>
/// <param name="Half">The picture's pose, 0 or 1 (COMSPR entry plus 128).</param>
public readonly record struct MissileFrame(byte Cell, byte Half, bool Mirror);

/// <summary>
/// Something flying across the arena as the screen shows it: the pictures, the pace, the sounds and where the picture is at each step. The
/// positions are in thirds of an arena cell. What flies, and along what path, is the game's to say.
/// </summary>
/// <param name="Frames">The pictures in turn; the icon cycles through them one per step.</param>
/// <param name="Pace">The pause after each step, in milliseconds.</param>
/// <param name="Sounds">The sound commands sent as the flight starts, in order.</param>
/// <param name="Positions">The icon's position at each step, in arena thirds; the last is the defender's cell.</param>
/// <param name="Burst">What bursts at the end of a spell's flight (charhlp.pas:ScatterCombatIcon), or null.</param>
public record FlightPath(
    IReadOnlyList<MissileFrame> Frames, int Pace, IReadOnlyList<ushort> Sounds, IReadOnlyList<(int X, int Y)> Positions, ScatterBurst? Burst = null)
{
    /// <summary>The thirds of a cell the arena is measured in for the flight (pathing from cell * 3).</summary>
    public const int Thirds = 3;

    // charhlp.pas:BuildIconFacings (DKK 1073-1079): the four turns of a spinning thing.
    public static MissileFrame[] Spinning(byte cell) =>
        [new(cell, 0, false), new(cell, 0, true), new(cell, 1, true), new(cell, 1, false)];
}

/// <summary>charhlp.pas:ScatterCombatIcon (DKK 1808-1853): pictures of an animation slot strewn in rings round an arena cell, <c>Radius * 3 + 1</c> rings.</summary>
public sealed record ScatterBurst(byte Cell, int Radius, int X, int Y, ushort Sound);

/// <summary>One step of a creature across the arena, as the screen shows it (cbtacts.pas:CombatMoveCreature, DKK 425-472).</summary>
/// <param name="Quick">The creature is quick-fighting (a party member the computer plays): the view follows it 3 cells, not 1.</param>
public sealed record MoveStep<TCreature>(TCreature Creature, int FromX, int FromY, int ToX, int ToY, bool Quick)
    where TCreature : CombatCreature;

/// <summary>What the arena view reads of a fight.</summary>
public interface ICombatScene<TCreature>
    where TCreature : CombatCreature
{
    /// <summary>GDVars.creatures: everyone in the fight, slot 1 first.</summary>
    IReadOnlyList<TCreature> Creatures { get; }

    CombatMap<TCreature> Map { get; }

    CombatArenaGrid Arena { get; }
}
