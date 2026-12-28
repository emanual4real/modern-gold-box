using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

public sealed class EffectListRowsTests
{
    // camp.pas:CampDisplayMenu (CoK 642-696, DKK 605-658): each member's name, the shown effects or "<No Spell Effects>", and a blank line.
    [Fact]
    public void EachMemberGetsItsNameItsShownEffectsAndABlankLine()
    {
        (string Name, string?[] Effects)[] party = [("Tas", ["Bless", null]), ("Flint", [null])];

        var rows = EffectListRows.Build(party, member => member.Name, member => member.Effects);

        Assert.Equal(
            [(" ", true), ("Tas", true), (" Bless", false), (" ", true), ("Flint", true), (EffectListRows.NoEffects, false), (" ", true)],
            rows);
    }

    // camp.pas:CampDisplayMenu (DKK 590-610): the first spell leaving the effect names it.
    [Theory]
    [InlineData(7, "Second")]
    [InlineData(8, "Funky--8")]
    [InlineData(30, "Poisoned")]
    [InlineData(31, null)]
    public void AnEffectIsNamedByItsSpellOrItsLabel(byte effect, string? expected)
    {
        var names = new[] { "", "First", "Second", "Third" };
        var left = new[] { 0, 0, 7, 7 };

        Assert.Equal(expected, EffectListRows.NameOf(
            effect, new HashSet<byte> { 7, 8 }, new Dictionary<byte, string> { [30] = "Poisoned" }, 3,
            spell => left[spell], spell => names[spell]));
    }
}
