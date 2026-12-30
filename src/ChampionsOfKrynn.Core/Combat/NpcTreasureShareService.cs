using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Treasure;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

public static class NpcTreasureShareService
{
    public static NpcTreasureShareResult Share(
        Party party,
        Money treasure)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(treasure);
        int?[] shares =
        [
            .. party.Members.Select(member => member.Identity.Npc > 0x7F && member.Status == CreatureStatus.Okay
                ? member.Runtime.Modified & 0x07
                : (int?)null),
        ];
        var coins = Enum.GetValues<CoinType>();
        long[] amounts = [.. coins.Select(coin => (long)treasure[coin])];
        var took = HirelingShareRules.Take(shares, amounts);
        if (!shares.Any(share => share > 0))
        {
            return new(treasure, [], false);
        }

        var remaining = treasure;
        for (var index = 0; index < coins.Length; index++)
        {
            if (treasure[coins[index]] > 0)
            {
                remaining = remaining.With(coins[index], checked((int)amounts[index]));
            }
        }

        var recipients = took
            ? party.Members
                .Where(member =>
                    member.Identity.Npc > 0x7F &&
                    member.Status == CreatureStatus.Okay &&
                    member.Runtime.Modified > 0)
                .ToArray()
            : [];
        return new(remaining, recipients, took);
    }
}
