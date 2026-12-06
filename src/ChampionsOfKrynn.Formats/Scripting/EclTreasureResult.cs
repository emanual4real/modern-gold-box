using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclTreasureResult(
    Money Money,
    IReadOnlyList<Item> Items);
