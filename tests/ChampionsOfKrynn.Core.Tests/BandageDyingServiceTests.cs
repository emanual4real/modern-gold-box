using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class BandageDyingServiceTests
{
    [Fact]
    public void BandagesOnlyFirstEligibleDyingMember()
    {
        var first = CreateCombatant(
            isPartyMember: true,
            side: CombatSide.Player,
            status: CreatureStatus.Dying);
        var second = CreateCombatant(
            isPartyMember: true,
            side: CombatSide.Player,
            status: CreatureStatus.Dying);
        first.DyingTurns = 8;
        second.DyingTurns = 7;

        var result = BandageDyingService.Process(
            [first, second],
            applyBandage: true);

        Assert.True(result.Found);
        Assert.Same(first.Character, result.Bandaged);
        Assert.Equal(
            CreatureStatus.Unconscious,
            first.Character.Status);
        Assert.Equal(0, first.DyingTurns);
        Assert.Equal(
            CreatureStatus.Dying,
            second.Character.Status);
        Assert.Equal(7, second.DyingTurns);
    }

    [Fact]
    public void ScanFindsDyingMemberWithoutMutation()
    {
        var dying = CreateCombatant(
            isPartyMember: true,
            side: CombatSide.Player,
            status: CreatureStatus.Dying);

        var result = BandageDyingService.Process(
            [dying],
            applyBandage: false);

        Assert.True(result.Found);
        Assert.Null(result.Bandaged);
        Assert.Equal(CreatureStatus.Dying, dying.Character.Status);
    }

    [Fact]
    public void IgnoresEnemyNonPartyAndNonDyingMembers()
    {
        var enemy = CreateCombatant(
            true,
            CombatSide.Enemy,
            CreatureStatus.Dying);
        var nonParty = CreateCombatant(
            false,
            CombatSide.Player,
            CreatureStatus.Dying);
        var alive = CreateCombatant(
            true,
            CombatSide.Player,
            CreatureStatus.Okay);

        var result = BandageDyingService.Process(
            [enemy, nonParty, alive],
            applyBandage: true);

        Assert.False(result.Found);
        Assert.Null(result.Bandaged);
    }

    private static CombatantState CreateCombatant(
        bool isPartyMember,
        CombatSide side,
        CreatureStatus status)
    {
        var character = new Character(
            new(
                new(1),
                "Bandaged",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = status,
        };
        return new(
            character,
            side,
            new(0, 0),
            isPartyMember);
    }
}
