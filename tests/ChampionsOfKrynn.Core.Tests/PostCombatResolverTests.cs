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
            reviveZone: false,
            flee: false);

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
            reviveZone: false,
            flee: false);

        Assert.Equal(
            CreatureStatus.Unconscious,
            member.Status);
        Assert.True(resolution.PartyDestroyed);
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
            reviveZone: true,
            flee: false);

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

        var resolution = PostCombatResolver.Resolve(
            new([member]),
            duel: false,
            reviveZone: false,
            flee: true);

        Assert.True(resolution.PartyFled);
        Assert.Equal(
            CombatOutcome.Continuing,
            resolution.Outcome);
        Assert.Equal(
            CreatureStatus.Okay,
            member.Status);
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
            reviveZone: false,
            flee: false);

        Assert.Equal(
            CombatOutcome.PlayerVictory,
            resolution.Outcome);
        Assert.False(resolution.PartyDestroyed);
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
