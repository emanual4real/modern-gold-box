namespace Krynn.Core.Knights;

/// <summary>
/// Rules about the Knight class and its orders that CoK and DKK write
/// identically (compared 2026-12-23: chargen.pas KnightPromotionMenu and
/// AdvanceKnightOrder, charhlp.pas ClassSuborderIndex, classcal.pas
/// RecalcSpellSlots and gdconsts.pas requirement tables in both; cbtacts.pas
/// LeadershipRoll in DKK). What differs stays per game: the experience
/// tables, the hit points lost when a promotion drops a level (DKK folds the
/// top levels and uses ClassConAdj), and DKK's level-up flag.
/// </summary>
public static class KnightRules
{
    /// <summary>The class code of a Knight in both games (C_Class.KNIGHT).</summary>
    public const int ClassCode = 7;

    private static readonly byte[] SwordRequirements = [12, 9, 13, 9, 10, 3];
    private static readonly byte[] RoseRequirements = [15, 10, 13, 12, 15, 3];

    /// <summary>Order names, none first.</summary>
    public static readonly IReadOnlyList<string> Names = ["", "Crown", "Sword", "Rose"];

    /// <summary>The class sheet suffix, such as " of the Crown"; empty for no order (CoK and DKK viewchar.pas).</summary>
    public static string Title(byte order) => order is >= 1 and <= 3 ? " of the " + Names[order] : "";

    /// <summary>
    /// The class progression row of the order's spells, experience and saves
    /// (charhlp.pas ClassSuborderIndex, both games): Crown 3, Sword 4, Rose 5;
    /// null for any other value, which each game treats its own way.
    /// </summary>
    public static byte? SubOrderIndex(byte order) => order is >= 1 and <= 3 ? (byte)(order + 2) : null;

    /// <summary>
    /// The cleric spell progression a Knight above level 5 adds (classcal.pas
    /// 119-137 CoK, DKK equivalent): none in the Crown, row 4 for the Sword, row
    /// 5 for any other order.
    /// </summary>
    public static byte? SpellProgressionRow(byte order) => order == 1 ? null : order == 2 ? (byte)4 : (byte)5;

    /// <summary>
    /// The lowest Knight level that may petition for the next order: 3 for the
    /// Crown (to join the Sword), 4 for the Sword (to join the Rose).
    /// </summary>
    public static int PetitionMinimumLevel(byte order) => order == 1 ? 3 : 4;

    /// <summary>
    /// The class progression row whose experience a petition (and a promotion's
    /// level check) is measured against: row 4 for the Crown, row 5 for the Sword.
    /// </summary>
    public static int PromotionExperienceRow(byte order) => order == 1 ? 4 : 5;

    /// <summary>The minimum base abilities (Strength to Charisma) to join the order after <paramref name="order"/>.</summary>
    public static IReadOnlyList<byte> PromotionRequirements(byte order) => order == 1 ? SwordRequirements : RoseRequirements;

    /// <summary>True when every base ability reaches the promotion's minimum.</summary>
    public static bool MeetsPromotionRequirements(byte order, IReadOnlyList<int> baseAbilities)
    {
        var minimums = PromotionRequirements(order);
        for (var ability = 0; ability < minimums.Count; ability++)
        {
            if (baseAbilities[ability] < minimums[ability])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The base of a leadership roll by order: 20, 40 or 80, plus 5 a point of
    /// Charisma over 13 (DKK cbtacts.pas:2193-2206); 0 for any other order.
    /// </summary>
    public static int LeadershipBase(byte order) => order switch { 1 => 20, 2 => 40, 3 => 80, _ => 0 };
}
