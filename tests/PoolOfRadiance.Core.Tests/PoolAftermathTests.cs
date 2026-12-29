using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Treasure;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Tests;

// OVL05.PAS:75-353 and 560-591.
public sealed class PoolAftermathTests
{
    private sealed class Low : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }

    private static PoolCharacter Member(CreatureStatus status, byte hitPoints = 0) =>
        new() { Name = status.ToString(), Status = status, CurrentHitPoints = hitPoints };

    private static PoolCharacter Monster(CreatureStatus status)
    {
        var monster = new PoolCharacter
        {
            Name = "ORC", Side = 1, Status = status,
            ExperienceValue = 10, ExperiencePerHitPoint = 2, RolledHitPoints = 5,
        };
        monster.Coins[(int)CoinKind.Gold] = 30;
        monster.Items.Add(new Item("", 1, [0, 0, 0], 0, 0, true, 0, false, 1, 0, 1, 0, 0, 0, null));
        return monster;
    }

    private static PoolBattleResult Settle(PoolCharacter[] party, PoolCharacter[] monsters, PoolTreasure treasure) =>
        PoolAftermath.Settle(party, monsters, treasure, noItemLoot: false, fixedExperience: false, new Low());

    [Fact]
    public void AWinLootsTheMonstersAndRestoresTheFallen()
    {
        PoolCharacter[] party =
        [
            Member(CreatureStatus.Okay, 5), Member(CreatureStatus.Okay, 5), Member(CreatureStatus.Dying),
            Member(CreatureStatus.Running, 2), Member(CreatureStatus.Dead),
        ];
        var treasure = new PoolTreasure();

        var result = Settle(party, [Monster(CreatureStatus.Dead), Monster(CreatureStatus.Running)], treasure);

        Assert.Equal((false, false, true, 2), (result.Destroyed, result.Fled, result.Looted, result.Removed));
        // One monster's 10 + 2 x 5 and its 30 gold, between the two members standing.
        Assert.Equal(25, result.Experience);
        Assert.Equal([25, 25, 0, 0, 0], party.Select(member => member.Experience));
        Assert.Equal(30, treasure.Money[(int)CoinKind.Gold]);
        Assert.False(Assert.Single(treasure.Items).Equipped);
        Assert.Equal(
            [CreatureStatus.Okay, CreatureStatus.Okay, CreatureStatus.Unconscious, CreatureStatus.Okay, CreatureStatus.Dead],
            party.Select(member => member.Status));
        Assert.Empty(result.LeftBehind);
    }

    [Fact]
    public void AFledPartyLeavesBehindWhoeverDidNotRun()
    {
        PoolCharacter[] party = [Member(CreatureStatus.Running, 2), Member(CreatureStatus.Dead)];
        var treasure = new PoolTreasure();

        var result = Settle(party, [Monster(CreatureStatus.Okay)], treasure);

        Assert.Equal((false, true, false, 0L), (result.Destroyed, result.Fled, result.Looted, result.Experience));
        Assert.Equal(CreatureStatus.Okay, party[0].Status);
        Assert.Same(party[1], Assert.Single(result.LeftBehind));
        Assert.False(treasure.HasMoney);
    }

    [Fact]
    public void APartyWithNoneStandingOrAwayIsDestroyed()
    {
        var result = Settle(
            [Member(CreatureStatus.Dead), Member(CreatureStatus.Unconscious)], [Monster(CreatureStatus.Okay)], new PoolTreasure());

        Assert.True(result.Destroyed);
    }
}
