namespace Krynn.Core.Moons;

/// <summary>
/// Rules about a mage's robe order that CoK and DKK write identically
/// (compared 2026-12-23: magic.pas AddAllScrollSpells CoK 698-715 and DKK 448;
/// classcal.pas CoK 154 and DKK charhlp.pas 1773; charhlp.pas GetCasterLevel
/// CoK 1501-1508 and DKK 1488-1496).
/// </summary>
public static class RobeRules
{
    /// <summary>Names by robe order, none first (CoK and DKK gdconsts.pas robeOrderNames).</summary>
    public static readonly IReadOnlyList<string> Names = ["", "White", "Red", "Black"];

    /// <summary>Scroll identification-mask bit of the White Robe order's scrolls (magic.pas, both games).</summary>
    public const byte WhiteScrollBit = 0x20;

    /// <summary>Scroll identification-mask bit of the Red Robe order's scrolls (magic.pas, both games).</summary>
    public const byte RedScrollBit = 0x10;

    /// <summary>
    /// True when a scroll's identification mask marks it for the robe order:
    /// bit $20 for White, $10 for Red. Black Robe scrolls are never matched, as
    /// in both sources.
    /// </summary>
    public static bool ScrollSuits(byte robeOrder, byte unidentifiedMask)
        => robeOrder == (byte)RobeOrder.White && (unidentifiedMask & WhiteScrollBit) != 0
            || robeOrder == (byte)RobeOrder.Red && (unidentifiedMask & RedScrollBit) != 0;

    /// <summary>
    /// The mage row of each game's own slot progression table: 7 for White, 8
    /// for every other order. The tables differ between the games; the choice
    /// of row does not.
    /// </summary>
    public static byte MageProgressionRow(byte robeOrder)
        => robeOrder == (byte)RobeOrder.White ? (byte)7 : (byte)8;

    /// <summary>
    /// What the robe order's moon phase does to a robed mage's caster level:
    /// phase 0 takes a level off, phase 2 adds one above mage level 5.
    /// </summary>
    public static int CasterLevelAdjustment(byte moonPhase, int mageLevel) => moonPhase switch
    {
        0 => -1,
        2 when mageLevel > 5 => 1,
        _ => 0,
    };
}
