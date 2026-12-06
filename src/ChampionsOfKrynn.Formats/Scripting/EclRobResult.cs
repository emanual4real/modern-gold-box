using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclRobResult(
    CharacterId Target,
    Money MoneyBefore,
    Money MoneyAfter,
    IReadOnlyList<ItemId> RemovedItems);
