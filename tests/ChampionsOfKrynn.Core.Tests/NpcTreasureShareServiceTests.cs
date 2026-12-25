using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class NpcTreasureShareServiceTests
{
    [Fact]
    public void TakesWeightedNpcShareFromEveryCoinType()
    {
        // NpcTreasureShare, postcbt.pas:570-601.
        var player = CreateMember(1, npc: 0, modified: 0);
        var first = CreateMember(2, npc: 0x81, modified: 1);
        var second = CreateMember(3, npc: 0x82, modified: 2);
        var party = new Party([player, first, second]);
        var result = NpcTreasureShareService.Share(
            party,
            Money.Empty with
            {
                Silver = 100,
                Copper = 1,
                Gems = 8,
            });

        Assert.Equal(25, result.RemainingMoney.Silver);
        Assert.Equal(1, result.RemainingMoney.Copper);
        Assert.Equal(2, result.RemainingMoney.Gems);
        Assert.Equal([first, second], result.Recipients);
        Assert.True(result.TookShare);
    }

    [Fact]
    public void ExcludesUnhealthyNpcsAndPreservesByteQuotientWrap()
    {
        // SOURCE DEFECT: postcbt.pas stores the LongInt quotient in a Byte.
        var player = CreateMember(1, npc: 0, modified: 0);
        var npc = CreateMember(2, npc: 0x81, modified: 1);
        var deadNpc = CreateMember(3, npc: 0x82, modified: 7);
        deadNpc.Status = CreatureStatus.Dead;
        var result = NpcTreasureShareService.Share(
            new Party([player, npc, deadNpc]),
            Money.Empty with { Silver = 900 });

        Assert.Equal(856, result.RemainingMoney.Silver);
        Assert.Equal([npc], result.Recipients);
    }

    [Fact]
    public void NoEligibleNpcLeavesTreasureUnchanged()
    {
        var player = CreateMember(1, npc: 0, modified: 0);
        var npc = CreateMember(2, npc: 0x81, modified: 0);
        var treasure = Money.Empty with { Platinum = 7 };

        var result = NpcTreasureShareService.Share(
            new Party([player, npc]),
            treasure);

        Assert.Same(treasure, result.RemainingMoney);
        Assert.False(result.TookShare);
        Assert.Empty(result.Recipients);
    }

    private static Character CreateMember(
        int id,
        byte npc,
        byte modified)
    {
        var member = new Character(
            new(
                new(id),
                $"Member {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = CreatureStatus.Okay,
        };
        member.Identity.SetNpc(npc);
        member.Runtime.Modified = modified;
        return member;
    }
}
