using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellCastSource(
    SpellCastSourceKind Kind,
    Item? Item = null)
{
    public static SpellCastSource Memorized { get; } = new(
        SpellCastSourceKind.Memorized);

    public static SpellCastSource FromItem(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new(SpellCastSourceKind.Item, item);
    }
}
