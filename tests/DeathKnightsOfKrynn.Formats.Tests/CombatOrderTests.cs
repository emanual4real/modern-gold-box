using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from combat.pas (DKK) OrderCreatures, lines 191-231.
public sealed class CombatOrderTests
{
    private sealed record Creature(string Name, sbyte Initiative);

    private sealed class Scripted(params int[] values) : IRandom
    {
        private int next;
        public int Next(int minimumInclusive, int maximumInclusive) => values[next++];
    }

    private static string[] Order(Creature[] creatures, params int[] flips) =>
        [.. CombatOrder.Order(creatures, c => c.Initiative, new Scripted(flips)).Select(c => c.Name)];

    [Fact]
    public void HighestInitiativeActsFirst()
    {
        Assert.Equal(
            ["c", "a", "b"],
            Order([new("a", 5), new("b", 2), new("c", 9)]));
    }

    // Line 207: a tie is a coin flip; a 1 puts the newcomer before the one in the slot.
    [Theory]
    [InlineData(1, new[] { "b", "a" })]
    [InlineData(2, new[] { "a", "b" })]
    public void ATieIsSettledByTheCoin(int flip, string[] expected)
    {
        Assert.Equal(expected, Order([new("a", 4), new("b", 4)], flip));
    }

    // Line 204: an empty slot reads as -1, so a creature at -1 flips against it.
    [Fact]
    public void AnEmptySlotCountsAsMinusOne()
    {
        Assert.Equal(["a"], Order([new("a", -1)], 1));
    }

    // Lines 202-214: below -1 the creature never beats an empty slot and ends in slot 65. CombatMain starts at
    // slot 1 and stops at the first empty one (lines 111-115), so that creature never acts.
    [Fact]
    public void ACreatureBelowMinusOneNeverActs()
    {
        Assert.Empty(Order([new("a", -50)]));
    }

    // Lines 202-214: the search never compares slot 65, so the 66th creature takes slot 65 whatever its
    // initiative and pushes the 65th down.
    [Fact]
    public void TheSearchStopsAtSlotSixtyFive()
    {
        var creatures = Enumerable.Range(0, 66).Select(n => new Creature($"c{n}", (sbyte)(100 - n))).ToArray();
        var ordered = CombatOrder.Order(creatures, c => c.Initiative, new Scripted());

        Assert.Equal(66, ordered.Count);
        Assert.Equal("c0", ordered[0].Name);
        Assert.Equal("c65", ordered[64].Name);
        Assert.Equal("c64", ordered[65].Name);
    }

    // Lines 215-226: the shift runs to slot 72, so a creature past the 72nd is dropped.
    [Fact]
    public void ACreaturePastTheSeventySecondSlotIsDropped()
    {
        var creatures = Enumerable.Range(0, 73).Select(n => new Creature($"c{n}", 10)).ToArray();
        var ordered = CombatOrder.Order(creatures, c => c.Initiative, new Scripted(Enumerable.Repeat(2, 10000).ToArray()));

        Assert.Equal(72, ordered.Count);
    }
}
