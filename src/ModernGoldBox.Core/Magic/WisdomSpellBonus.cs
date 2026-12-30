namespace ModernGoldBox.Core.Magic;

/// <summary>
/// A cleric's extra spell slots for Wisdom (CoK classcal.pas:234-256, DKK classcal.pas:193-215, PoR OVL23.PAS:89-99, whose
/// spells stop at level 3).
/// </summary>
public static class WisdomSpellBonus
{
    private static readonly (int Above, int SpellLevel)[] Bonuses = [(12, 1), (13, 1), (14, 2), (15, 2), (16, 3), (17, 4)];

    /// <summary>
    /// The spell level (from 1) of each slot the Wisdom is worth, one entry per slot. A game adds a slot only to a level
    /// that it has and that already holds one.
    /// </summary>
    public static IEnumerable<int> SpellLevels(int wisdom) =>
        Bonuses.Where(bonus => wisdom > bonus.Above).Select(bonus => bonus.SpellLevel);
}
