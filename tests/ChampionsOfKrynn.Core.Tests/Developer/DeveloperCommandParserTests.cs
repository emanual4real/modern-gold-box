using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Developer;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core.Developer;

namespace ChampionsOfKrynn.Core.Tests.Developer;

// The developer console is port-only tooling; there is no Pascal routine to
// compare against. These tests pin the command syntax.
public sealed class DeveloperCommandParserTests
{
    [Fact]
    public void ParsesGiveWithOptions()
    {
        var result = DeveloperCommandParser.Parse(
            "GIVE 2 item 18 plus 2 qty 3 charges 5 effect 7 special 129 cursed");

        var give = Assert.IsType<DeveloperGiveItemCommand>(result.Command);
        Assert.Equal("2", give.Who);
        Assert.Equal((byte)18, give.Type);
        Assert.Equal(2, give.Plus);
        Assert.Equal((byte)3, give.Quantity);
        Assert.Equal(5, give.Charges);
        Assert.Equal(7, give.Effect);
        Assert.Equal(129, give.Special);
        Assert.True(give.Cursed);
    }

    [Fact]
    public void GiveDefaultsLeaveQuantityToTheItemTable()
    {
        var give = Assert.IsType<DeveloperGiveItemCommand>(
            DeveloperCommandParser.Parse("give all item 5").Command);

        Assert.Null(give.Quantity);
        Assert.Equal(0, give.Plus);
        Assert.False(give.Cursed);
    }

    [Theory]
    [InlineData("give 1 item 0")]
    [InlineData("give 1 item 129")]
    [InlineData("give 1 item 18 plus 6")]
    [InlineData("give 1 item 18 plus")]
    [InlineData("give 1 item 18 sharp 2")]
    [InlineData("give 1 spell 3")]
    [InlineData("take 1 item 0")]
    [InlineData("set 1 str 26")]
    [InlineData("set 1 int 18 50")]
    [InlineData("set 1 str 18 101")]
    [InlineData("set 1 level wizard 3")]
    [InlineData("set 1 level fighter 13")]
    [InlineData("set 1 status asleep")]
    [InlineData("set 1 hp -1")]
    [InlineData("set 1 0 5")]
    [InlineData("effect 1 blind")]
    [InlineData("effect add 1")]
    [InlineData("effect add 1 duration 5")]
    [InlineData("effect add 1 blind duration")]
    [InlineData("effect add 1 blind duration 70000")]
    [InlineData("effect add 1 blind strength 256")]
    [InlineData("effect add 1 blind all")]
    [InlineData("effect remove 1 blind onremove")]
    [InlineData("show")]
    [InlineData("learn 1")]
    [InlineData("dance 1")]
    [InlineData("   ")]
    public void RejectsMalformedCommands(string line)
    {
        var result = DeveloperCommandParser.Parse(line);

        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public void SpellNamesKeepTheirSpaces()
    {
        var learn = Assert.IsType<DeveloperLearnSpellCommand>(
            DeveloperCommandParser.Parse("learn Tas cure  light wounds").Command);

        Assert.Equal("Tas", learn.Who);
        Assert.Equal("cure light wounds", learn.Spell);
        Assert.True(learn.Known);
        Assert.False(Assert.IsType<DeveloperLearnSpellCommand>(
            DeveloperCommandParser.Parse("unlearn 1 3").Command).Known);
    }

    [Fact]
    public void ParsesSetFields()
    {
        Assert.Equal(
            new DeveloperSetAbilityCommand("1", Ability.Strength, 18, 75),
            DeveloperCommandParser.Parse("set 1 str 18 75").Command);
        Assert.Equal(
            new DeveloperSetAbilityCommand("1", Ability.Constitution, 17),
            DeveloperCommandParser.Parse("set 1 con 17").Command);
        Assert.Equal(
            new DeveloperSetHitPointsCommand("1", DeveloperHitPointField.Maximum, 40),
            DeveloperCommandParser.Parse("set 1 maxhp 40").Command);
        Assert.Equal(
            new DeveloperSetExperienceCommand("1", 25000),
            DeveloperCommandParser.Parse("set 1 xp 25000").Command);
        Assert.Equal(
            new DeveloperSetLevelCommand("1", 5, 7),
            DeveloperCommandParser.Parse("set 1 level mage 7").Command);
        Assert.Equal(
            new DeveloperSetMoneyCommand("1", "steel", 900),
            DeveloperCommandParser.Parse("set 1 steel 900").Command);
        Assert.Equal(
            new DeveloperSetStatusCommand("1", CreatureStatus.Unconscious),
            DeveloperCommandParser.Parse("set 1 status unconscious").Command);
    }

    [Fact]
    public void ParsesEffectCommands()
    {
        Assert.Equal(
            new DeveloperAddEffectCommand("1", "blind"),
            DeveloperCommandParser.Parse("effect add 1 blind").Command);
        Assert.Equal(
            new DeveloperAddEffectCommand("all", "cause blindness", 30, 7, true),
            DeveloperCommandParser.Parse(
                "EFFECT ADD all cause blindness duration 30 strength 7 onremove").Command);
        Assert.Equal(
            new DeveloperRemoveEffectCommand("2", "33"),
            DeveloperCommandParser.Parse("effect remove 2 33").Command);
        Assert.Equal(
            new DeveloperRemoveEffectCommand("2", "bestow curse", All: true),
            DeveloperCommandParser.Parse("effect remove 2 bestow curse all").Command);
    }
}
