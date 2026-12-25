using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>One picture of a missile's flight: the combat sprite cell (iconAnimations[cell, half]), and whether it is drawn mirrored.</summary>
/// <param name="Cell">The animation slot, 13 and up (COMSPR entry <c>Cell - 13</c>).</param>
/// <param name="Half">The picture's pose, 0 or 1 (COMSPR entry plus 128).</param>
public readonly record struct MissileFrame(byte Cell, byte Half, bool Mirror);

/// <summary>
/// cbtacts.pas:AnimateMissile (1286-1352) with charhlp.pas:CopyIconFacing, BuildIconFacings (1056-1079) and CombatAnimateMovingIcon
/// (1081-1252): what flies from the attacker to the defender, which sounds play, and where the icon is at each step. The flight's
/// positions are in thirds of an arena cell, 8 pixels each.
/// </summary>
/// <param name="Frames">The pictures in turn; the icon cycles through them one per step.</param>
/// <param name="Pace">The pause after each step, in milliseconds.</param>
/// <param name="Sounds">The sound commands sent as the flight starts, in order.</param>
/// <param name="Positions">The icon's position at each step, in arena thirds; the last is the defender's cell.</param>
/// <param name="Burst">What bursts at the end of a spell's flight (charhlp.pas:ScatterCombatIcon), or null.</param>
public sealed record MissileFlight(
    IReadOnlyList<MissileFrame> Frames, int Pace, IReadOnlyList<ushort> Sounds, IReadOnlyList<(int X, int Y)> Positions, ScatterBurst? Burst = null)
{
    /// <summary>
    /// What the spell did to the creatures it struck once this stretch had flown (the bolt strikes each creature as it reaches it,
    /// magic.pas:1990-1991); the screen shows these before the next flight.
    /// </summary>
    public List<CombatCue> After { get; } = [];

    /// <summary>gdconsts.pas:spellSound, fireballSound and lightningSound (1426-1444).</summary>
    public const ushort SpellSound = 2;
    public const ushort FireballSound = 11;
    public const ushort LightningSound = 8;

    private const byte BoltCell = 18;
    private const byte LightningCell = 19;

    /// <summary>gdconsts.pas:missileSound, missileSound2 and damageSound (1434-1446).</summary>
    public const ushort MissileSound = 12;
    public const ushort MissileSound2 = 6;
    public const ushort DamageSound = 9;

    /// <summary>The thirds of a cell the arena is measured in for the flight (pathing from cell * 3).</summary>
    public const int Thirds = 3;

    /// <summary>
    /// cbtacts.pas:AnimateMissile: the pictures, pace and sounds for an item type (arrows and bolts 5, 7, 12, 30, 66 fly in the facing of the
    /// shot; 2, 3, 6 and 54, 55 spin; 28, 29, 67 are the two-picture shots; any other thing thrown is the two-picture object).
    /// </summary>
    public static (IReadOnlyList<MissileFrame> Frames, int Pace, IReadOnlyList<ushort> Sounds) Describe(byte itemType, byte direction)
    {
        switch (itemType)
        {
            case 5 or 7 or 12 or 30 or 66:
                MissileFrame frame;
                if ((direction & 1) != 0)
                {
                    frame = direction is (byte)GridDirection.SouthEast or (byte)GridDirection.SouthWest
                        ? new MissileFrame(14, 1, direction == (byte)GridDirection.SouthWest)
                        : new MissileFrame(14, 0, direction == (byte)GridDirection.NorthWest);
                }
                else
                {
                    frame = new MissileFrame((byte)(direction % 4 + 13), (byte)(direction / 4), false);
                }
                return ([frame], 10, [MissileSound, MissileSound]);
            case 2 or 3 or 6:
                return (Spinning(16), 50, [MissileSound, DamageSound]);
            case 54 or 55:
                return (Spinning(17), 50, [MissileSound, MissileSound2]);
            case 28 or 29 or 67:
                return ([new MissileFrame(21, 0, false), new MissileFrame(21, 1, false)], 10, [MissileSound, MissileSound2]);
            default:
                return ([new MissileFrame(20, 0, false), new MissileFrame(20, 1, false)], 20, [MissileSound, DamageSound]);
        }
    }

    // charhlp.pas:BuildIconFacings (1073-1079): the four turns of a spinning thing.
    public static MissileFrame[] Spinning(byte cell) =>
        [new(cell, 0, false), new(cell, 0, true), new(cell, 1, true), new(cell, 1, false)];

    /// <summary>
    /// The flight of a weapon between two arena cells, or null when they are too close for one (charhlp.pas:1118, a path under four
    /// steps). The icon is drawn after each third of a cell but the last, then on the defender's cell (1117-1252).
    /// </summary>
    // PORT DEFECT: charhlp.pas:1128-1250 move the view along a long shot, a pass at a time, when an end is outside it; the flight is one
    // line in the view as it stands (CombatView centres the view on a shot that is out of it).
    public static MissileFlight? Plan(byte itemType, RoundCreature attacker, RoundCreature defender)
    {
        var direction = CombatDirections.DirTowardTarget(attacker.X, attacker.Y, defender.X, defender.Y);
        var (frames, pace, sounds) = Describe(itemType, direction);
        return PlanPath(frames, pace, sounds, attacker.X, attacker.Y, defender.X, defender.Y, null);
    }

    /// <summary>
    /// magic.pas:1033-1062 (CastSpell in combat), 1253-1262 (ApplyEffectToTargets) and the other casts: the spell's bolt, four pictures at a pace
    /// of 30 from the caster's cell to the target cell, with the sound of the spell, and for the area spells the burst at the end.
    /// </summary>
    public static MissileFlight? PlanSpell(byte spellId, int fromX, int fromY, int toX, int toY, bool inDungeon, bool withBurst = true)
    {
        var sound = spellId switch
        {
            47 => FireballSound,
            51 => LightningSound,
            _ => SpellSound,
        };
        // magic.pas:1052-1062: stinking cloud and cloudkill scatter their clouds, the fireballs and the ice storm theirs.
        var burst = !withBurst ? null : spellId switch
        {
            34 => new ScatterBurst(26, 1, toX, toY, FireballSound),
            91 => new ScatterBurst(27, 1, toX, toY, FireballSound),
            64 or 47 or 108 => new ScatterBurst(24, !inDungeon || spellId == 64 ? 2 : 3, toX, toY, FireballSound),
            87 => new ScatterBurst(25, 2, toX, toY, FireballSound),
            _ => null,
        };
        // magic.pas:1036-1041 send the spell's sound before the bolt, whether or not one flies: a spell on the caster's own cell (Prayer) still sounds.
        return PlanPath(Spinning(BoltCell), 30, [sound], fromX, fromY, toX, toY, burst)
            ?? new MissileFlight(Spinning(BoltCell), 30, [sound], []);
    }

    /// <summary>effhndlr.pas:1392-1394 (EffImmolate): the small burst of flames about the creature's own cell, with no flight before it.</summary>
    public static MissileFlight PlanImmolation(int x, int y) => new([], 0, [], [], new ScatterBurst(24, 1, x, y, FireballSound));

    /// <summary>
    /// magic.pas:1990 (LightningPath): one stretch of the bolt, four pictures at a pace of 50 from the cell it left to the cell it reached. The
    /// path builds the facings of animation cell 19 first (magic.pas:1958), so its stretches show the lightning pictures, not the cast bolt's cell 18.
    /// </summary>
    public static MissileFlight? PlanStretch(int fromX, int fromY, int toX, int toY) =>
        PlanPath(Spinning(LightningCell), 50, [], fromX, fromY, toX, toY, null);

    /// <summary>
    /// magic.pas:2672-2674 (gaze: cell 18, 4 pictures, pace 50), 2705-2708 (lightning breath: cell 19, 4, 50) and 2763-2768 (dragon breath: cell
    /// 18, 1, 30): a creature's breath or gaze from its own cell to the cell aimed at.
    /// </summary>
    public static MissileFlight? PlanAimed(byte cell, int pictures, int pace, int fromX, int fromY, int toX, int toY) =>
        PlanPath(Spinning(cell).Take(pictures).ToArray(), pace, [], fromX, fromY, toX, toY, null);

    private static MissileFlight? PlanPath(
        IReadOnlyList<MissileFrame> frames, int pace, IReadOnlyList<ushort> sounds, int fromX, int fromY, int toX, int toY, ScatterBurst? burst)
    {
        var startX = Math.Clamp(fromX, 0, CombatArena.Width - 1);
        var startY = Math.Clamp(fromY, 0, CombatArena.Height - 1);
        var endX = Math.Clamp(toX, 0, CombatArena.Width - 1);
        var endY = Math.Clamp(toY, 0, CombatArena.Height - 1);
        var stepper = new GridPathStepper(new GridPoint(startX * Thirds, startY * Thirds), new GridPoint(endX * Thirds, endY * Thirds));
        var points = new List<(int X, int Y)>();
        while (stepper.Next())
        {
            points.Add((stepper.Current.X, stepper.Current.Y));
        }
        // charhlp.pas:1117-1118: the source's list holds one entry more than the steps, and a list under four gives no flight.
        if (points.Count + 1 < 4)
        {
            // A burst on the caster's own cell still shows, with no flight before it.
            return burst is null ? null : new MissileFlight(frames, pace, sounds, [], burst);
        }
        // The last step is the target's cell, which is drawn on its own (1224-1250).
        var positions = points.Take(points.Count - 1).ToList();
        positions.Add((endX * Thirds, endY * Thirds));
        return new MissileFlight(frames, pace, sounds, positions, burst);
    }
}

/// <summary>charhlp.pas:ScatterCombatIcon (1808-1853): pictures of an animation slot strewn in rings round an arena cell, <c>Radius * 3 + 1</c> rings.</summary>
public sealed record ScatterBurst(byte Cell, int Radius, int X, int Y, ushort Sound);

/// <summary>One step of a creature across the arena, as the screen shows it (cbtacts.pas:CombatMoveCreature, 425-472).</summary>
/// <param name="Quick">The creature is quick-fighting (a party member the computer plays): the view follows it 3 cells, not 1.</param>
public sealed record MoveStep(RoundCreature Creature, int FromX, int FromY, int ToX, int ToY, bool Quick);
