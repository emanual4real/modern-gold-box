using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record NpcTreasureShareResult(
    Money RemainingMoney,
    IReadOnlyList<Character> Recipients,
    bool TookShare);
