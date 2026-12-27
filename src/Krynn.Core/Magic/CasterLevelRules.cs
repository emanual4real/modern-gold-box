using Krynn.Core.Moons;

namespace Krynn.Core.Magic;

/// <summary>What the caster level reads of a character; each game's character type implements it.</summary>
public interface ICasterLevelSubject
{
    /// <summary>charRecord.classLevels[classId] (C_Class: 0 cleric, 3 paladin, 4 ranger, 5 mage, 7 knight).</summary>
    int ClassLevel(int classId);

    /// <summary>The creature's robe order, 0 for none.</summary>
    byte RobeOrder { get; }
}

/// <summary>
/// charhlp.pas GetCasterLevel (CoK 1457-1508, DKK 1464-1509), the part the games share. User decision 2026-12-23: both
/// games take DKK's knight and ranger levels as they are; CoK took 8 off the knight level for cleric spells and 8 off
/// the ranger level for mage spells, DKK does not. What stays per game is DKK's Stored Fireball (level 15 for a Fireball),
/// which its caller applies.
/// </summary>
/// <remarks>
/// User decision 2026-12-23: CoK's earlier-class levels (classLevels2, added while EarlierClassActive; charhlp.pas:1457-1508)
/// are not counted. No CoK code ever writes classLevels2 or dualClassThreshold, so dual classing never occurs in the
/// game; DKK has neither field.
/// </remarks>
public static class CasterLevelRules
{
    private const int Cleric = 0;
    private const int Paladin = 3;
    private const int Ranger = 4;
    private const int Mage = 5;
    private const int Knight = 7;
    private const int FirstCastingPaladinLevel = 9;

    /// <summary>The level without the item rule: 6 for a character with no casting class, otherwise by the spell's cast class.</summary>
    public static int Calculate(ICasterLevelSubject who, byte castClass, IRobeMoonSource? moon)
    {
        ArgumentNullException.ThrowIfNull(who);
        var cleric = who.ClassLevel(Cleric);
        var mage = who.ClassLevel(Mage);
        var knight = who.ClassLevel(Knight);
        var ranger = who.ClassLevel(Ranger);
        // DECIDED (user, 2026-12-24, Fix; CH-D4): charhlp.pas:1472-1480 (DKK) never read the Paladin level, so a character who is only
        // a Paladin casts at level 6. The port counts it as a cleric level from level 9, when a Paladin starts to cast (DKK magic.pas:540).
        var paladin = who.ClassLevel(Paladin) is >= FirstCastingPaladinLevel and var level ? level : 0;
        if (cleric == 0 && mage == 0 && knight < 9 && ranger < 8 && paladin == 0)
        {
            return 6;
        }

        return castClass switch
        {
            0 or 2 => Math.Max(Math.Max(cleric, knight), paladin),
            1 => Math.Max(0, ranger - 7),
            3 => Math.Max(mage + MoonAdjustment(who, moon), ranger),
            4 => 12,
            // SOURCE DEFECT (C# requirement): charhlp.pas:1471-1496 (DKK) and 1469-1500 (CoK) leave the result unset for a
            // cast class outside 0..4; it is 0 here.
            _ => 0,
        };
    }

    /// <summary>The item rule: a spell cast from an item is level 6, except a cast class 4 spell (charhlp.pas:1503-1505).</summary>
    public static int ForItem(int level, byte castClass, bool usedItem) => usedItem && castClass != 4 ? 6 : level;

    private static int MoonAdjustment(ICasterLevelSubject who, IRobeMoonSource? moon) =>
        moon is not null && who.ClassLevel(Mage) > 0 && who.RobeOrder > 0
            ? RobeRules.CasterLevelAdjustment(moon.RobeMoonPhase(who.RobeOrder), who.ClassLevel(Mage))
            : 0;
}
