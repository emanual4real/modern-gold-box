using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from effhndlr.pas (DKK): EffHalfElfResistance 830-836, EffImmuneElectricity 1232-1235, EffProtNormalMissiles
// 1101-1106, AvoidMissile 1071-1084, FindDamagingWeapon 1087-1100, NullifyAttack 646-652, EffColdVulnerable 1468-1471, EffHealedByFire
// 1473-1484, EffImmuneBreath 1448-1454, EffImmuneConfusion 1532-1535, EffResistColdAndElectricity 1537-1541, EffImmuneFear 1592-1595,
// EffHalfDamageFromWeaponClass 1597-1603, EffElfResistance 1620-1626, EffImmuneSleepCharm 1628-1632, EffImmuneParalysis 1634-1637,
// EffImmuneCold 1639-1642 and EffWeaponResistance 1667-1675; the effect ids are those of includes/c_effect.pas.
public sealed class ResistanceEffectTests
{
    internal const byte Sword = 1;
    internal const byte Spear = 2;
    internal const byte Mace = 3;
    internal const byte Bow = 6;
    internal const byte Arrows = 30;

    private const byte Fire = 0x01;
    private const byte Cold = 0x02;
    private const byte Electricity = 0x04;
    private const byte Magical = 0x08;
    private const byte Breath = 0x20;

    internal static BaseItemTable Table()
    {
        var items = Enumerable.Repeat(new BaseItem(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), Arrows + 1).ToArray();
        items[Sword] = items[Sword] with { Hands = 1, WeaponClass = 0 };
        items[Spear] = items[Spear] with { Hands = 1, WeaponClass = 1 };
        items[Mace] = items[Mace] with { Hands = 1, WeaponClass = 0x80 };
        // A bow fires arrows (flags $08 and $01).
        items[Bow] = items[Bow] with { Hands = 2, WeaponClass = 1, Range = 8, Flags = 0x09 };
        items[Arrows] = items[Arrows] with { Slot = 11 };
        return new BaseItemTable(items);
    }

    internal static Item Held(byte type, sbyte plus = 0) =>
        new("Item " + type, type, [0, 0, 0], plus, 0, true, 0, false, 0, 0, 0, 0, 0, 0, null);

    internal static RoundCreature Creature(sbyte side, int x, Race race = Race.Human, sbyte level = 5, params Item[] items)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return new RoundCreature(character.With(_w => {
            _w.Enabled = true;
            _w.Items = items;
            _w.Identity = character.Identity.With(_w => { _w.Race = race; });
            _w.Progression = character.Progression.With(_w => { _w.HighestLevel = level; });
            _w.HitPoints = character.HitPoints.With(_w => { _w.Current = 10; _w.Maximum = 20; });
            _w.Combat = character.Combat.With(_w => { _w.Side = side; });
         }))
        {
            X = x,
            Y = 5,
            IconSize = 1,
        };
    }

    internal static EffectEngine Engine(bool inCombat, int roll, params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        return new FightAiServices(creatures, new CombatState(arena, [], [], [], []) { InCombat = inCombat }, Table(), 0, 0, 0,
            new CombatRollsTests.Scripted([roll])).Effects;
    }

    internal static RoundCreature WithEffect(byte id, params Item[] items)
    {
        var creature = Creature(1, 15, items: items);
        creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect(id, 3, 0, 0)]; });
        return creature;
    }

    [Theory]
    [InlineData(Electricity, 0)]
    [InlineData(Electricity | Magical, 0)]
    [InlineData(Fire, 9)]
    [InlineData(Cold, 9)]
    public void ImmuneElectricityZeroesOnlyElectricDamage(int mask, int expected)
    {
        var creature = WithEffect(65);
        var engine = Engine(true, 1, creature);
        engine.State.ElementMask = (byte)mask;
        engine.State.CurrentDamage = 9;

        engine.Trigger(6, creature);

        Assert.Equal(expected, engine.State.CurrentDamage);
    }

    [Theory]
    [InlineData(73, Breath, 0, 0)]
    [InlineData(73, Fire, 9, 5)]
    [InlineData(98, Cold, 0, 0)]
    [InlineData(98, Fire, 9, 5)]
    public void BreathAndColdImmunityCancelTheDamageAndThePendingEffect(byte effect, int mask, int damage, int pending)
    {
        var creature = WithEffect(effect);
        var engine = Engine(true, 1, creature);
        engine.State.ElementMask = (byte)mask;
        engine.State.CurrentDamage = 9;
        engine.State.CurrentEffectId = 5;

        engine.Trigger(6, creature);

        Assert.Equal(damage, engine.State.CurrentDamage);
        Assert.Equal(pending, engine.State.CurrentEffectId);
    }

    // effhndlr.pas:1448-1454 (EffImmuneBreath) and 1473-1484 (EffHealedByFire): the creature says so.
    [Theory]
    [InlineData(73, Breath, "is unaffected")]
    [InlineData(76, Fire | Magical, "is healed")]
    public void ImmunityAndHealingByFireAreAnnounced(byte effect, int mask, string expected)
    {
        var creature = WithEffect(effect);
        var engine = Engine(true, 1, creature);
        engine.State.ElementMask = (byte)mask;
        engine.State.CurrentDamage = 3;

        engine.Trigger(6, creature);

        Assert.Equal([expected], ((CombatCueLog)engine.Messages).Cues.Select(cue => cue.Text));
    }

    [Theory]
    [InlineData(80, 35)] // confusion
    [InlineData(92, 111)] // fear
    [InlineData(97, 52)] // hold
    [InlineData(96, 11)] // charm
    [InlineData(96, 53)] // sleep
    public void AnImmunityRefusesItsEffectAndNoOther(byte immunity, byte effect)
    {
        var creature = WithEffect(immunity);
        var engine = Engine(true, 1, creature);

        Assert.False(engine.AddEffectWithMessage(creature, effect, 5, 0, false, false, false));
        Assert.True(engine.AddEffectWithMessage(creature, 38, 5, 0, false, false, false));
    }

    [Theory]
    [InlineData(18, 30, true)]
    [InlineData(18, 31, false)]
    [InlineData(95, 90, true)]
    [InlineData(95, 91, false)]
    public void ElfAndHalfElfResistanceShrugOffCharmAndSleepOnAD100(byte effect, int roll, bool resisted)
    {
        foreach (var attack in new byte[] { 11, 53 })
        {
            var creature = WithEffect(effect);
            var engine = Engine(true, roll, creature);

            Assert.Equal(!resisted, engine.AddEffectWithMessage(creature, attack, 5, 0, false, false, false));
        }
    }

    [Theory]
    [InlineData(Cold, 4)]
    [InlineData(Electricity, 4)]
    [InlineData(Fire, 9)]
    public void ResistColdAndElectricityHalvesThoseAttacks(int mask, int expected)
    {
        var creature = WithEffect(83);
        var engine = Engine(true, 1, creature);
        engine.State.ElementMask = (byte)mask;
        engine.State.CurrentDamage = 9;

        engine.Trigger(6, creature);

        Assert.Equal(expected, engine.State.CurrentDamage);
    }

    [Theory]
    [InlineData(Cold, 40, 80)]
    [InlineData(Cold, 200, 144)] // the damage is a Byte, so 400 wraps
    [InlineData(Fire, 40, 40)]
    public void ColdVulnerabilityDoublesColdDamage(int mask, int damage, int expected)
    {
        var creature = WithEffect(75);
        var engine = Engine(true, 1, creature);
        engine.State.ElementMask = (byte)mask;
        engine.State.CurrentDamage = (byte)damage;

        engine.Trigger(6, creature);

        Assert.Equal(expected, engine.State.CurrentDamage);
    }

    [Theory]
    [InlineData(Fire | Magical, 6, 16)]
    [InlineData(Fire | Magical, 30, 20)] // up to the maximum
    [InlineData(Fire, 6, 10)] // a fire that is not magical does not heal
    public void FireDoesNothingToAFireHealedCreatureAndAMagicalFireHealsIt(int mask, int damage, int hitPoints)
    {
        var creature = WithEffect(76);
        var engine = Engine(true, 1, creature);
        engine.State.ElementMask = (byte)mask;
        engine.State.CurrentDamage = (byte)damage;

        engine.Trigger(6, creature);

        Assert.Equal(0, engine.State.CurrentDamage);
        Assert.Equal(hitPoints, creature.Character.HitPoints.Current);
    }

    [Fact]
    public void ColdDoesNotAffectAFireHealedCreature()
    {
        var creature = WithEffect(76);
        var engine = Engine(true, 1, creature);
        engine.State.ElementMask = Cold | Magical;
        engine.State.CurrentDamage = 9;

        engine.Trigger(6, creature);

        Assert.Equal(9, engine.State.CurrentDamage);
        Assert.Equal(10, creature.Character.HitPoints.Current);
    }

    [Theory]
    [InlineData(Sword, 4)]
    [InlineData(Spear, 4)]
    [InlineData(Mace, 9)]
    public void HalfDamageFromSlashingAndPiercingWeaponsOnly(byte weapon, int expected)
    {
        var target = WithEffect(93);
        var attacker = Creature(0, 10, items: Held(weapon));
        var engine = Engine(true, 1, attacker, target);
        engine.State.CurrentCreature = attacker;
        engine.State.CurrentDamage = 9;

        engine.Trigger(5, target);

        Assert.Equal(expected, engine.State.CurrentDamage);
    }

    [Fact]
    public void HalfDamageFromAWeaponClassNeedsAReadiedWeapon()
    {
        var target = WithEffect(93);
        var attacker = Creature(0, 10);
        var engine = Engine(true, 1, attacker, target);
        engine.State.CurrentCreature = attacker;
        engine.State.CurrentDamage = 9;

        engine.Trigger(5, target);

        Assert.Equal(9, engine.State.CurrentDamage);
    }

    [Theory]
    [InlineData(false, 0, Race.Human, 9, 0)] // bare hands
    [InlineData(true, 0, Race.Human, 9, 0)] // a weapon with no plus
    [InlineData(true, 1, Race.Human, 9, 9)] // a magical weapon
    [InlineData(true, 0, Race.Monster, 4, 9)] // a monster of level 4 or more
    [InlineData(true, 0, Race.Monster, 3, 0)]
    public void ANeedsMagicWeaponCreatureTakesNothingFromOrdinaryWeapons(bool armed, int plus, Race race, int level, int expected)
    {
        var target = WithEffect(103);
        var attacker = armed ? Creature(0, 10, race, (sbyte)level, Held(Sword, (sbyte)plus)) : Creature(0, 10, race, (sbyte)level);
        var engine = Engine(true, 1, attacker, target);
        engine.State.CurrentCreature = attacker;
        engine.State.CurrentDamage = 9;

        engine.Trigger(5, target);

        Assert.Equal(expected, engine.State.CurrentDamage);
    }

    [Theory]
    [InlineData(Sword, 0, 5, true)] // a missile from afar
    [InlineData(Sword, 0, 1, false)] // adjacent: not a missile
    [InlineData(Sword, 1, 5, false)] // a plus weapon
    public void ProtectionFromNormalMissilesAvoidsAPlainWeaponFromBeyondOneCell(byte weapon, int plus, int distance, bool avoided)
    {
        var target = Creature(1, 10 + distance);
        target.Character = target.Character.With(_w => { _w.Effects = [new Effect(41, 3, 0, 0)]; });
        var attacker = Creature(0, 10, items: Held(weapon, (sbyte)plus));
        var engine = Engine(true, 1, attacker, target);
        engine.State.CurrentCreature = attacker;
        engine.State.CurrentDamage = 9;
        engine.Combat.CurrentAttackRoll = 12;

        engine.Trigger(5, target);

        Assert.Equal(avoided ? 0 : 9, engine.State.CurrentDamage);
        Assert.Equal(avoided ? -1 : 12, engine.Combat.CurrentAttackRoll);
    }

    [Fact]
    public void ProtectionFromNormalMissilesJudgesTheArrowsNotTheBow()
    {
        // FindDamagingWeapon returns the ammunition a bow fires: plus-one arrows get through, plain ones do not.
        foreach (var (plus, avoided) in new[] { ((sbyte)1, false), ((sbyte)0, true) })
        {
            var target = Creature(1, 15);
            target.Character = target.Character.With(_w => { _w.Effects = [new Effect(41, 3, 0, 0)]; });
            var attacker = Creature(0, 10, items: [Held(Bow), Held(Arrows, plus)]);
            var engine = Engine(true, 1, attacker, target);
            engine.State.CurrentCreature = attacker;
            engine.State.CurrentDamage = 9;

            engine.Trigger(5, target);

            Assert.Equal(avoided ? 0 : 9, engine.State.CurrentDamage);
        }
    }

    [Fact]
    public void AMissileIsAvoidedOnlyInCombat()
    {
        var target = Creature(1, 15);
        target.Character = target.Character.With(_w => { _w.Effects = [new Effect(41, 3, 0, 0)]; });
        var attacker = Creature(0, 10, items: Held(Sword));
        var engine = Engine(false, 1, attacker, target);
        engine.State.CurrentCreature = attacker;
        engine.State.CurrentDamage = 9;

        engine.Trigger(5, target);

        Assert.Equal(9, engine.State.CurrentDamage);
    }

    [Fact]
    public void NullifyAttackOfAnotherEffectLeavesThePendingOneAlone()
    {
        var engine = Engine(true, 1, Creature(1, 10));
        engine.State.CurrentEffectId = 7;
        engine.State.CurrentDamage = 3;

        engine.NullifyAttack(8);
        Assert.Equal(7, engine.State.CurrentEffectId);
        Assert.Equal(3, engine.State.CurrentDamage);

        engine.NullifyAttack(7);
        Assert.Equal(0, engine.State.CurrentEffectId);
        Assert.Equal(0, engine.State.CurrentDamage);
    }
}
