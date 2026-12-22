using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from gdconsts.pas:1656- (the spell table), effhndlr.pas: EffMirrorImage 935-945, EffMajorGlobe 1180-1184,
// EffMinorGlobe 1199-1203 and EffReflectSpell 1404-1422; effect ids from includes/c_effect.pas.
public sealed class SpellProtectionTests
{
    private static EffectEngine Engine(int[] rolls, params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        return new FightAiServices(creatures, new CombatState(arena, [], [], [], []) { InCombat = true },
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted(rolls)).Effects;
    }

    private static RoundCreature With(sbyte side, int x, params Effect[] effects)
    {
        var creature = ResistanceEffectTests.Creature(side, x);
        creature.Character = creature.Character with { Effects = effects };
        return creature;
    }

    [Fact]
    public void TheSpellTableHoldsEveryRow()
    {
        Assert.Null(SpellTable.Get(0));
        Assert.Null(SpellTable.Get(115));
        var bless = SpellTable.Get(1)!.Value;
        Assert.Equal((0, 1, 6, 10), ((int)bless.CastClass, (int)bless.Level, (int)bless.Range, (int)bless.Targeting));
        Assert.Equal(1, bless.EffectId);
        var mirror = SpellTable.Get(32)!.Value;
        Assert.Equal((3, 2, 28), ((int)mirror.CastClass, (int)mirror.Level, (int)mirror.EffectId));
        Assert.Equal(0xF0, SpellTable.Get(27)!.Value.Targeting); // Snake Charm's $F0
        var minor = SpellTable.Get(88)!.Value;
        Assert.Equal((4, 63), ((int)minor.Level, (int)minor.EffectId));
        Assert.Equal((6, 59), ((int)SpellTable.Get(63)!.Value.Level, (int)SpellTable.Get(63)!.Value.EffectId));
    }

    [Theory]
    [InlineData(59, 32, true)]  // Major globe cancels Mirror Image (level 2)
    [InlineData(59, 88, true)]  // and a level 4 spell
    [InlineData(59, 63, false)] // not a level 6 spell
    [InlineData(63, 32, true)]  // Minor globe cancels level 2
    [InlineData(63, 88, false)] // not level 4
    public void AGlobeCancelsSpellsBelowItsLevel(byte globe, byte spell, bool cancelled)
    {
        var target = With(1, 10, new Effect(globe, 10, 0, 0));
        var engine = Engine([1], target);
        engine.State.CurrentSpellIndex = spell;
        engine.State.CurrentDamage = 7;
        engine.State.CurrentEffectId = 5;

        engine.TriggerEffect(target, globe);

        Assert.Equal(cancelled ? 0 : 7, engine.State.CurrentDamage);
        Assert.Equal(cancelled ? 0 : 5, engine.State.CurrentEffectId);
    }

    [Fact]
    public void AGlobeDoesNothingWhenNoSpellIsBeingCast()
    {
        var target = With(1, 10, new Effect(59, 10, 0, 0));
        var engine = Engine([1], target);
        engine.State.CurrentDamage = 7;

        engine.TriggerEffect(target, 59);

        Assert.Equal(7, engine.State.CurrentDamage);
    }

    [Fact]
    public void AMirrorImageStrikeCancelsTheAttackAndLosesStrength()
    {
        var target = With(1, 10, new Effect(28, 10, 0x20, 0)); // 2 images: d3
        var engine = Engine([2], target);
        engine.State.CurrentDamage = 9;

        engine.TriggerEffect(target, 28);

        Assert.Equal(0, engine.State.CurrentDamage);
        Assert.Equal(0x1F, Assert.Single(target.Character.Effects).Strength);
    }

    [Fact]
    public void AMirrorImageMissLeavesTheAttack()
    {
        var target = With(1, 10, new Effect(28, 10, 0x20, 0));
        var engine = Engine([1], target);
        engine.State.CurrentDamage = 9;

        engine.TriggerEffect(target, 28);

        Assert.Equal(9, engine.State.CurrentDamage);
        Assert.Equal(0x20, target.Character.Effects[0].Strength);
    }

    [Fact]
    public void AnAreaSpellNeverStrikesAnImage()
    {
        var target = With(1, 10, new Effect(28, 10, 0x20, 0));
        var engine = Engine([2], target);
        engine.State.CurrentDamage = 9;
        engine.State.CurrentSpellIndex = 47;
        engine.State.AreaSpellActive = 1;

        engine.TriggerEffect(target, 28);

        Assert.Equal(9, engine.State.CurrentDamage);
    }

    [Fact]
    public void AnImageSpellThatIsNotAnAreaSpellStrikesTheImage()
    {
        var target = With(1, 10, new Effect(28, 10, 0x20, 0));
        var engine = Engine([2], target);
        engine.State.CurrentDamage = 9;
        engine.State.CurrentSpellIndex = 47;

        engine.TriggerEffect(target, 28);

        Assert.Equal(0, engine.State.CurrentDamage);
    }

    [Fact]
    public void AMirrorImageAtStrengthOneEndsWhenStruck()
    {
        // The roll is d(1 div 16 + 1) = d1, never above 1, so the effect cannot be struck at strength below 16.
        var target = With(1, 10, new Effect(28, 10, 1, 0));
        var engine = Engine([1], target);
        engine.State.CurrentDamage = 9;

        engine.TriggerEffect(target, 28);

        Assert.Equal(9, engine.State.CurrentDamage);
        Assert.Single(target.Character.Effects);
    }

    [Fact]
    public void AnAreaTargetedSpellIsAlwaysReflectedAtItsCaster()
    {
        var caster = With(0, 4);
        var target = With(1, 10, new Effect(71, 10, 0, 0));
        var other = With(1, 12);
        var engine = Engine([5], caster, target, other);
        engine.State.CurrentCreature = caster;
        engine.State.CurrentSpellIndex = 25; // Silence 15' Radius, targeting 31 (above 14)
        Assert.True(SpellTable.Get(25)!.Value.Targeting > 14);
        engine.State.SpellTargets.AddRange([target, other]);

        engine.Trigger(6, target);

        Assert.Same(caster, engine.State.SpellTargets[0]);
        Assert.Same(other, engine.State.SpellTargets[1]);
        Assert.Equal((4, caster.Y), (engine.State.TargetX, engine.State.TargetY));
        Assert.Null(engine.State.Redirect);
    }

    [Theory]
    [InlineData(1, true)]  // a d10 of 1 reflects a single-target spell
    [InlineData(2, false)]
    public void ASingleTargetSpellIsReflectedOneTimeInTen(int roll, bool reflected)
    {
        var caster = With(0, 4);
        var target = With(1, 10, new Effect(71, 10, 0, 0));
        var engine = Engine([roll], caster, target);
        engine.State.CurrentCreature = caster;
        engine.State.CurrentSpellIndex = 4; // Charm Person, targeting 4
        engine.State.SpellTargets.Add(target);

        engine.TriggerEffect(target, 71);

        Assert.Same(reflected ? caster : target, engine.State.SpellTargets[0]);
    }

    [Fact]
    public void AReflectedSpellChangesTheCreatureTheRestOfTheConditionActsOn()
    {
        // Condition 6 (damage taken) fires Reflect spell (71) before Cold vulnerable (75): the caster, not the target, takes the
        // double cold damage rule's handler call. A creature that has the effect shows which one the later effects reach.
        var caster = With(0, 4, new Effect(75, 10, 0, 0));
        var target = With(1, 10, new Effect(71, 10, 0, 0));
        var engine = Engine([5], caster, target);
        engine.State.CurrentCreature = caster;
        engine.State.CurrentSpellIndex = 25;
        engine.State.SpellTargets.Add(target);
        engine.State.ElementMask = 0x02;
        engine.State.CurrentDamage = 10;

        engine.Trigger(6, target);

        Assert.Equal(20, engine.State.CurrentDamage); // Cold vulnerable ran on the caster
    }

    [Fact]
    public void ReflectWithNoSpellDoesNothing()
    {
        var caster = With(0, 4);
        var target = With(1, 10, new Effect(71, 10, 0, 0));
        var engine = Engine([1], caster, target);
        engine.State.CurrentCreature = caster;
        engine.State.SpellTargets.Add(target);

        engine.TriggerEffect(target, 71);

        Assert.Same(target, engine.State.SpellTargets[0]);
    }

    [Fact]
    public void TheServicesReadTheTable()
    {
        var services = new FightAiServices([], new CombatState(new CombatArena(new byte[CombatArena.Width * CombatArena.Height]), [], [], [], []),
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([1]));
        Assert.Equal(SpellTable.Get(47)!.Value.AiPriority, services.SpellAiPriority(47));
        Assert.Equal(SpellTable.Get(47)!.Value.SaveType, services.SpellSaveType(47));
        Assert.Equal(0, services.SpellSaveType(0));
    }
}
