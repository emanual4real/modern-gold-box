using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from magic.pas (DKK): ResolveSpell 912-, ApplyEffectToTargets 1245-, CastOneSide 1272-, HasteSlowLogic 1900-, CastSpell 992-,
// SpellNoEffect 1721; fxengine.pas AddEffectWithMessage 1065. A scripted roll of 1 fails a saving throw and 20 makes it.
public sealed class SpellCasterTests
{
    private const int Fail = 1;
    private const int Pass = 20;

    private static byte Spell(Func<SpellInfo, bool> match) =>
        (byte)Enumerable.Range(1, SpellTable.Count).First(id => match(SpellTable.Get((byte)id)!.Value));

    private static (SpellCaster Caster, DeathKnightsOfKrynn.Core.Combat.EffectEngine Engine, RoundCreature Self) Setup(
        int roll, bool inCombat, params RoundCreature[] others)
    {
        var self = ResistanceEffectTests.Creature(0, 5);
        var engine = ResistanceEffectTests.Engine(inCombat, roll, [self, .. others]);
        engine.State.CurrentCreature = self;
        return (new SpellCaster(engine, (_, _) => true, _ => false), engine, self);
    }

    private static bool Has(RoundCreature creature, byte effect) => creature.Character.Effects.Any(e => e.Id == effect);

    [Fact]
    public void ResolveSpellWithNoTargetsDoesNothing()
    {
        var (caster, engine, _) = Setup(Fail, true);
        engine.State.ElementMask = 5;

        caster.ResolveSpell(10, 0, false, 0, 0);

        Assert.Equal(0, engine.State.ElementMask); // magic.pas:918-921 set the mask before the target count is read
    }

    [Fact]
    public void AFailedSaveGivesTheEffectAtTheCastingLevel()
    {
        var spell = Spell(s => s.SaveEffect == 1 && s.EffectId > 0);
        var info = SpellTable.Get(spell)!.Value;
        var target = ResistanceEffectTests.Creature(1, 9);
        var (caster, engine, _) = Setup(Fail, true, target);
        engine.State.SpellTargets.Add(target);

        caster.ResolveSpell(spell, 0, false, 0, 0);

        var effect = Assert.Single(target.Character.Effects, e => e.Id == info.EffectId);
        Assert.Equal(6, effect.Strength); // no casting class: caster level 6
    }

    [Fact]
    public void AMadeSaveLeavesATargetUnaffectedWhenTheSaveNegates()
    {
        var spell = Spell(s => s.SaveEffect == 1 && s.EffectId > 0);
        var target = ResistanceEffectTests.Creature(1, 9);
        var (caster, engine, _) = Setup(Pass, true, target);
        engine.State.SpellTargets.Add(target);

        caster.ResolveSpell(spell, 0, false, 0, 0);

        Assert.Empty(target.Character.Effects);
    }

    [Fact]
    public void AnExplicitStrengthIsUsedAndASaveDoesNotMatterWithoutASaveEffect()
    {
        var spell = Spell(s => s.SaveEffect == 0 && s.EffectId > 0);
        var info = SpellTable.Get(spell)!.Value;
        var target = ResistanceEffectTests.Creature(1, 9);
        var (caster, engine, _) = Setup(Pass, true, target);
        engine.State.SpellTargets.Add(target);

        caster.ResolveSpell(spell, 77, false, 0, 0);

        Assert.Equal(77, Assert.Single(target.Character.Effects, e => e.Id == info.EffectId).Strength);
    }

    [Fact]
    public void ANilTargetIsSkipped()
    {
        var spell = Spell(s => s.SaveEffect == 0 && s.EffectId > 0);
        var target = ResistanceEffectTests.Creature(1, 9);
        var (caster, engine, _) = Setup(Fail, true, target);
        engine.State.SpellTargets.AddRange([null, target]);

        caster.ResolveSpell(spell, 0, false, 0, 0);

        Assert.NotEmpty(target.Character.Effects);
    }

    [Fact]
    public void DamageIsInflictedAndTheElementMaskIsClearedAfter()
    {
        var spell = Spell(s => s.SaveEffect == 0 && s.EffectId == 0 && s.CastClass == 3);
        var target = ResistanceEffectTests.Creature(1, 9);
        target.Character = target.Character.With(_w => { _w.HitPoints = new HitPoints(40, 40, 40, 0, 0); });
        var (caster, engine, _) = Setup(Fail, true, target);
        engine.State.SpellTargets.Add(target);

        caster.ResolveSpell(spell, 0, false, 12, 0x09);

        Assert.Equal(28, target.Character.HitPoints.Current);
        Assert.Equal(0, engine.State.ElementMask);
    }

    [Fact]
    public void CastOneSideDropsTheOtherSideAndThoseWithAnEnemyBeside()
    {
        var spell = Spell(s => s.SaveEffect == 0 && s.EffectId > 0);
        var friend = ResistanceEffectTests.Creature(0, 6);
        var busy = ResistanceEffectTests.Creature(0, 7);
        var foe = ResistanceEffectTests.Creature(1, 9);
        var (_, engine, self) = Setup(Fail, true, friend, busy, foe);
        var caster = new SpellCaster(engine, (_, _) => true, creature => ReferenceEquals(creature, busy));
        engine.State.CurrentSpellIndex = spell;
        engine.State.SpellTargets.AddRange([self, friend, busy, foe]);

        caster.CastOneSide(0, true);

        Assert.Equal(1, engine.State.AreaSpellActive);
        Assert.Equal([self, friend, null, null], engine.State.SpellTargets);
        Assert.NotEmpty(friend.Character.Effects);
        Assert.Empty(busy.Character.Effects);
        Assert.Empty(foe.Character.Effects);
    }

    [Fact]
    public void OutOfCombatCastOneSideIgnoresAdjacentEnemies()
    {
        var spell = Spell(s => s.SaveEffect == 0 && s.EffectId > 0);
        var friend = ResistanceEffectTests.Creature(0, 6);
        var (_, engine, _) = Setup(Fail, false, friend);
        var caster = new SpellCaster(engine, (_, _) => true, _ => true);
        engine.State.CurrentSpellIndex = spell;
        engine.State.SpellTargets.Add(friend);

        caster.CastOneSide(0, false);

        Assert.NotEmpty(friend.Character.Effects);
    }

    [Fact]
    public void HasteSlowLogicOnlyRemovesTheCounterEffectFromATargetThatHasIt()
    {
        var spell = Spell(s => s.EffectId == SpellCaster.HastedEffect);
        var slowed = ResistanceEffectTests.Creature(0, 6);
        slowed.Character = slowed.Character.With(_w => { _w.Effects = [new Effect(SpellCaster.SlowedEffect, 5, 0, 0)]; });
        var plain = ResistanceEffectTests.Creature(0, 7);
        var foe = ResistanceEffectTests.Creature(1, 9);
        var (caster, engine, _) = Setup(Fail, true, slowed, plain, foe);
        engine.State.CurrentSpellIndex = spell;
        engine.State.SpellTargets.AddRange([slowed, plain, foe]);

        caster.HasteSlowLogic(SpellCaster.SlowedEffect, 0);

        Assert.False(Has(slowed, SpellCaster.SlowedEffect));
        Assert.False(Has(slowed, SpellCaster.HastedEffect)); // it only lost the counter effect
        Assert.True(Has(plain, SpellCaster.HastedEffect));
        Assert.False(Has(foe, SpellCaster.HastedEffect));
    }

    [Fact]
    public void HasteSlowLogicServesOnlyAsManyTargetsAsTheCastingLevel()
    {
        var spell = Spell(s => s.EffectId == SpellCaster.HastedEffect);
        var party = Enumerable.Range(0, 8).Select(i => ResistanceEffectTests.Creature(0, 6 + i)).ToArray();
        var (caster, engine, _) = Setup(Fail, true, party);
        engine.State.CurrentSpellIndex = spell;
        engine.State.SpellTargets.AddRange(party);

        caster.HasteSlowLogic(SpellCaster.SlowedEffect, 0);

        Assert.Equal(6, party.Count(c => Has(c, SpellCaster.HastedEffect))); // caster level 6
    }

    [Fact]
    public void AMonsterAlwaysSavesAgainstHoldPerson()
    {
        var monster = ResistanceEffectTests.Creature(1, 9, race: Race.Monster);
        var human = ResistanceEffectTests.Creature(1, 10);
        var (caster, engine, _) = Setup(Fail, true, monster, human);
        engine.State.CurrentSpellIndex = 23;
        engine.State.SpellTargets.AddRange([monster, human]);

        caster.ApplyEffectToTargets(0);

        var effect = SpellTable.Get(23)!.Value.EffectId;
        Assert.False(Has(monster, effect));
        Assert.True(Has(human, effect));
    }

    [Fact]
    public void CharmMonstersCarriesTheCastersSideInStrengthToItsLastTargetToo()
    {
        var first = ResistanceEffectTests.Creature(1, 9);
        var last = ResistanceEffectTests.Creature(1, 10);
        var (caster, engine, _) = Setup(Fail, true, first, last);
        engine.State.CurrentSpellIndex = 81;
        engine.State.SpellTargets.AddRange([first, last]);

        caster.ApplyEffectToTargets(0);

        var effect = SpellTable.Get(81)!.Value.EffectId;
        Assert.Equal(6, Assert.Single(first.Character.Effects, e => e.Id == effect).Strength); // side 0: 6 + 0
        Assert.True(Has(last, effect)); // DECIDED (user, 2026-12-25): the forced save of magic.pas:1264-1268 is fixed
    }

    [Fact]
    public void ThePickPastTheBudgetIsUnaffected()
    {
        // DECIDED (user, 2026-12-25): magic.pas:1264-1268 applies only to the pick that passed the budget.
        var first = ResistanceEffectTests.Creature(1, 9);
        var last = ResistanceEffectTests.Creature(1, 10);
        var (caster, engine, _) = Setup(Fail, true, first, last);
        engine.State.CurrentSpellIndex = 81;
        engine.State.SpellTargets.AddRange([first, last]);
        engine.State.OverBudgetPick = last;

        caster.ApplyEffectToTargets(0);

        var effect = SpellTable.Get(81)!.Value.EffectId;
        Assert.True(Has(first, effect));
        Assert.False(Has(last, effect));
    }

    [Fact]
    public void CastSpellRunsTheHandlerWithTheSpellCurrentThenClearsIt()
    {
        var (caster, engine, self) = Setup(Fail, true);
        byte seen = 255;
        byte area = 255;
        caster.Register(5, () => { seen = engine.State.CurrentSpellIndex; area = 9; });
        engine.State.AreaSpellActive = 1;
        self.Character = self.Character.With(_w => { _w.Effects = [new Effect(25, 5, 0, 0)]; }); // invisible
        var lost = 0;

        var cast = caster.CastSpell(5, true, false, () => true, () => false, () => lost++, () => false);

        Assert.True(cast);
        Assert.Equal(5, seen);
        Assert.Equal(1, lost);
        Assert.Equal(0, engine.State.CurrentSpellIndex);
        Assert.Equal(0, engine.State.AreaSpellActive);
        Assert.False(Has(self, 25));
    }

    [Fact]
    public void AnItemCastDoesNotSpendTheSpell()
    {
        var (caster, engine, _) = Setup(Fail, true);
        engine.State.UsingItem = true;
        var lost = 0;

        caster.CastSpell(5, true, false, () => true, () => false, () => lost++, () => false);

        Assert.Equal(0, lost);
    }

    [Fact]
    public void ACombatCastWithoutTargetsAsksToAbortAndKeepsAskingUntilYes()
    {
        var (caster, _, _) = Setup(Fail, true);
        var picks = 0;
        var asked = 0;
        var lost = 0;

        var cast = caster.CastSpell(5, true, false, () => { picks++; return false; }, () => ++asked == 2, () => lost++, () => false);

        Assert.False(cast);
        Assert.Equal((2, 2, 1), (picks, asked, lost));
    }

    [Fact]
    public void ANoPromptAbortSpendsTheSpellWithoutAsking()
    {
        var (caster, _, _) = Setup(Fail, true);
        var lost = 0;

        caster.CastSpell(5, true, true, () => false, () => throw new InvalidOperationException(), () => lost++, () => false);

        Assert.Equal(1, lost);
    }

    [Fact]
    public void OutsideCombatASpellWithoutACampTargetMayBeLost()
    {
        var spell = Spell(s => s.CampTarget == 0);
        var (caster, _, _) = Setup(Fail, false);
        var lost = 0;
        var ran = false;
        caster.Register(spell, () => ran = true);

        var cast = caster.CastSpell(spell, false, false, () => true, () => false, () => lost++, () => true);

        Assert.False(cast);
        Assert.Equal(1, lost);
        Assert.False(ran);
    }

    [Fact]
    public void OutsideCombatAnItemWithoutACampTargetMayBeUsedAnyway()
    {
        var spell = Spell(s => s.CampTarget == 0);
        var (caster, engine, _) = Setup(Fail, false);
        engine.State.UsingItem = true;
        var lost = 0;

        Assert.True(caster.CastSpell(spell, false, false, () => false, () => false, () => lost++, () => true));
        Assert.False(caster.CastSpell(spell, false, false, () => false, () => false, () => lost++, () => false));
        Assert.Equal(0, lost);
    }

    [Fact]
    public void ASpellWithNoTargetsOutsideCombatJustEnds()
    {
        var spell = Spell(s => s.CampTarget != 0);
        var (caster, _, _) = Setup(Fail, false);
        var lost = 0;

        Assert.False(caster.CastSpell(spell, false, false, () => false, () => throw new InvalidOperationException(), () => lost++, () => false));
        Assert.Equal(0, lost);
    }

    [Fact]
    public void TheUnusedSlotDoesNothing()
    {
        var (caster, engine, _) = Setup(Fail, true);
        caster.InitSpellFns();
        SpellCaster.SpellNoEffect();

        Assert.True(caster.CastSpell(0, true, false, () => true, () => false, () => { }, () => false));
        Assert.Empty(engine.State.SpellTargets);
    }
}
