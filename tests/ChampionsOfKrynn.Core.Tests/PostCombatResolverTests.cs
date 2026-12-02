using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class PostCombatResolverTests
{
    [Fact]
    public void VictoryRestoresRunningAndCleansPostCombatEffects()
    {
        var member = CreateMember(
            1,
            CreatureStatus.Running);
        member.AddEffect(new(
            KnownEffectIds.Hasted,
            60,
            255,
            0));

        var resolution = PostCombatResolver.Resolve(
            new([member]),
            duel: false,
            reviveZone: false);

        Assert.Equal(
            CombatOutcome.Continuing,
            resolution.Outcome);
        Assert.Equal(
            CreatureStatus.Okay,
            member.Status);
        Assert.True(member.InPlay);
        Assert.Empty(resolution.EffectsRemoved);
    }

    [Fact]
    public void DyingMemberBecomesUnconsciousWithoutReviveZone()
    {
        var member = CreateMember(
            1,
            CreatureStatus.Dying);

        var resolution = PostCombatResolver.Resolve(
            new([member]),
            duel: false,
            reviveZone: false);

        Assert.Equal(
            CreatureStatus.Dying,
            member.Status);
        Assert.True(resolution.PartyDestroyed);
        Assert.Equal(
            [member.Identity.Id],
            resolution.RemovedMembers);
    }

    [Fact]
    public void DyingMemberRevivesAtOneWithReviveZone()
    {
        var member = CreateMember(
            1,
            CreatureStatus.Dying);

        var resolution = PostCombatResolver.Resolve(
            new([member]),
            duel: false,
            reviveZone: true);

        Assert.Equal(
            CreatureStatus.Okay,
            member.Status);
        Assert.True(member.InPlay);
        Assert.Equal(1, member.CurrentHitPoints);
    }

    [Fact]
    public void FleeNormalizesRunningMembers()
    {
        var member = CreateMember(
            1,
            CreatureStatus.Running);

        var party = new Party([member]);
        var leftBehind = CreateMember(
            2,
            CreatureStatus.Dying);
        party.Add(leftBehind);

        var resolution = PostCombatResolver.Resolve(
            party,
            duel: false,
            reviveZone: false);

        Assert.True(resolution.PartyFled);
        Assert.Equal(
            CombatOutcome.Continuing,
            resolution.Outcome);
        Assert.Equal(
            CreatureStatus.Okay,
            member.Status);
        Assert.DoesNotContain(leftBehind, party.Members);
        Assert.Equal(
            [leftBehind.Identity.Id],
            resolution.RemovedMembers);
    }

    [Fact]
    public void DuelSurvivesWithoutReviveZone()
    {
        var member = CreateMember(
            1,
            CreatureStatus.Okay);

        var resolution = PostCombatResolver.Resolve(
            new([member]),
            duel: true,
            reviveZone: false);

        Assert.Equal(
            CombatOutcome.PlayerVictory,
            resolution.Outcome);
        Assert.False(resolution.PartyDestroyed);
    }

    [Fact]
    public void VictoryClearsFleeAndRetainsAllMembers()
    {
        var runner = CreateMember(
            1,
            CreatureStatus.Running);
        var fighter = CreateMember(
            2,
            CreatureStatus.Okay);
        var party = new Party([runner, fighter]);

        var resolution = PostCombatResolver.Resolve(
            party,
            duel: false,
            reviveZone: false);

        Assert.False(resolution.PartyFled);
        Assert.Equal(
            CombatOutcome.PlayerVictory,
            resolution.Outcome);
        Assert.Equal(2, party.Members.Count);
        Assert.All(
            party.Members,
            member => Assert.Equal(
                CreatureStatus.Okay,
                member.Status));
    }

    private static Character CreateMember(
        int id,
        CreatureStatus status)
    {
        var character = new Character(
            new(
                new(id),
                $"Member{id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = status,
            InPlay = status is not CreatureStatus.Dead,
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        character.Identity.SetNpc(0);
        return character;
    }
}
