using ModernGoldBox.Core.Characters;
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
        var npcShares = 0;
        var total = 0;
        foreach (var member in party.Members)
        {
            if (member.Identity.Npc > 0x7F &&
                member.Status == CreatureStatus.Okay)
            {
                var weight = member.Runtime.Modified & 0x07;
                npcShares += weight;
                total += weight;
            }
            else
            {
                total++;
            }
        }

        if (npcShares == 0)
        {
            return new(treasure, [], false);
        }

        var remaining = treasure;
        var took = false;
        foreach (var coin in Enum.GetValues<CoinType>())
        {
            var amount = treasure[coin];
            if (amount <= 0)
            {
                continue;
            }

            // SOURCE DEFECT: postcbt.pas stores this LongInt quotient in a Byte.
            var cut =
                unchecked((byte)(amount / total));
            remaining = remaining.With(
                coin,
                amount - npcShares * cut);
            took = true;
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
