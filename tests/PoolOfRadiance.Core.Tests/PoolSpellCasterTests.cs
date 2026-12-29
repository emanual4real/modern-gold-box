using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Magic;
using Xunit;
using static PoolOfRadiance.Core.Tests.PoolEffectEngineTests;

namespace PoolOfRadiance.Core.Tests;

/// <summary>The spells (OVL22.PAS) and their rows of the spell table (DS:31FA).</summary>
public sealed class PoolSpellCasterTests
{
    private sealed class Casting
    {
        public Casting(params int[] rolls)
        {
            Caster = Fight.Add(name: "CASTER");
            Effects = new(Fight, new Rolls(rolls)) { Messages = Fight };
            Spells = new(Effects, Fight) { InDungeon = true };
        }

        public Fight Fight { get; } = new() { Level = 5 };

        public PoolCreature Caster { get; }

        public PoolEffectEngine Effects { get; }

        public PoolSpellCaster Spells { get; }

        public PoolCreature Friend(string name = "FRIEND", byte hitPoints = 30) => Fight.Add(name: name, hitPoints: hitPoints);

        public PoolCreature Foe(string name = "FOE", byte hitPoints = 30) => Fight.Add(CombatSide.Enemy, name, hitPoints);

        public void Cast(byte number, params PoolCreature[] targets)
        {
            Effects.State.CurrentCreature = Caster;
            Spells.CastSpell(
                PoolSpellCaster.Spell(number), true, true,
                () =>
                {
                    Effects.State.SpellTargets.Clear();
                    Effects.State.SpellTargets.AddRange(targets);
                    return true;
                },
                () => false, () => { }, () => false);
        }
    }

    private static PoolEffect? Effect(PoolCreature creature, byte number) =>
        PoolEffectEngine.Affect(creature, number) is { } node ? new(node.Duration, node.Strength) : null;

    private sealed record PoolEffect(ushort Duration, byte Data);

    private static void Give(PoolCreature creature, byte number, byte data = 0) =>
        creature.Member.Effects.Add(new Effect(PoolEffectTables.Id(number), 10, data, 0));

    // The spells that only leave their row's effect: its number, the duration at level 5 and the words.
    [Theory]
    [InlineData(5, 0x05, 10, "is affected")]
    [InlineData(6, 0x08, 15, "is protected")]
    [InlineData(8, 0x0A, 50, "is cold-resistant")]
    [InlineData(19, 0x11, 25, "is shielded")]
    [InlineData(24, 0x14, 50, "is fire resistant")]
    [InlineData(25, 0x15, 10, "is silenced")]
    [InlineData(33, 0x1D, 5, "is weakened")]
    [InlineData(38, 0x21, 0, "is blind")]
    [InlineData(45, 0x25, 5, "is blinking")]
    public void ASpellLeavesItsEffect(byte spell, byte effect, int duration, string words)
    {
        var casting = new Casting();
        var target = casting.Friend();

        casting.Cast(spell, target);

        Assert.Equal((ushort)duration, Effect(target, effect)?.Duration);
        Assert.Contains(words, casting.Fight.Log);
        Assert.Contains("Casts a Spell", casting.Fight.Log);
    }

    // CastBless: the caster's side, but not one with an enemy beside it; CastCurse: the other side.
    [Fact]
    public void BlessAndCursePickASide()
    {
        var casting = new Casting();
        var friend = casting.Friend();
        var beset = casting.Friend("BESET");
        var foe = casting.Foe();

        casting.Cast(1, friend, beset, foe);
        casting.Cast(2, friend, foe);

        Assert.NotNull(Effect(friend, 0x01));
        Assert.Null(Effect(beset, 0x01));
        Assert.Null(Effect(foe, 0x01));
        Assert.Null(Effect(friend, 0x02));
        Assert.NotNull(Effect(foe, 0x02));
    }

    // CastCureLightWounds: 1d8, which mummy rot refuses.
    [Theory]
    [InlineData(false, 15, "is partially healed")]
    [InlineData(true, 10, null)]
    public void CureLightWoundsHeals(bool rot, int after, string? words)
    {
        var casting = new Casting(5);
        var target = casting.Friend();
        target.Member.CurrentHitPoints = 10;
        if (rot)
        {
            Give(target, 0x32);
        }

        casting.Cast(3, target);

        Assert.Equal((byte)after, target.Member.CurrentHitPoints);
        Assert.Equal(words is not null, casting.Fight.Log.Contains(words ?? "is partially healed"));
    }

    // CastMagicMissile: (level + 1) div 2 missiles of 1d4 + 1 (user, 2026-12-29).
    [Theory]
    [InlineData(1, 27)]
    [InlineData(2, 27)]
    [InlineData(5, 21)]
    public void MagicMissileFiresOneForEachTwoLevels(byte level, int after)
    {
        var casting = new Casting(2, 2, 2);
        casting.Fight.Level = level;
        var target = casting.Foe();

        casting.Cast(15, target);

        Assert.Equal((byte)after, target.Member.CurrentHitPoints);
    }

    // CastHoldPerson: -2 for a cleric's one target and -3 for a magic-user's, -1 for two, none for more.
    [Theory]
    [InlineData(23, 1, -2)]
    [InlineData(49, 1, -3)]
    [InlineData(23, 2, -1)]
    [InlineData(49, 3, 0)]
    public void HoldPersonShiftsTheSaveByTheNumberOfTargets(byte spell, int count, int bonus)
    {
        var casting = new Casting();
        var targets = Enumerable.Range(0, count).Select(_ => casting.Foe()).ToArray();

        casting.Cast(spell, targets);

        Assert.Contains($"save {PoolSpellTable.Row(spell).SaveKind} {bonus}", casting.Fight.Log);
        Assert.All(targets, target => Assert.NotNull(Effect(target, 0x34)));
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, 2, false)]
    [InlineData(4, 1, false)]
    public void HoldPersonAndCharmTakeOnlyPeople(byte creatureType, byte size, bool taken)
    {
        var casting = new Casting();
        var target = casting.Foe();
        (target.Member.CreatureType, target.Member.CombatSize) = (creatureType, size);

        casting.Cast(23, target);
        casting.Cast(10, target);

        Assert.Equal(taken, Effect(target, 0x34) is not null);
        Assert.Equal(taken, Effect(target, 0x0B) is not null);
    }

    // CastSleep: a 4d4 pool; level 5 costs 10 for a monster and 20 for another, the undead are not slept.
    [Fact]
    public void SleepSpendsItsPool()
    {
        var casting = new Casting(4, 4, 3, 3);
        var monster = casting.Foe();
        (monster.Member.Race, monster.Member.HighestLevel) = (Race.Monster, 5);
        var man = casting.Foe("MAN");
        man.Member.HighestLevel = 5;
        var undead = casting.Foe("BONES");
        undead.Member.Status = CreatureStatus.Animated;
        var rat = casting.Foe("RAT");
        rat.Member.HighestLevel = 2;

        casting.Cast(21, monster, man, undead, rat);

        Assert.NotNull(Effect(monster, 0x35));
        Assert.Null(Effect(man, 0x35));
        Assert.Null(Effect(undead, 0x35));
        Assert.NotNull(Effect(rat, 0x35));
    }

    // CastStrength: a die by class, and above 18 a fighter takes ten percentile a point; the effect keeps the old.
    [Theory]
    [InlineData(CharacterClass.MagicUser, 16, 18, 0)]
    [InlineData(CharacterClass.Cleric, 12, 16, 0)]
    [InlineData(CharacterClass.Fighter, 17, 18, 30)]
    public void StrengthRollsByClass(CharacterClass which, byte strength, int after, int percent)
    {
        var casting = new Casting(4);
        var target = casting.Friend();
        target.Member.ClassLevels[(int)which] = 3;
        target.Member.Abilities[(int)Ability.Strength] = strength;

        casting.Cast(35, target);

        Assert.Equal((byte)after, target.Member.Score(Ability.Strength));
        Assert.Equal((byte)percent, target.Member.ExceptionalStrength);
        Assert.Equal(PoolStrength.Encode(strength, 0), Effect(target, 0x26)?.Data);
    }

    // CastEnlarge: 18, with a percentile by the caster's level; Reduce takes it away again after a failed save.
    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 51)]
    [InlineData(6, 100)]
    public void EnlargeGivesAPercentileByLevelAndReduceEndsIt(byte level, int percent)
    {
        var casting = new Casting();
        casting.Fight.Level = level;
        var target = casting.Friend();

        casting.Cast(12, target);
        Assert.Equal((byte)18, target.Member.Score(Ability.Strength));
        Assert.Equal((byte)percent, target.Member.ExceptionalStrength);

        casting.Cast(13, target);
        Assert.Equal((byte)12, target.Member.Score(Ability.Strength));
        Assert.Null(Effect(target, 0x0C));
    }

    // CastFriends: 2d4 charisma, to 25, which the effect's end takes back.
    [Fact]
    public void FriendsRaisesCharisma()
    {
        var casting = new Casting(3, 2);

        casting.Cast(14, casting.Caster);

        Assert.Equal((byte)17, casting.Caster.Member.Score(Ability.Charisma));
        Assert.Equal((byte)12, Effect(casting.Caster, 0x0E)?.Data);
    }

    // CastSnakeCharm: snakes while their hit points stay within the caster's.
    [Fact]
    public void SnakeCharmTakesAsManyHitPointsAsTheCasterHas()
    {
        var casting = new Casting();
        casting.Caster.Member.CurrentHitPoints = 20;
        var snakes = new[] { casting.Foe(hitPoints: 12), casting.Foe(hitPoints: 12), casting.Foe(hitPoints: 8) };
        Array.ForEach(snakes, snake => snake.Member.CreatureType = 0x0E);
        var other = casting.Foe(hitPoints: 1);

        casting.Cast(27);

        Assert.Equal([true, false, true], snakes.Select(snake => Effect(snake, 0x33) is not null));
        Assert.Null(Effect(other, 0x33));
    }

    // CureDiseaseAffects: $22 alone, $2B with $2C and $1F, $32 with $39.
    [Fact]
    public void CureDiseaseEndsEveryDisease()
    {
        var casting = new Casting();
        var target = casting.Friend();
        byte[] diseases = [0x22, 0x2B, 0x2C, 0x1F, 0x32, 0x39];
        Array.ForEach(diseases, number => Give(target, number));

        casting.Cast(39, target);

        Assert.All(diseases, number => Assert.Null(Effect(target, number)));
    }

    // CastDispelMagic: 50 percent and 5 for each level above the effect's, less 2 for each below; every target (user, 2026-12-29).
    [Theory]
    [InlineData(2, 65, true)]
    [InlineData(2, 66, false)]
    [InlineData(9, 42, true)]
    [InlineData(9, 43, false)]
    public void DispelMagicRollsByTheEffectsLevel(byte effectLevel, int roll, bool gone)
    {
        var casting = new Casting(roll, roll);
        var first = casting.Friend();
        var second = casting.Friend();
        Give(first, 0x01, effectLevel);
        Give(second, 0x01, effectLevel);

        casting.Cast(41, first, second);

        Assert.Equal(gone, Effect(first, 0x01) is null);
        Assert.Equal(gone, Effect(second, 0x01) is null);
    }

    // CastRemoveCurse: the Bestow Curse first, or else one cursed item.
    [Fact]
    public void RemoveCurseLiftsTheSpellBeforeAnItem()
    {
        var casting = new Casting();
        var target = casting.Friend();
        Give(target, 0x24);
        var item = new Item("", 1, [0, 0, 0], 0, 0, true, 0, true, 0, 1, 0, 0, 0, 0, null);
        target.Member.Items.Add(item);

        casting.Cast(43, target);
        Assert.Null(Effect(target, 0x24));
        Assert.True(item.Cursed);

        casting.Cast(43, target);
        Assert.False(item.Cursed);
    }

    // CastRestoration: the hit points of one drained level and the level, with the experience for it.
    [Fact]
    public void RestorationGivesADrainedLevelBack()
    {
        var casting = new Casting();
        var target = casting.Friend();
        var member = target.Member;
        member.Classes = ClassCombination.Fighter;
        member.ClassLevels[(int)CharacterClass.Fighter] = 2;
        member.Abilities[(int)Ability.Strength] = 16;
        (member.DrainedLevels, member.LostHitPoints) = (2, 16);
        (member.MaximumHitPoints, member.CurrentHitPoints, member.RolledHitPoints) = (20, 20, 20);

        casting.Cast(56, target);

        Assert.Equal((byte)3, member.Level(CharacterClass.Fighter));
        Assert.Equal((byte)28, member.MaximumHitPoints);
        Assert.Equal((byte)1, member.DrainedLevels);
        Assert.Equal((byte)8, member.LostHitPoints);
        Assert.Equal(4001, member.Experience);
    }

    // CastAnimateDead: a dead character, not a monster kind, rises for the caster's side with its spells gone.
    [Fact]
    public void AnimateDeadRaisesTheDead()
    {
        var casting = new Casting();
        var body = casting.Foe(hitPoints: 9);
        (body.Member.Status, body.Member.CurrentHitPoints) = (CreatureStatus.Dead, 0);
        var beast = casting.Foe("BEAST");
        (beast.Member.Status, beast.Member.CreatureType) = (CreatureStatus.Dead, 2);

        casting.Cast(36);

        Assert.Equal(CreatureStatus.Animated, body.Member.Status);
        Assert.Equal(CombatSide.Player, body.Side);
        Assert.Equal((byte)9, body.Member.CurrentHitPoints);
        Assert.Equal((byte)4, body.Member.CreatureType);
        Assert.Equal((byte)21, Effect(body, 0x20)?.Data);
        Assert.Equal(CreatureStatus.Dead, beast.Member.Status);
    }

    // CastHaste: up to the caster's level of its own side; a slowed one only loses Slow.
    [Fact]
    public void HasteTakesItsSideUpToTheLevel()
    {
        var casting = new Casting();
        casting.Fight.Level = 2;
        var slowed = casting.Friend();
        Give(slowed, 0x2A);
        var quick = casting.Friend();
        var third = casting.Friend();

        casting.Cast(48, slowed, quick, third);

        Assert.Null(Effect(slowed, 0x2A));
        Assert.Null(Effect(slowed, 0x27));
        Assert.NotNull(Effect(quick, 0x27));
        Assert.Null(Effect(third, 0x27));
    }

    // SpellAffectDuration: the dice of the spells that roll theirs.
    [Theory]
    [InlineData(40, 30)]
    [InlineData(61, 15)]
    public void SomeDurationsAreRolled(byte spell, int duration)
    {
        var casting = new Casting(3, 3, 3, 3, 3);
        var target = casting.Foe();

        casting.Cast(spell, target);

        Assert.Equal((ushort)duration, Effect(target, PoolSpellTable.Row(spell).Effect)?.Duration ?? 0);
    }

    // The same for the spells of the other rows, the monsters' among them ($3D and $39 roll 5d4, $3F 2d10 tens).
    [Theory]
    [InlineData(7, 0x09, 15, "is protected")]
    [InlineData(11, 0x05, 10, "is affected")]
    [InlineData(16, 0x08, 10, "is protected")]
    [InlineData(17, 0x09, 10, "is protected")]
    [InlineData(18, 0x10, 10, "is affected")]
    [InlineData(22, 0x13, 30, "is affected")]
    [InlineData(29, 0x18, 25, "is affected")]
    [InlineData(30, 0x19, 0, "is invisible")]
    [InlineData(32, 0x1C, 10, "is duplicated")]
    [InlineData(42, 0x31, 5, "is praying")]
    [InlineData(44, 0x24, 50, "has been cursed!")]
    [InlineData(50, 0x19, 0, "is invisible")]
    [InlineData(52, 0x2D, 10, "is protected")]
    [InlineData(53, 0x2E, 10, "is protected")]
    [InlineData(54, 0x29, 50, "is protected")]
    [InlineData(57, 0x27, 5, "is Speedy")]
    [InlineData(61, 0x34, 5, "is paralyzed")]
    [InlineData(63, 0x47, 20, "is invisible")]
    [InlineData(67, 0x04, 1440, "is Reading")]
    public void TheOtherSpellsLeaveTheirEffects(byte spell, byte effect, int duration, string words)
    {
        var casting = new Casting();
        var target = casting.Friend();

        casting.Cast(spell, target);

        Assert.Equal((ushort)duration, Effect(target, effect)?.Duration);
        Assert.Contains(words, casting.Fight.Log);
    }

    // CastPrayer: the data is the caster's level, and 16 for the monsters' side.
    [Fact]
    public void PrayerKeepsTheCastersSide()
    {
        var casting = new Casting();
        casting.Caster.Side = CombatSide.Enemy;
        var target = casting.Friend();

        casting.Cast(42, target);

        Assert.Equal((byte)21, Effect(target, 0x31)?.Data);
    }

    // The spells of damage, the dice rolling ones: CastCauseLightWounds (1d8), CastBurningHands (the level),
    // CastShockingGrasp (1d8 and the level), CastFireball (the level in d6; $40, a monster's, 1d3 * 2 + 1 of them) and
    // CastMonsterMagicDamage (2d4 + 2).
    [Theory]
    [InlineData(4, 29)]
    [InlineData(9, 25)]
    [InlineData(20, 24)]
    [InlineData(47, 25)]
    [InlineData(64, 27)]
    [InlineData(65, 26)]
    public void SpellsOfDamage(byte spell, byte left)
    {
        var casting = new Casting();
        var target = casting.Foe();

        casting.Cast(spell, target);

        Assert.Equal(left, target.Member.CurrentHitPoints);
    }

    // A touch spell needs a roll to hit.
    [Theory]
    [InlineData(4)]
    [InlineData(20)]
    public void AMissedTouchDoesNothing(byte spell)
    {
        var casting = new Casting();
        casting.Fight.Hit = false;
        var target = casting.Foe();

        casting.Cast(spell, target);

        Assert.Equal(30, target.Member.CurrentHitPoints);
    }

    // CastMonsterHealWounds (2d4 + 2) and CastMonsterHeal (1d4 + 8).
    [Theory]
    [InlineData(62, 14)]
    [InlineData(58, 19)]
    public void TheMonstersHeal(byte spell, byte after)
    {
        var casting = new Casting();
        var target = casting.Friend();
        target.Member.CurrentHitPoints = 10;

        casting.Cast(spell, target);

        Assert.Equal(after, target.Member.CurrentHitPoints);
        Assert.Contains("is Healed", casting.Fight.Log);
    }

    // CastSlowPoison: the poisoned stand at 1 hit point, with $0F running for 10.
    [Fact]
    public void SlowPoisonStandsThePoisonedUp()
    {
        var casting = new Casting();
        var target = casting.Friend();
        target.Member.CurrentHitPoints = 0;
        Give(target, 0x37);

        casting.Cast(26, target);

        Assert.Equal(1, target.Member.CurrentHitPoints);
        Assert.Equal((ushort)10, Effect(target, 0x0F)?.Duration);
    }

    // CastSpiritualHammer: the effect, whose handler gives the hammer at once.
    [Fact]
    public void SpiritualHammerGivesAnItem()
    {
        var casting = new Casting();
        var target = casting.Friend();

        casting.Cast(28, target);

        Assert.NotNull(Effect(target, 0x17));
        Assert.Contains("Gains an item", casting.Fight.Log);
    }

    // CastCureBlindness.
    [Fact]
    public void CureBlindnessRestoresSight()
    {
        var casting = new Casting();
        var target = casting.Friend();
        Give(target, 0x21);

        casting.Cast(37, target);

        Assert.Null(Effect(target, 0x21));
        Assert.Contains("can see", casting.Fight.Log);
    }

    // CastKnock and CastMonsterNoEffect: no effect in the row, so ApplySpellToTargets says nothing of them.
    [Theory]
    [InlineData(31)]
    [InlineData(66)]
    public void SomeSpellsLeaveNothing(byte spell)
    {
        var casting = new Casting();
        var target = casting.Friend();

        casting.Cast(spell, target);

        Assert.DoesNotContain("Knock-Knock", casting.Fight.Log);
        Assert.Empty(target.Member.Effects);
    }

    // CastSlow: the other side; a hasted creature only loses its haste.
    [Fact]
    public void SlowTakesTheOtherSideAndUndoesHaste()
    {
        var casting = new Casting();
        var friend = casting.Friend();
        var slowed = casting.Foe();
        var hasted = casting.Foe();
        Give(hasted, 0x27);

        casting.Cast(55, friend, slowed, hasted);

        Assert.NotNull(Effect(slowed, 0x2A));
        Assert.Null(Effect(friend, 0x2A));
        Assert.Null(Effect(hasted, 0x2A));
        Assert.Null(Effect(hasted, 0x27));
    }

    // CastMonsterStrength: 21, with the old strength kept by $26.
    [Fact]
    public void TheMonstersStrengthIsTwentyOne()
    {
        var casting = new Casting();
        var target = casting.Friend();

        casting.Cast(59, target);

        Assert.Equal(21, target.Member.Abilities[(int)Ability.Strength]);
        Assert.NotNull(Effect(target, 0x26));
    }

    // SpellHandlers[46] is CastDispelMagic too: 50 percent at the caster's own level.
    [Fact]
    public void TheSecondDispelMagicEndsEffects()
    {
        var casting = new Casting(1);
        var target = casting.Foe();
        Give(target, 0x01, data: 5);

        casting.Cast(46, target);

        Assert.Null(Effect(target, 0x01));
    }
}
