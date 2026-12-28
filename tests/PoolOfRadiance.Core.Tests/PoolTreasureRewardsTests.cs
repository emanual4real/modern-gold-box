using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Tests;

public sealed class PoolTreasureRewardsTests
{
    // OVL05.PAS:74-145: copper/200, silver/20, electrum/2, gold, platinum*5, gems*250, jewelry*2200 and 400 a plus,
    // divided by the party.
    [Fact]
    public void TheTreasureIsWorthExperience()
    {
        var treasure = new PoolTreasure();
        long[] money = [400, 40, 4, 1, 2, 1, 1];
        money.CopyTo(treasure.Money, 0);
        treasure.Items.Add(new Item("", 1, [0, 0, 0], 2, 0, false, 0, false, 1, 0, 1, 0, 0, 0, null));

        Assert.Equal((2 + 2 + 2 + 1 + 10 + 250 + 2200 + 800) / 2, PoolTreasureRewards.Experience(treasure, 2));
    }

    // Each class goes to the shared ExperienceShareRules (user decision 2026-12-28).
    [Theory]
    [InlineData(ClassCombination.Cleric, 15, 110)]
    [InlineData(ClassCombination.Fighter, 16, 110)]
    [InlineData(ClassCombination.Paladin, 16, 110)]
    [InlineData(ClassCombination.Ranger, 16, 110)]
    [InlineData(ClassCombination.MagicUser, 16, 110)]
    [InlineData(ClassCombination.Thief, 16, 110)]
    [InlineData(ClassCombination.ClericFighter, 18, 50)]
    [InlineData(ClassCombination.ClericFighterMagicUser, 18, 33)]
    [InlineData(ClassCombination.FighterMagicUserThief, 18, 33)]
    [InlineData(ClassCombination.MagicUserThief, 18, 50)]
    [InlineData(ClassCombination.Druid, 18, 100)]
    public void ExperienceDependsOnTheClass(ClassCombination classes, byte scores, int gain)
    {
        var character = new PoolCharacter { Classes = classes };
        Array.Fill(character.Abilities, scores);

        PoolTreasureRewards.Award(character, 100);

        Assert.Equal(gain, character.Experience);
    }

    [Fact]
    public void ACompanionHidesItsShare()
    {
        var treasure = new PoolTreasure();
        treasure.Money[(int)CoinKind.Gold] = 100;
        List<PoolCharacter> party =
        [
            new() { Name = "ONE" },
            new() { Name = "DIRTEN", Npc = 0xB1, HirelingShare = 1 },
        ];

        Assert.Equal(["DIRTEN"], PoolTreasureRewards.TakeShares(party, treasure));
        Assert.Equal(50, treasure.Money[(int)CoinKind.Gold]);
    }
}
