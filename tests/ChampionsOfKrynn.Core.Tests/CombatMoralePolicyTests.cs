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
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.RandomDispelMagic));
        Assert.False(combatant.Character.HasEffect(
            KnownEffectIds.DragonSlayer));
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

        Assert.Equal(CombatMoraleOutcome.Flees, result.Outcome);
        Assert.Equal(5, result.Morale);
    }

    [Fact]
    public void FailedMoraleSurrendersWhenSlowAndIntelligent()
    {
        var combatant = CreateCombatant(npc: 128);
        combatant.Character.Abilities[Ability.Intelligence] = new(10, 10);
        combatant.Character.Progression = new() { MovementBase = 6 };

        var result = new CombatMoralePolicy().Check(combatant, 0, 100, 20);

        Assert.Equal(CombatMoraleOutcome.Surrenders, result.Outcome);
        Assert.Equal(CreatureStatus.Unconscious, combatant.Character.Status);
        Assert.False(combatant.IsInPlay);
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
