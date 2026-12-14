using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatMoralePolicyTests
{
    [Fact]
    public void PartyCharactersNeverCheckMorale()
    {
        var combatant = CreateCombatant(npc: 0);

        var result = new CombatMoralePolicy().Check(combatant, 10, 50, 100);

        Assert.Equal(CombatMoraleOutcome.Holds, result.Outcome);
        Assert.False(combatant.Fleeing);
    }

    // combatai.pas:668-671: a turned creature flees and exits before the
    // flight branch that drops effects 74 and 75 (lines 696-698).
    [Fact]
    public void TurnedCreatureIsForcedToFlee()
    {
        var combatant = CreateCombatant();
        combatant.Turned = true;
        combatant.Character.AddEffect(
            new(KnownEffectIds.RandomDispelMagic, 0, 1, 0));
        combatant.Character.AddEffect(
            new(KnownEffectIds.DragonSlayer, 0, 1, 0));

        var result = new CombatMoralePolicy().Check(combatant, 100, 50, 100);

        Assert.Equal(CombatMoraleOutcome.Flees, result.Outcome);
        Assert.True(combatant.Fleeing);
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.RandomDispelMagic));
        Assert.True(combatant.Character.HasEffect(
            KnownEffectIds.DragonSlayer));
    }

    // combatai.pas:694-698: fleeing in panic drops effects 74 and 75 and
    // does not touch the movement left.
    [Fact]
    public void FastCreatureFleesInPanicAndDropsBiteEffects()
    {
        var combatant = CreateCombatant(npc: 128);
        combatant.Movement = 3;
        combatant.Character.AddEffect(
            new(KnownEffectIds.RandomDispelMagic, 0, 1, 0));
        combatant.Character.AddEffect(
            new(KnownEffectIds.DragonSlayer, 0, 1, 0));

        // Own movement 12, half of it 6: an enemy of 3 is slow enough.
        var result = new CombatMoralePolicy().Check(combatant, 0, 0, 3);

        Assert.Equal(CombatMoraleOutcome.Flees, result.Outcome);
        Assert.True(combatant.Fleeing);
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.RandomDispelMagic));
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.DragonSlayer));
        Assert.Equal(3, combatant.Movement);
    }

    // combatai.pas:695-702: a failed check with an enemy faster than half
    // its movement neither flees nor, at Intelligence 5 or less,
    // surrenders; fleeing stays cleared (line 666).
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void SlowDullCreatureFaltersAndFightsOn(byte intelligence)
    {
        var combatant = CreateCombatant(npc: 128);
        combatant.Fleeing = true;
        combatant.Character.Abilities[Ability.Intelligence] =
            new(intelligence, intelligence);

        // Own movement 12, half of it 6: an enemy of 7 is too fast.
        var result = new CombatMoralePolicy().Check(combatant, 0, 0, 7);

        Assert.Equal(CombatMoraleOutcome.Falters, result.Outcome);
        Assert.False(combatant.Fleeing);
        Assert.True(combatant.IsInPlay);
    }

    [Fact]
    public void OwnHitPointLossCanHoldMorale()
    {
        var combatant = CreateCombatant(npc: 156);
        combatant.Character.CurrentHitPoints = 90;
        combatant.Character.MaximumHitPoints = 100;

        var result = new CombatMoralePolicy().Check(combatant, 0, 0, 100);

        Assert.Equal(CombatMoraleOutcome.Holds, result.Outcome);
        Assert.Equal(10, result.OwnHitPointLossPercent);
        Assert.False(result.GroupCheckApplied);
    }

    [Fact]
    public void BlessCanRaiseMoraleEnoughToHold()
    {
        var combatant = CreateCombatant(npc: 128);
        combatant.Character.AddEffect(new(new(1), 0, 1, 0));
        combatant.Character.CurrentHitPoints = 95;
        combatant.Character.MaximumHitPoints = 100;

        var result = new CombatMoralePolicy().Check(combatant, 0, 0, 100);

        Assert.Equal(CombatMoraleOutcome.Holds, result.Outcome);
        Assert.Equal(5, result.Morale);
    }

    [Fact]
    public void CharmSetsMoraleToOneHundred()
    {
        var combatant = CreateCombatant(npc: 128);
        combatant.Character.AddEffect(new(new(11), 0, 1, 0));
        combatant.Character.CurrentHitPoints = 0;

        var result = new CombatMoralePolicy().Check(combatant, 0, 0, 100);

        Assert.Equal(CombatMoraleOutcome.Holds, result.Outcome);
        Assert.Equal(100, result.Morale);
    }

    [Fact]
    public void DuplicateBlessEffectsOnlyApplyOnceDuringMoraleCheck()
    {
        var combatant = CreateCombatant(npc: 128);
        combatant.Character.CurrentHitPoints = 90;
        combatant.Character.AddEffect(new(new(1), 0, 1, 0));
        combatant.Character.AddEffect(new(new(1), 0, 1, 0));

        var result = new CombatMoralePolicy().Check(combatant, 0, 0, 100);

        // combatai.pas:694-702: too slow to flee (6 / 2 < 100) and not
        // intelligent enough to surrender.
        Assert.Equal(CombatMoraleOutcome.Falters, result.Outcome);
        Assert.Equal(5, result.Morale);
    }

    [Fact]
    public void FailedMoraleSurrendersWhenSlowAndIntelligent()
    {
        var combatant = CreateCombatant(npc: 128);
        combatant.Character.Abilities[Ability.Intelligence] = new(10, 10);
        combatant.Character.Progression = new() { MovementBase = 6 };

        var result = new CombatMoralePolicy().Check(combatant, 0, 100, 20);

        // combatai.pas:699-701: the surrender itself
        // (PutOutOfPlayWithStatus) is applied by the computer turn.
        Assert.Equal(CombatMoraleOutcome.Surrenders, result.Outcome);
        Assert.False(combatant.Fleeing);
        Assert.True(combatant.IsInPlay);
    }

    private static CombatantState CreateCombatant(byte npc = 128)
    {
        var identity = new CharacterIdentity(
            new(1),
            "Morale",
            Race.Human,
            CharacterClass.Fighter,
            0,
            0);
        identity.SetNpc(npc);
        return new(
            new Character(
                identity,
                new(),
                new())
            {
                CurrentHitPoints = 50,
                MaximumHitPoints = 100,
                Progression = new() { MovementBase = 12 },
            },
            CombatSide.Enemy,
            new(1, 1),
            false);
    }
}
