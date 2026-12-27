using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from effhndlr.pas (DKK): EffStunOnHit 701-709, ParalyzeTarget 633-642, EffParalyzingHit 1382-1385,
// EffRangerDamageBonus 1677-1684, EffDamageEqualsHitPoints 1788-1796, EffTypeDamageBonus 1798-1805, EffRequirePlusThreeWeapon 1237-1245
// and ImproveRolls 689-693; the effect ids are those of includes/c_effect.pas.
public sealed class DamageEffectTests
{
    private const int FailedSave = 1; // a natural 1 fails
    private const int MadeSave = 20; // a natural 20 succeeds

    private static (RoundCreature Striker, RoundCreature Target, EffectEngine Engine) Pair(
        byte effect, int roll, bool inCombat = true, byte targetTypeFlags = 0, byte targetImmunity = 0)
    {
        var striker = ResistanceEffectTests.WithEffect(effect);
        var target = ResistanceEffectTests.Creature(1, 12);
        target.Character = target.Character.With(_w => {
            _w.Identity = target.Character.Identity.With(_w => { _w.TypeFlags = targetTypeFlags; _w.ImmunityFlags = targetImmunity; });
         });
        striker.Target = target;
        return (striker, target, ResistanceEffectTests.Engine(inCombat, roll, striker, target));
    }

    [Theory]
    [InlineData(FailedSave, true, true)]
    [InlineData(MadeSave, true, false)]
    [InlineData(FailedSave, false, false)]
    public void StunOnHitEntanglesTheTargetForThreeMinutesUnlessItSaves(int roll, bool inCombat, bool entangled)
    {
        var (striker, target, engine) = Pair(2, roll, inCombat);

        engine.Trigger(2, striker);

        var effect = target.Character.Effects.SingleOrDefault(e => e.Id == 6);
        Assert.Equal(entangled, effect is not null);
        if (entangled)
        {
            Assert.Equal(3, effect!.Duration);
        }
    }

    [Fact]
    public void StunOnHitWithNoTargetDoesNothing()
    {
        var (striker, _, engine) = Pair(2, FailedSave);
        striker.Target = null;

        engine.Trigger(2, striker);

        Assert.Equal(0, striker.Character.Effects.Count(e => e.Id == 6));
    }

    [Theory]
    [InlineData(FailedSave, true)]
    [InlineData(MadeSave, false)]
    public void AParalyzingHitHoldsTheTargetForAHundredMinutesUnlessItSaves(int roll, bool held)
    {
        var (striker, target, engine) = Pair(69, roll);

        engine.Trigger(2, striker);

        var effect = target.Character.Effects.SingleOrDefault(e => e.Id == 52);
        Assert.Equal(held, effect is not null);
        if (held)
        {
            Assert.Equal(100, effect!.Duration);
            Assert.Equal(12, effect.Strength);
        }
    }

    [Theory]
    [InlineData(0x08, 8)]
    [InlineData(0x00, 5)]
    public void ARangerBonusAddsTheRangerLevelsAgainstItsKind(int flags, int expected)
    {
        var (striker, _, engine) = Pair(105, FailedSave, targetTypeFlags: (byte)flags);
        striker.Character = striker.Character.With(_w => {
            _w.Progression = striker.Character.Progression.With(_w => { _w.ClassLevels = [0, 0, 5, 0, 3, 0, 0, 0]; });
         });
        engine.State.CurrentDamage = 5;

        engine.Trigger(4, striker);

        Assert.Equal(expected, engine.State.CurrentDamage);
    }

    [Theory]
    [InlineData(0x20, 5, 8)]
    [InlineData(0x20, 254, 1)] // the damage is a Byte
    [InlineData(0x40, 5, 5)]
    public void TheTypeBonusIsThreeAgainstItsKind(int flags, int damage, int expected)
    {
        var (striker, _, engine) = Pair(115, FailedSave, targetTypeFlags: (byte)flags);
        engine.State.CurrentDamage = (byte)damage;

        engine.Trigger(4, striker);

        Assert.Equal(expected, engine.State.CurrentDamage);
    }

    [Theory]
    [InlineData(0x01, 10)]
    [InlineData(0x02, 3)]
    public void DamageEqualsTheStrikersHitPointsAgainstATargetWithTheImmunityFlag(int immunity, int expected)
    {
        var (striker, _, engine) = Pair(114, FailedSave, targetImmunity: (byte)immunity);
        engine.State.CurrentDamage = 3;

        engine.Trigger(4, striker);

        Assert.Equal(expected, engine.State.CurrentDamage);
    }

    [Fact]
    public void AnOutOfCombatHandlerThatReadsTheTargetDoesNothing()
    {
        var (striker, _, engine) = Pair(115, FailedSave, inCombat: false, targetTypeFlags: 0x20);
        engine.State.CurrentDamage = 5;

        engine.Trigger(4, striker);

        Assert.Equal(5, engine.State.CurrentDamage);
    }

    [Theory]
    [InlineData(false, 0, Race.Human, 9, 0)] // bare hands
    [InlineData(true, 2, Race.Human, 9, 0)]
    [InlineData(true, -1, Race.Human, 9, 0)]
    [InlineData(true, 3, Race.Human, 9, 9)]
    [InlineData(true, 0, Race.Monster, 4, 9)]
    [InlineData(true, 0, Race.Monster, 3, 0)]
    public void APlusThreeCreatureTakesNothingFromWeakerWeapons(bool armed, int plus, Race race, int level, int expected)
    {
        var target = ResistanceEffectTests.WithEffect(66);
        var attacker = armed
            ? ResistanceEffectTests.Creature(0, 10, race, (sbyte)level, ResistanceEffectTests.Held(ResistanceEffectTests.Sword, (sbyte)plus))
            : ResistanceEffectTests.Creature(0, 10, race, (sbyte)level);
        var engine = ResistanceEffectTests.Engine(true, 1, attacker, target);
        engine.State.CurrentCreature = attacker;
        engine.State.CurrentDamage = 9;

        engine.Trigger(5, target);

        Assert.Equal(expected, engine.State.CurrentDamage);
    }
}
