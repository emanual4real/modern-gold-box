using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// A spell, by the identity both Krynn games share
/// (docs/dev/krynn/dkk/unified-ids.md). The original game's number is
/// <see cref="ChampionsNumber"/>; it exists only at the original-format
/// boundary and in tables copied from the Pascal source.
/// </summary>
public readonly record struct SpellId(SpellKind Kind)
{
    /// <summary>Translates a number as Champions of Krynn writes it.</summary>
    public static SpellId FromChampions(byte number) =>
        new(ChampionsMagicIds.ToSpellKind(number));

    /// <summary>The number Champions of Krynn gives this spell; 0 when it has none.</summary>
    public byte ChampionsNumber => ChampionsMagicIds.SpellNumber(Kind) ?? 0;
}
