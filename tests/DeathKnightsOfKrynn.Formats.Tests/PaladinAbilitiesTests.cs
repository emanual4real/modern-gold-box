using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from viewchar.pas (DKK): CanHeal, CanCure, PaladinLayOnHands, PaladinCureDisease; charhlp.pas BandageDying 1635-1654
// and combatai.pas:411.
public sealed class PaladinAbilitiesTests
{
    private static RoundCreature Paladin(CharacterClass cls = CharacterClass.Paladin, byte cure = 3, CreatureStatus status = CreatureStatus.Okay,
        params Effect[] effects)
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        creature.Character = creature.Character.With(_w => {
            _w.Status = status;
            _w.Effects = effects;
            _w.Identity = creature.Character.Identity.With(_w => { _w.CharacterClass = cls; _w.CureAbility = cure; });
            _w.Progression = creature.Character.Progression.With(_w => { _w.ClassLevels = [0, 0, 0, 7, 0, 0, 0, 0]; });
         });
        return creature;
    }

    [Fact]
    public void OnlyAnOkayPaladinOutOfAFightCanHealOnceADay()
    {
        Assert.True(PaladinAbilities.CanHeal(Paladin().Character, false));
        Assert.False(PaladinAbilities.CanHeal(Paladin().Character, true));
        Assert.False(PaladinAbilities.CanHeal(Paladin(CharacterClass.Fighter).Character, false));
        Assert.False(PaladinAbilities.CanHeal(Paladin(status: CreatureStatus.Unconscious).Character, false));
        Assert.False(PaladinAbilities.CanHeal(Paladin(effects: new Effect(109, 100, 0, 0)).Character, false));
    }

    [Fact]
    public void ACureNeedsSomeCureAbilityLeft()
    {
        Assert.True(PaladinAbilities.CanCure(Paladin().Character, false));
        Assert.False(PaladinAbilities.CanCure(Paladin(cure: 0).Character, false));
        Assert.False(PaladinAbilities.CanCure(Paladin().Character, true));
        Assert.False(PaladinAbilities.CanCure(Paladin(CharacterClass.Mage).Character, false));
    }

    [Fact]
    public void LayOnHandsHealsTwiceTheLevelAndStartsTheDayLongWait()
    {
        var paladin = Paladin();
        var target = ResistanceEffectTests.Creature(0, 6);
        target.Character = target.Character.With(_w => { _w.HitPoints = new HitPoints(5, 30, 30, 0, 0); });
        var engine = ResistanceEffectTests.Engine(false, 1, paladin, target);

        Assert.True(PaladinAbilities.LayOnHands(engine, paladin, target));

        Assert.Equal(19, target.Character.HitPoints.Current); // 5 + 2 * 7
        var wait = Assert.Single(paladin.Character.Effects);
        Assert.Equal((109, 1440, 0, 0), ((int)wait.Id, (int)wait.Duration, (int)wait.Strength, (int)wait.OnRemove));
        Assert.False(PaladinAbilities.CanHeal(paladin.Character, false));
    }

    [Fact]
    public void LayOnHandsOnAHealthyTargetStillCostsTheDay()
    {
        var paladin = Paladin();
        var target = ResistanceEffectTests.Creature(0, 6);
        target.Character = target.Character.With(_w => { _w.HitPoints = new HitPoints(30, 30, 30, 0, 0); });
        var engine = ResistanceEffectTests.Engine(false, 1, paladin, target);

        Assert.False(PaladinAbilities.LayOnHands(engine, paladin, target)); // "is unaffected"

        Assert.Single(paladin.Character.Effects);
    }

    [Fact]
    public void ACancelledLayOnHandsDoesNothing()
    {
        var paladin = Paladin();
        var engine = ResistanceEffectTests.Engine(false, 1, paladin);

        Assert.False(PaladinAbilities.LayOnHands(engine, paladin, null));
        Assert.Empty(paladin.Character.Effects);
    }

    [Fact]
    public void CureDiseaseChangesNothing()
    {
        var paladin = Paladin();
        var target = Paladin();
        var before = (paladin.Character.Clone(), target.Character.Clone());

        PaladinAbilities.CureDisease(paladin, target);

        AssertValue.Equal(before.Item1.HitPoints, paladin.Character.HitPoints);
        Assert.Equal(before.Item1.Status, paladin.Character.Status);
        AssertValue.Equal(before.Item1.Effects, paladin.Character.Effects);
        AssertValue.Equal(before.Item2.HitPoints, target.Character.HitPoints);
        Assert.Equal(before.Item2.Status, target.Character.Status);
        AssertValue.Equal(before.Item2.Effects, target.Character.Effects);
    }

    private static (CombatMap Map, RoundCreature Dying, RoundCreature Monster) Fight()
    {
        var dying = Paladin(status: CreatureStatus.Dying);
        dying.DyingTurns = 4;
        var monster = ResistanceEffectTests.Creature(1, 9);
        monster.Character = monster.Character.With(_w => { _w.Status = CreatureStatus.Dying; });
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var services = new FightAiServices([dying, monster], new CombatState(arena, [], [], [], []) { InCombat = true },
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([1]));
        return (services.Map, dying, monster);
    }

    [Fact]
    public void BandageDyingReportsADyingPartyMemberWithoutApplying()
    {
        var (map, dying, _) = Fight();

        Assert.True(map.BandageDying(false));
        Assert.Equal(CreatureStatus.Dying, dying.Character.Status);
        Assert.Equal(4, dying.DyingTurns);
    }

    [Fact]
    public void BandageDyingAppliesToOneAndStopsDying()
    {
        var (map, dying, monster) = Fight();

        Assert.True(map.BandageDying(true));

        Assert.Equal(CreatureStatus.Unconscious, dying.Character.Status);
        Assert.Equal(0, dying.DyingTurns);
        Assert.Equal(CreatureStatus.Dying, monster.Character.Status); // the other side is not bandaged
        Assert.False(map.BandageDying(false));
    }
}
