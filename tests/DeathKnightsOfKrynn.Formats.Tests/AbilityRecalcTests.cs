using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;
using ModernGoldBox.Core.Combat;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from fxengine.pas (DKK): StrengthModifier 768-773, StrengthEffectToStrength 782-791, AdjustForNewStrength
// 793-805, RecalcAbility 805-1002 with StrClamp and StatBonus; RemoveEffect 237-270; effect ids from includes/c_effect.pas.
public sealed class AbilityRecalcTests
{
    private static RoundCreature Creature(int ability, byte baseValue, sbyte[]? levels = null, byte exceptionalBase = 0,
        Item[]? items = null, Effect[]? effects = null)
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        var abilities = creature.Character.Abilities.ToArray();
        abilities[ability] = new AbilityScore(baseValue, 3);
        creature.Character = creature.Character.With(_w => {
            _w.Abilities = abilities;
            _w.BaseExceptionalStrength = exceptionalBase;
            _w.ExceptionalStrength = 1;
            _w.Items = items ?? [];
            _w.Effects = effects ?? [];
            _w.Progression = creature.Character.Progression.With(_w => { _w.ClassLevels = levels ?? [0, 0, 5, 0, 0, 0, 0, 0]; });
            _w.HitPoints = new HitPoints(20, 20, 20, 0, 0);
         });
        return creature;
    }

    private static Item Special(byte special, byte effect = 0, bool equipped = true) =>
        ResistanceEffectTests.Held(1).With(_w => { _w.Special = special; _w.Effect = effect; _w.Equipped = equipped; });

    [Theory]
    [InlineData(18, 0, 1)]
    [InlineData(18, 75, 76)]
    [InlineData(18, 100, 101)]
    [InlineData(17, 0, 117)]
    [InlineData(22, 50, 122)]
    public void StrengthIsEncodedForAnEffect(int strength, int exceptional, int encoded)
    {
        Assert.Equal(encoded, StrengthRules.ToEffectStrength((byte)strength, (byte)exceptional));
    }

    [Theory]
    [InlineData(1, 18, 0)]
    [InlineData(101, 18, 100)]
    [InlineData(117, 17, 0)]
    [InlineData(0x80 | 117, 17, 0)] // bit 7 is ignored
    public void AnEffectStrengthIsDecoded(int effect, int strength, int exceptional)
    {
        Assert.Equal(((byte)strength, (byte)exceptional), StrengthRules.FromEffectStrength((byte)effect));
    }

    [Fact]
    public void AdjustForNewStrengthOnlyAcceptsAHigherStrength()
    {
        var character = Creature(0, 16, exceptionalBase: 0).Character;
        Assert.Equal((byte?)119, StrengthEffects.AdjustForNewStrength(character, 19, 0));
        Assert.Null(StrengthEffects.AdjustForNewStrength(character, 16, 0));
        var eighteen = Creature(0, 18, exceptionalBase: 50).Character;
        Assert.Equal((byte?)81, StrengthEffects.AdjustForNewStrength(eighteen, 18, 80));
        Assert.Null(StrengthEffects.AdjustForNewStrength(eighteen, 18, 50));
    }

    private static void Recalc(RoundCreature creature, int ability) =>
        ResistanceEffectTests.Engine(false, 1, creature).RecalcAbility(creature, ability);

    [Fact]
    public void AStrengthItemOfCode3GivesEighteenWithExceptional100()
    {
        var creature = Creature(0, 12, items: [Special(0x80 | 3)]);

        Recalc(creature, 0);

        Assert.Equal(18, creature.Character.Abilities[0].Current);
        Assert.Equal(100, creature.Character.ExceptionalStrength);
    }

    [Theory]
    [InlineData(0, 18, 100)]
    [InlineData(1, 19, 0)]
    [InlineData(6, 24, 0)]
    public void AGiantStrengthPotionStyleItemGivesItsStrength(int kind, int strength, int exceptional)
    {
        var creature = Creature(0, 12, items: [Special(0x80 | 5, (byte)kind)]);

        Recalc(creature, 0);

        Assert.Equal((strength, exceptional), ((int)creature.Character.Abilities[0].Current, (int)creature.Character.ExceptionalStrength));
    }

    [Fact]
    public void AnUnequippedItemChangesNothing()
    {
        var creature = Creature(0, 12, items: [Special(0x80 | 3, equipped: false)]);

        Recalc(creature, 0);

        Assert.Equal(12, creature.Character.Abilities[0].Current);
        Assert.Equal(0, creature.Character.ExceptionalStrength);
    }

    [Fact]
    public void ACursedStrengthOverrideSetsStrengthTo3()
    {
        var creature = Creature(0, 15, items: [Special(0x80 | 13)]);

        Recalc(creature, 0);

        Assert.Equal(3, creature.Character.Abilities[0].Current);
        Assert.Equal(0, creature.Character.ExceptionalStrength);
    }

    [Fact]
    public void AStrengthEffectAddsToTheBaseAndFightersGainExceptionalStrength()
    {
        // effect strength 103 is Strength 3 on top of base 17: 20 is over 18, so a fighter gets exceptional 1 + 2 * 10 = 21.
        var creature = Creature(0, 17, effects: [new Effect(38, 10, 103, 0)]);

        Recalc(creature, 0);

        Assert.Equal(18, creature.Character.Abilities[0].Current);
        Assert.Equal(21, creature.Character.ExceptionalStrength);
    }

    [Fact]
    public void ANonFighterStrengthEffectStopsAtEighteen()
    {
        var creature = Creature(0, 17, levels: [0, 0, 0, 0, 0, 5, 0, 0], effects: [new Effect(38, 10, 103, 0)]);

        Recalc(creature, 0);

        Assert.Equal(18, creature.Character.Abilities[0].Current);
        Assert.Equal(0, creature.Character.ExceptionalStrength);
    }

    [Fact]
    public void EnlargeGivesItsStrengthWhenHigher()
    {
        var creature = Creature(0, 12, effects: [new Effect(12, 10, 101, 0)]); // 18/100

        Recalc(creature, 0);

        Assert.Equal((18, 100), ((int)creature.Character.Abilities[0].Current, (int)creature.Character.ExceptionalStrength));
    }

    [Fact]
    public void RemovingEnlargeWorksStrengthOutAgain()
    {
        var creature = Creature(0, 12, effects: [new Effect(12, 10, 101, 0)]);
        var engine = ResistanceEffectTests.Engine(false, 1, creature);
        engine.RecalcAbility(creature, 0);

        engine.RemoveEffect(creature, 12);

        Assert.Equal(12, creature.Character.Abilities[0].Current);
        Assert.Equal(0, creature.Character.ExceptionalStrength);
    }

    [Fact]
    public void DexterityBootsAddByHowLowItIs()
    {
        Assert.Equal(9, Dexterity(5, 0x80 | 2)); // base 0..6: +4
        Assert.Equal(10, Dexterity(8, 0x80 | 2)); // 7..13: +2
        Assert.Equal(17, Dexterity(16, 0x80 | 2)); // above: +1
        Assert.Equal(13, Dexterity(15, 0x80 | 10)); // -2
    }

    private static int Dexterity(byte baseValue, int special)
    {
        var creature = Creature(3, baseValue, items: [Special((byte)special)]);
        Recalc(creature, 3);
        return creature.Character.Abilities[3].Current;
    }

    [Fact]
    public void AnItemThatRaisesAnAbilityByOneNeedsABaseBelowEighteen()
    {
        var charisma = Creature(5, 12, items: [Special(0x80 | 8, 5)]);
        Recalc(charisma, 5);
        Assert.Equal(13, charisma.Character.Abilities[5].Current);
        var full = Creature(5, 18, items: [Special(0x80 | 8, 5)]);
        Recalc(full, 5);
        Assert.Equal(18, full.Character.Abilities[5].Current);
    }

    [Fact]
    public void IntelligenceAndWisdomAreNeverStored()
    {
        // SOURCE DEFECT recorded in AbilityRecalculator: fxengine.pas:1000-1001 store nothing for them.
        var wisdom = Creature(2, 12, items: [Special(0x80 | 8, 2)]);
        Recalc(wisdom, 2);
        Assert.Equal(3, wisdom.Character.Abilities[2].Current);
        var intelligence = Creature(1, 12, items: [Special(0x80 | 12)]);
        Recalc(intelligence, 1);
        Assert.Equal(3, intelligence.Character.Abilities[1].Current);
    }

    [Fact]
    public void CharismaTakesFriendsAndACursedItem()
    {
        var friends = Creature(5, 10, effects: [new Effect(14, 10, 4, 0)]);
        Recalc(friends, 5);
        Assert.Equal(14, friends.Character.Abilities[5].Current);
        var cursed = Creature(5, 10, items: [Special(0x80 | 6)]);
        Recalc(cursed, 5);
        Assert.Equal(9, cursed.Character.Abilities[5].Current);
    }

    [Fact]
    public void RemovingFriendsWorksCharismaOutAgain()
    {
        var creature = Creature(5, 10, effects: [new Effect(14, 10, 4, 0)]);
        var engine = ResistanceEffectTests.Engine(false, 1, creature);

        engine.RemoveEffect(creature, 14);

        Assert.Equal(10, creature.Character.Abilities[5].Current);
    }

    [Fact]
    public void ConstitutionGivesAFighterHitPointsFromItsBase()
    {
        // Fighter 5, Constitution 17: StatBonus gives (17 - 14) * 5 = 15, over one class; base 20 -> 35, and the current rises by 15.
        var creature = Creature(4, 17);

        Recalc(creature, 4);

        Assert.Equal((35, 35), ((int)creature.Character.HitPoints.Maximum, (int)creature.Character.HitPoints.Current));
        Assert.Equal(17, creature.Character.Abilities[4].Current);
    }

    [Fact]
    public void ALowerConstitutionLowersTheHitPointsButNotBelowZero()
    {
        var creature = Creature(4, 10);
        creature.Character = creature.Character.With(_w => { _w.HitPoints = new HitPoints(3, 30, 20, 0, 0); });

        Recalc(creature, 4);

        Assert.Equal(20, creature.Character.HitPoints.Maximum);
        Assert.Equal(0, creature.Character.HitPoints.Current); // 3 is not above the loss of 10
    }

    [Fact]
    public void ConstitutionTwentyBringsRegenerationAndLessTakesItAway()
    {
        var creature = Creature(4, 20);
        var engine = ResistanceEffectTests.Engine(false, 1, creature);

        engine.RecalcAbility(creature, 4);
        engine.RecalcAbility(creature, 4);

        var regeneration = Assert.Single(creature.Character.Effects);
        Assert.Equal((62, 60, 255, 1), ((int)regeneration.Id, (int)regeneration.Duration, (int)regeneration.Strength, (int)regeneration.OnRemove));

        creature.Character = creature.Character.With(_w => { _w.Abilities = [.. creature.Character.Abilities.Select((a, i) => i == 4 ? a.With(_w => { _w.Base = 12; }) : a)]; });
        engine.State.EffectLock = 1; // else the handler, run on removal, puts the effect back (fxengine.pas:259, effhndlr.pas:1192)
        engine.RecalcAbility(creature, 4);

        Assert.Empty(creature.Character.Effects);
    }

    [Fact]
    public void ACreatureWithNoClassLevelsGetsNoConstitutionBonus()
    {
        var creature = Creature(4, 18, levels: new sbyte[8]);

        Recalc(creature, 4);

        Assert.Equal(20, creature.Character.HitPoints.Maximum);
    }
}
