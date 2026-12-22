using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from eclmenu.pas (DKK) RobMoney 852, RobItems 859, PartyIndexOf 393 and MenuToOptions 744.
public sealed class ScriptRobberyRulesTests
{
    private static Item Thing(string name, ushort weight = 1, bool equipped = false) =>
        new(name, 1, [0, 0, 1], 0, 0, equipped, 0, false, weight, 0, 1, 0, 0, 0, null);

    private static DeathKnightsCharacter Hero(params Item[] items) =>
        ResistanceEffectTests.Creature(0, 5).Character with { Items = items, ItemCount = (byte)items.Length, Money = new Money(101, 7, 3) };

    private static Func<int> Rolls(params int[] values)
    {
        var i = 0;
        return () => values[i++];
    }

    [Fact]
    public void RobMoneyKeepsATruncatedFraction()
    {
        var c = ScriptRobberyRules.RobMoney(Hero(), 0.5);
        Assert.Equal((50, 3, 1), (c.Money.Steel, c.Money.Gems, c.Money.Jewelry));
    }

    [Fact]
    public void RobItemsTakesTheOnesRolledUnderTheChance()
    {
        var c = ScriptRobberyRules.RobItems(Hero(Thing("a"), Thing("b"), Thing("c")), 50, Rolls(50, 51, 1), (ch, _) => ch);
        Assert.Equal(["b"], c.Items.Select(i => i.Name));
    }

    [Fact]
    public void HeavyItemsLowerTheChanceForEveryLaterItem()
    {
        // 80: the 30-weight item lowers it to 30; the next light item still faces 30.
        var c = ScriptRobberyRules.RobItems(Hero(Thing("heavy", 30), Thing("light")), 80, Rolls(31, 31), (ch, _) => ch);
        Assert.Equal(2, c.Items.Count);
        var d = ScriptRobberyRules.RobItems(Hero(Thing("huge", 300), Thing("x")), 80, Rolls(1, 1), (ch, _) => ch);
        Assert.Equal(["huge", "x"], d.Items.Select(i => i.Name)); // 80-90 -> 0, so a roll of 1 keeps both
    }

    [Fact]
    public void AnEquippedItemIsUnreadiedFirst()
    {
        var unreadied = new List<string>();
        var c = ScriptRobberyRules.RobItems(Hero(Thing("sword", equipped: true)), 100, Rolls(1), (ch, i) => { unreadied.Add(i.Name); return ch; });
        Assert.Empty(c.Items);
        Assert.Equal(["sword"], unreadied);
    }

    [Fact]
    public void PartyIndexIsThePositionOrTheLength()
    {
        var a = new object();
        var b = new object();
        Assert.Equal(1, ScriptRobberyRules.PartyIndexOf([a, b], b));
        Assert.Equal(2, ScriptRobberyRules.PartyIndexOf([a, b], new object()));
    }

    [Fact]
    public void MenuToOptionsLowersAndCollectsShortcuts()
    {
        var (menu, options, count) = ScriptRobberyRules.MenuToOptions("~Yes ~NO 5");
        Assert.Equal("Yes No U", menu); // a digit gains 32 as well (eclmenu.pas:750-751), so 5 becomes U
        Assert.Equal("YN", options);
        Assert.Equal(2, count);
    }
}
