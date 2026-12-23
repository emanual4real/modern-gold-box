using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class NoncombatSpellTargetServiceTests
{
    [Fact]
    public void TargetingOneDefaultsToCaster()
    {
        var caster = CreateCharacter(1);
        var party = new Party([caster]);
        var service = new NoncombatSpellTargetService();
        var selection = service.Select(party, Definition(1));

        Assert.True(selection.CastAllowed);
        Assert.Same(caster, Assert.Single(selection.Targets));
        Assert.Equal(caster.Identity.Id, service.LastTargetId);
    }

    [Fact]
    public void TargetingTwoUsesChosenTargetAndRemembersIt()
    {
        var caster = CreateCharacter(1);
        var first = CreateCharacter(2);
        var second = CreateCharacter(3);
        var party = new Party([caster, first, second]);
        party.Select(caster.Identity.Id);
        var service = new NoncombatSpellTargetService();

        var selected = service.Select(party, Definition(2), second);
        var remembered = service.Select(party, Definition(2));

        Assert.True(selected.CastAllowed);
        Assert.Same(second, Assert.Single(selected.Targets));
        Assert.Same(second, Assert.Single(remembered.Targets));
        Assert.Equal(second.Identity.Id, service.LastTargetId);
    }

    [Fact]
    public void TargetingTwoFallsBackToPartyCurrentWithoutRememberedTarget()
    {
        var caster = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([caster, second]);
        party.Select(second.Identity.Id);

        var selection = new NoncombatSpellTargetService()
            .Select(party, Definition(2));

        Assert.True(selection.CastAllowed);
        Assert.Same(second, Assert.Single(selection.Targets));
    }

    [Fact]
    public void TargetingTwoWithoutChoiceCancelsAndClearsRememberedTarget()
    {
        var caster = CreateCharacter(1);
        var party = new Party([caster]);
        var service = new NoncombatSpellTargetService();
        _ = service.Select(party, Definition(2), caster);

        var selection = service.CancelRememberedTarget(party);

        Assert.False(selection.CastAllowed);
        Assert.Empty(selection.Targets);
        Assert.Null(service.LastTargetId);
    }

    [Fact]
    public void TargetingFourReturnsEveryPartyMemberInPartyOrder()
    {
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var third = CreateCharacter(3);
        var party = new Party([first, second, third]);

        var selection = new NoncombatSpellTargetService()
            .Select(party, Definition(4));

        Assert.True(selection.CastAllowed);
        Assert.Equal(
            [first, second, third],
            selection.Targets);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(255)]
    public void UnsupportedTargetingModeCancels(byte targeting)
    {
        var caster = CreateCharacter(1);
        var party = new Party([caster]);

        var selection = new NoncombatSpellTargetService()
            .Select(party, Definition(targeting));

        Assert.False(selection.CastAllowed);
        Assert.Empty(selection.Targets);
    }

    [Fact]
    public void SelectingCharacterOutsidePartyCancelsAndClearsRememberedTarget()
    {
        var caster = CreateCharacter(1);
        var outsider = CreateCharacter(2);
        var service = new NoncombatSpellTargetService();
        service.Select(
            new Party([caster]),
            Definition(2),
            caster);

        var result = service.Select(
            new Party([caster]),
            Definition(2),
            outsider);

        Assert.False(result.CastAllowed);
        Assert.Empty(result.Targets);
        Assert.Null(service.LastTargetId);
    }

    [Fact]
    public void EmptyPartyCannotCast()
    {
        var selection = new NoncombatSpellTargetService()
            .Select(
                new Party(),
                Definition(1));

        Assert.False(selection.CastAllowed);
        Assert.Empty(selection.Targets);
    }

    private static SpellDefinition Definition(byte targeting) =>
        new(
            new(SpellKind.BlessCleric),
            1,
            Targeting: targeting);

    private static Character CreateCharacter(int id) =>
        new(
            new CharacterIdentity(
                new(id),
                $"Character {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
}
