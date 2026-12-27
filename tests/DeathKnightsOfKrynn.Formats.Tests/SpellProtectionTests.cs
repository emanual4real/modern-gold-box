using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from magic.pas (DKK): SpellBless, SpellBarkskin, SpellProtection, SpellShield, SpellIronSkin, SpellFireShield, SpellResistCold,
// SpellResistFire, SpellGlobeOfInvulnerability, SpellMinorGlobeOfInvulnerability, SpellMirrorImage, SpellBlink, SpellImmuneBreath, SpellPrayer;
// InitSpellFns 2826. Every die rolls 3.
public sealed class SpellProtectionTests
{
    private static (SpellCaster Caster, DeathKnightsOfKrynn.Core.Combat.EffectEngine Engine, RoundCreature Self, RoundCreature Friend, RoundCreature Foe) Setup(
        sbyte side = 0, bool quickFight = false)
    {
        var self = ResistanceEffectTests.Creature(side, 5);
        self.Character = self.Character.With(_w => { _w.Combat = self.Character.Combat.With(_w => { _w.QuickFight = (byte)(quickFight ? 1 : 0); }); });
        var friend = ResistanceEffectTests.Creature(side, 6);
        var foe = ResistanceEffectTests.Creature((sbyte)(1 - side), 9);
        var engine = ResistanceEffectTests.Engine(true, 3, self, friend, foe);
        engine.State.CurrentCreature = self;
        return (new SpellCaster(engine, (_, _) => true, _ => false), engine, self, friend, foe);
    }

    private static Effect? Find(RoundCreature creature, byte effect) => creature.Character.Effects.FirstOrDefault(e => e.Id == effect);

    private static byte EffectOf(byte spell) => SpellTable.Get(spell)!.Value.EffectId;

    [Theory]
    [InlineData(19)]
    [InlineData(2)]
    [InlineData(90)]
    [InlineData(8)]
    [InlineData(24)]
    [InlineData(63)]
    [InlineData(88)]
    [InlineData(45)]
    [InlineData(95)]
    [InlineData(6)]
    [InlineData(16)]
    [InlineData(52)]
    [InlineData(54)]
    [InlineData(69)]
    [InlineData(101)]
    [InlineData(112)]
    public void ThePlainProtectionsResolveTheirSpellOnTheTargets(int spell)
    {
        var (caster, engine, _, friend, _) = Setup();
        caster.InitSpellFns();
        engine.State.SpellTargets.Add(friend);

        caster.CastSpell((byte)spell, true, false, () => true, () => false, () => { }, () => false);

        var effect = Find(friend, EffectOf((byte)spell));
        Assert.NotNull(effect);
        Assert.Equal(6, effect!.Strength); // the casting level of a caster with no class
    }

    // magic.pas:1576, 2531: ResolveSpell passes the spell's message to AddEffectWithMessage, which shows it after the target's name.
    [Theory]
    [InlineData(25, "is silenced")]
    [InlineData(97, "is invisible")]
    public void AResolvedSpellSaysItsMessageForEachTargetItTook(int spell, string said)
    {
        var (caster, engine, _, friend, _) = Setup();
        caster.InitSpellFns();
        engine.State.SpellTargets.Add(friend);

        caster.CastSpell((byte)spell, true, false, () => true, () => false, () => { }, () => false);

        Assert.Equal(said, ((CombatCueLog)engine.Messages).Cues.Last().Text);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(105)]
    public void BlessReachesOnlyTheCastersOwnSide(int spell)
    {
        var (caster, engine, self, friend, foe) = Setup();
        caster.InitSpellFns();
        engine.State.SpellTargets.AddRange([self, friend, foe]);

        caster.CastSpell((byte)spell, true, false, () => true, () => false, () => { }, () => false);

        Assert.NotNull(Find(self, EffectOf((byte)spell)));
        Assert.NotNull(Find(friend, EffectOf((byte)spell)));
        Assert.Null(Find(foe, EffectOf((byte)spell)));
        Assert.Null(engine.State.SpellTargets[2]);
    }

    [Fact]
    public void MirrorImageStrengthHoldsTheImagesAndTheLevel()
    {
        var (caster, engine, _, friend, _) = Setup();
        caster.InitSpellFns();
        engine.State.SpellTargets.Add(friend);

        caster.CastSpell(32, true, false, () => true, () => false, () => { }, () => false);

        Assert.Equal(0x36, Find(friend, EffectOf(32))!.Strength); // 1d4 = 3 in the high nibble, level 6 in the low
    }

    [Theory]
    [InlineData(0, 6)]
    [InlineData(1, 22)]
    public void PrayerAddsSixteenForTheCastersSide(int side, int strength)
    {
        var (caster, engine, self, friend, _) = Setup((sbyte)side);
        caster.InitSpellFns();
        engine.State.SpellTargets.AddRange([self, friend]);

        caster.CastSpell(42, true, false, () => true, () => false, () => { }, () => false);

        Assert.Equal(strength, Find(friend, EffectOf(42))!.Strength);
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(1, 54)]
    public void FireShieldGivesTheChosenShieldAndShockAttacker(int choice, int shield)
    {
        var (caster, _, self, _, _) = Setup();
        caster.FlameChoice = () => choice;

        caster.SpellFireShield();

        var duration = SpellRules.CalcSpellDuration(85, 6, (_, _) => 3);
        Assert.Equal(duration, Find(self, (byte)shield)!.Duration);
        Assert.Equal(duration, Find(self, 112)!.Duration);
        Assert.Equal(2, self.Character.Effects.Count);
    }

    // magic.pas SpellFireShield passes isText + protectedText with either shield, and '' with the shock effect.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FireShieldSaysTheCasterIsProtectedOnce(int choice)
    {
        var (caster, engine, _, _, _) = Setup();
        caster.FlameChoice = () => choice;

        caster.SpellFireShield();

        Assert.Single(((CombatCueLog)engine.Messages).Cues, cue => cue.Text == "is protected");
    }

    [Fact]
    public void FireShieldAsksAgainUntilTheAbortIsConfirmed()
    {
        var (caster, _, self, _, _) = Setup();
        var picks = new Queue<int>([5, 7, 1]);
        var asked = 0;
        caster.FlameChoice = () => picks.Dequeue();
        caster.ConfirmFlameAbort = () => { asked++; return false; };

        caster.SpellFireShield();

        Assert.Equal(2, asked); // two bad choices, each asked about, then the cold shield
        Assert.NotNull(Find(self, 54));
    }

    [Fact]
    public void FireShieldAbortedGivesNothing()
    {
        var (caster, _, self, _, _) = Setup();
        caster.FlameChoice = () => 9;
        caster.ConfirmFlameAbort = () => true;

        caster.SpellFireShield();

        Assert.Empty(self.Character.Effects);
    }

    [Fact]
    public void FireShieldWithNoMenuIsAbandoned()
    {
        var (caster, _, self, _, _) = Setup();
        caster.SpellFireShield();
        Assert.Empty(self.Character.Effects);
    }

    [Fact]
    public void AQuickFightCasterRollsOneDieTwoForTheShield()
    {
        var (caster, _, self, _, _) = Setup(quickFight: true);

        caster.SpellFireShield(); // 1d2 rolls 2 (the scripted 3, kept inside the die), so choice 1: the cold shield

        Assert.NotNull(Find(self, 54));
        Assert.Null(Find(self, 50));
    }
}
