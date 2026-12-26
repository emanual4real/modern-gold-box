using Krynn.Core.Spells;
using ModernGoldBox.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Magic;

/// <summary>GDConsts.spellNames (gdconsts.pas:1631-), by spell id 1..114 (the shared names), and spellLevelLabels (1282-). Some ids have no name.</summary>
public static class SpellNames
{
    private const byte SpellCount = 114;

    // Id 36 is Animate Dead, which this game leaves without a name.
    private const byte AnimateDead = 36;

    /// <summary>The name of a spell id (1..114); empty for 0, an id past the table and the ids with no name.</summary>
    public static string Get(byte spell) =>
        spell is >= 1 and <= SpellCount and not AnimateDead ? KrynnSpellNames.Get((SpellKind)spell) : "";

    /// <summary>GDConsts.spellLevelLabels, by spell level 0..9.</summary>
    public static readonly string[] LevelLabels =
        ["Special", "1st Level", "2nd Level", "3rd Level", "4th Level", "5th Level", "6th Level", "7th Level", "8th Level", "9th Level"];

}
