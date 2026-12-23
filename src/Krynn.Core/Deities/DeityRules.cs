namespace Krynn.Core.Deities;

/// <summary>
/// Rules about a cleric's god that CoK and DKK write identically (compared
/// 2026-12-23: classcal.pas, chargen.pas, camp.pas, magic.pas, cbtacts.pas in
/// both). What each god grants (gift spells) stays per game, because spell ids
/// are per game.
/// </summary>
public static class DeityRules
{
    /// <summary>Whether a cleric of this god casts cleric spells: every god except Reorx (deity 6) grants them.</summary>
    public static bool GrantsClericSpells(sbyte deity) => deity != (sbyte)Deity.Reorx;

    /// <summary>Names by deity id, None first (CoK gdconsts.pas:388, DKK gdconsts.pas:421).</summary>
    public static readonly IReadOnlyList<string> Names =
        ["None", "Paladine", "Majere", "Kiri-Jolith", "Mishakal", "Sirrion", "Reorx", "Shinare"];

    /// <summary>The name of a deity id, or null when it has none.</summary>
    public static string? NameOf(int deity) => (uint)deity < (uint)Names.Count ? Names[deity] : null;

    /// <summary>
    /// The gods a new cleric may pick: a dwarf only Reorx, anyone else the
    /// seven (CoK chargen.pas:478-485, DKK chargen.pas:508-517).
    /// </summary>
    public static IReadOnlyList<sbyte> Choices(bool isDwarf) => isDwarf ? [6] : [1, 2, 3, 4, 5, 6, 7];

    /// <summary>
    /// The progression row (0 or 1) of a cleric's hit points, saves and slots:
    /// 0 for a deity of 4 or below, 1 above (CoK classcal.pas:102 and 243,
    /// charhlp.pas:1792; DKK classcal.pas:61 and 202, charhlp.pas:1762).
    /// </summary>
    public static byte ProgressionIndex(sbyte deity) => FollowsGoodGod(deity) ? (byte)0 : (byte)1;

    /// <summary>
    /// True for a deity of 4 or below (none included), the test several sources write as
    /// <c>deity &lt;= 4</c> (CoK chargen.pas:743, 1577; DKK chargen.pas:789, viewchar.pas:1370).
    /// </summary>
    public static bool FollowsGoodGod(sbyte deity) => deity <= 4;

    /// <summary>
    /// The alignment choices a deity allows, a bit per choice: none (0) allows all,
    /// 1-4 allow $15 and 5-7 allow $2E (DKK chargen.pas:539-576; CoK chargen.pas:506-530).
    /// </summary>
    public static byte AlignmentMask(sbyte deity) => deity switch
    {
        0 => 0xFF,
        <= 4 => 0x15,
        _ => 0x2E,
    };

    /// <summary>
    /// What a deity adds to a character's THAC0 base: 1 for Kiri-Jolith, and 1
    /// for Reorx with a mountain or hill dwarf (CoK classcal.pas:197-198, DKK
    /// classcal.pas:169-170).
    /// </summary>
    public static int Thac0Bonus(sbyte deity, bool isDwarf)
        => deity == (sbyte)Deity.KiriJolith || deity == (sbyte)Deity.Reorx && isDwarf ? 1 : 0;

    /// <summary>
    /// Mishakal's clerics heal and wound more: Cure Light, Serious and Critical
    /// Wounds and the cause spells add a die (CoK magic.pas:90, 236, 259; DKK
    /// magic.pas:83, 236, 273).
    /// </summary>
    public static bool HealsBonus(sbyte deity) => deity == (sbyte)Deity.Mishakal;

    /// <summary>
    /// How many deity-gift slots (the cleric's special list) a god allows:
    /// Mishakal 3, Reorx none, the others 1 (CoK camp.pas:215-228, DKK camp.pas:204-219).
    /// </summary>
    public static int SpecialListAllowance(sbyte deity) => deity switch
    {
        (sbyte)Deity.Mishakal => 3,
        (sbyte)Deity.Reorx => 0,
        _ => 1,
    };

    /// <summary>
    /// Clerics of Majere turn undead on a better table column (CoK cbtacts.pas:701,
    /// DKK cbtacts.pas:706).
    /// </summary>
    public static bool TurnsUndeadBetter(sbyte deity) => deity == (sbyte)Deity.Majere;
}
