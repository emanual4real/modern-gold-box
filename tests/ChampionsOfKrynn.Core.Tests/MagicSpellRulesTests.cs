using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Spells;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class MagicSpellRulesTests
{
    [Fact]
    public void ItemCastingUsesLevelSixForRangeAndDuration()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        var definition = KnownSpellDefinitions.All.Single(
            spell => spell.Id == new SpellId(SpellKind.Enlarge));

        var range = MagicSpellRules.CalculateSpellRange(
            character,
            definition,
            castByItem: true);
        var duration = MagicSpellRules.CalculateSpellDuration(
            character,
            definition,
            usedItem: true);

        Assert.Equal(12, range);
        Assert.Equal(60, duration);
    }

    [Fact]
    public void SpellKnownMatchesEveryMemorizedSlotAndCastClassTwoDomain()
    {
        for (var slot = 0; slot < 58; slot++)
        {
            for (var spellId = 1; spellId <= 107; spellId++)
            {
                var character = CreateCharacter();
                character.Spells.SetMemorized(
                    slot,
                    SpellId.FromChampions((byte)spellId),
                    pending: slot % 2 == 0);
                var definition = KnownSpellDefinitions.All[
                    spellId - 1];
                Assert.Equal(
                    slot >= 1 && definition.CastClass == 2,
                    MagicSpellRules.SpellKnown(
                        character,
                        SpellId.FromChampions((byte)spellId)));
            }
        }
    }

    [Theory]
    [InlineData(101, true)]
    [InlineData(102, true)]
    [InlineData(1, false)]
    public void SpellKnownOnlyMatchesCastClassTwoIncludingTheLastSlot(
        byte spellId,
        bool expected)
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(
            57,
            SpellId.FromChampions(spellId),
            pending: false);

        Assert.Equal(
            expected,
            MagicSpellRules.SpellKnown(
                character,
                SpellId.FromChampions(spellId)));
    }

    [Fact]
    public void PendingBitIsIgnoredBySpellKnown()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(
            57,
            new(KrynnSpells.SilenceRadiusGift),
            pending: true);

        Assert.True(
            MagicSpellRules.SpellKnown(
                character,
                new(KrynnSpells.SilenceRadiusGift)));
    }

    // DKK magic.pas:532-561 (MG-4): a Paladin above level 8 casts cleric spells; a Ranger above 8 casts mage spells with no Mage level.
    [Theory]
    [InlineData((int)CharacterClass.Paladin, 9, SpellKind.BlessCleric, true)]
    [InlineData((int)CharacterClass.Paladin, 8, SpellKind.BlessCleric, false)]
    [InlineData((int)CharacterClass.Ranger, 9, SpellKind.BurningHands, true)]
    [InlineData((int)CharacterClass.Ranger, 8, SpellKind.BurningHands, false)]
    public void PaladinsAndRangersCastAsInDkk(int characterClass, sbyte level, SpellKind spell, bool expected)
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] = new(12, 12);
        character.Abilities[Ability.Intelligence] = new(12, 12);
        character.Progression.SetClassLevel(characterClass, level);

        Assert.Equal(expected, MagicSpellRules.ClassCanCastSpell(character, new(spell), inCombat: false));
    }

    [Theory]
    [InlineData(0, 9, 1, true)]
    [InlineData(0, 8, 1, false)]
    [InlineData(2, 9, 1, true)]
    [InlineData(1, 9, 8, true)]
    [InlineData(1, 9, 7, false)]
    [InlineData(3, 9, 1, true)]
    [InlineData(3, 9, 0, false)]
    [InlineData(4, 20, 0, false)]
    public void ClassCanCastMatchesDkkCastClasses(
        byte castClass,
        byte wisdom,
        sbyte classLevel,
        bool expected)
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] =
            new(wisdom, wisdom);
        character.Identity.SetCharacterType(0);
        if (castClass is 0 or 2)
        {
            character.Progression.SetClassLevel(0, classLevel);
        }
        else if (castClass == 1)
        {
            character.Progression.SetClassLevel(4, classLevel);
        }
        else if (castClass == 3)
        {
            character.Progression.SetClassLevel((int)CharacterClass.Mage, classLevel);
            character.Abilities[Ability.Intelligence] =
                new(wisdom, wisdom);
        }

        var spellId = castClass switch
        {
            0 or 2 => new SpellId(SpellKind.BlessCleric),
            1 => new SpellId(SpellKind.DetectMagicDruid),
            3 => new SpellId(SpellKind.BurningHands),
            _ => new SpellId(SpellKind.AnimateDead),
        };

        Assert.Equal(
            expected,
            MagicSpellRules.ClassCanCastSpell(
                character,
                spellId,
                inCombat: false));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    public void HumanMageCombatEligibilityUsesUnarmoredSlot(
        bool noArmor,
        bool inCombat,
        bool expected)
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel(5, 1);
        if (!noArmor)
        {
            character.Runtime.SetEquipped(
                2,
                new(
                    new(1),
                    "Armor",
                    new(1),
                    new StandardItemData(0, 0, 0)));
        }

        Assert.Equal(
            expected,
            MagicSpellRules.ClassCanCastSpell(
                character,
                new(SpellKind.BurningHands),
                inCombat));
    }

    [Fact]
    public void SpellRangeUsesSourceRangeBasePerLevelAndAreaRules()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(5, 3);
        var spell = new SpellDefinition(
            new(SpellKind.BlessCleric),
            1,
            3,
            RangeBase: 1,
            RangePerLevel: 2,
            Area: 4);

        Assert.Equal(
            7,
            SpellRangeForSpell(
                character,
                spell));
    }

    [Fact]
    public void SpellDurationUsesBasePlusPerLevelCasterLevel()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(5, 3);
        var spell = new SpellDefinition(
            new(SpellKind.BlessCleric),
            1,
            3,
            DurationBase: 2,
            DurationPerLevel: 5);

        Assert.Equal(
            17,
            SpellDurationForSpell(
                character,
                spell));
    }

    [Theory]
    [InlineData(4, 0, 255, 1)]
    [InlineData(15, 4, 6, 18)]
    [InlineData(12, 2, 0, 6)]
    public void RangeUsesPascalByteArithmetic(
        byte spellId,
        byte perLevel,
        byte rangeBase,
        byte expected)
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(5, 3);
        var definition = new SpellDefinition(
            SpellId.FromChampions(spellId),
            1,
            3,
            RangeBase: rangeBase,
            RangePerLevel: perLevel,
            Area: 4);

        var result = MagicSpellRules.CalculateSpellRange(
            character,
            definition);

        Assert.Equal(expected,
            result == 255 ? (byte)255 : result);
    }

    [Theory]
    [InlineData(40, 1, 10)]
    [InlineData(57, 5, 20)]
    [InlineData(59, 1, 50)]
    [InlineData(67, 0, 1440)]
    [InlineData(26, 0, 3780)]
    public void SourceSpecialDurationCases(
        byte spellId,
        int rollValue,
        int expected)
    {
        var character = CreateCharacter();
        var definition = KnownSpellDefinitions.All.First(
            candidate => candidate.Id == SpellId.FromChampions(spellId));
        var random = new SequenceRandom(rollValue);

        var result = new[] { 40, 57, 59, 63 }
            .Contains(spellId)
            ? MagicSpellRules.CalculateSpellDuration(
                character,
                definition,
                random,
                inCombat: true)
            : MagicSpellRules.CalculateSpellDuration(
                character,
                definition);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(false, 1, 110)]
    [InlineData(true, 1, 20)]
    public void Spell63DurationUsesSourceCombatAndOutsideCombatDice(
        bool inCombat,
        int rollValue,
        int expected)
    {
        var character = CreateCharacter();
        var definition = KnownSpellDefinitions.All.First(
            candidate => candidate.Id == new SpellId(SpellKind.ReflectSpellItem));

        var result = MagicSpellRules.CalculateSpellDuration(
            character,
            definition,
            new SequenceRandom(rollValue),
            inCombat);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void EveryCatalogRangeAndDurationDomainMatchesTheSourceFormula()
    {
        for (var spellIndex = 0;
             spellIndex < KnownSpellDefinitions.All.Count;
             spellIndex++)
        {
            var spell = KnownSpellDefinitions.All[spellIndex];
            for (var mageLevel = 0; mageLevel <= 12; mageLevel++)
            {
                var character = CreateCharacter();
                character.Progression.SetClassLevel(5, (sbyte)mageLevel);
                var casterLevel = CasterLevelRules.Calculate(
                    character,
                    spell);

                var expectedRange = spell.RangeBase == 255
                    ? (byte)1
                    : unchecked((byte)(
                        spell.RangeBase +
                        spell.RangePerLevel * casterLevel));
                if (expectedRange == 0 && spell.Area != 0)
                    expectedRange = 1;

                Assert.Equal(
                    expectedRange,
                    MagicSpellRules.CalculateSpellRange(
                        character,
                        spell));

                if (spell.Id.ChampionsNumber is 40 or 57 or 59 or 61 or 63)
                {
                    Assert.Throws<ArgumentException>(
                        () => MagicSpellRules.CalculateSpellDuration(
                            character,
                            spell));
                    continue;
                }

                var expectedDuration = spell.Id.ChampionsNumber switch
                {
                    26 => 3780,
                    67 => 1440,
                    _ => checked((ushort)(
                        spell.DurationBase +
                        spell.DurationPerLevel * casterLevel)),
                };
                Assert.Equal(
                    expectedDuration,
                    MagicSpellRules.CalculateSpellDuration(
                        character,
                        spell));

                var itemRange = unchecked((byte)(
                    spell.RangePerLevel * 6 +
                    spell.RangeBase));
                if (itemRange == 255)
                    itemRange = 1;
                else if (itemRange == 0 && spell.Area != 0)
                    itemRange = 1;
                Assert.Equal(
                    itemRange,
                    MagicSpellRules.CalculateSpellRange(
                        character,
                        spell,
                        castByItem: true));
            }
        }
    }

    [Fact]
    public void RandomDurationSpellIdsUseTheSameSourceRulesAsDefinitions()
    {
        var character = CreateCharacter();
        foreach (var spellId in new byte[] { 26, 40, 57, 59, 61, 63, 67 })
        {
            var id = SpellId.FromChampions(spellId);
            var definition = KnownSpellDefinitions.All.First(
                definition => definition.Id == id);
            var byId = MagicSpellRules.CalculateSpellDuration(
                character,
                id,
                new SequenceRandom(2),
                inCombat: true);
            var byDefinition = MagicSpellRules.CalculateSpellDuration(
                character,
                definition,
                new SequenceRandom(2),
                inCombat: true);

            Assert.Equal(byDefinition, byId);
        }
    }

    [Fact]
    public void UnknownSpellDurationFailsExplicitly()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => MagicSpellRules.CalculateSpellDuration(
                CreateCharacter(),
                new SpellId((SpellKind)255),
                new SequenceRandom(1)));
    }

    [Fact]
    public void CatalogRangeAndDurationMatchSourceRows()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(5, 3);

        Assert.Equal(
            18,
            MagicSpellRules.CalculateSpellRange(
                character,
                KnownSpellDefinitions.All.First(definition => definition.Id == new SpellId(SpellKind.MagicMissile))));
        Assert.Equal(
            6,
            MagicSpellRules.CalculateSpellRange(
                character,
                new SpellId(SpellKind.Enlarge)));
        Assert.Equal(
            1,
            MagicSpellRules.CalculateSpellRange(
                character,
                new SpellId(SpellKind.CauseLightWounds)));
        Assert.Equal(
            30,
            MagicSpellRules.CalculateSpellRange(
                character,
                new SpellId(SpellKind.MagicMissile),
                castByItem: true));
        Assert.Equal(
            240,
            MagicSpellRules.CalculateSpellDuration(
                character,
                KnownSpellDefinitions.All.First(definition => definition.Id == new SpellId(SpellKind.CharmPersonMage))));
        Assert.Equal(
            3780,
            MagicSpellRules.CalculateSpellDuration(
                character,
                new SpellId(SpellKind.SlowPoison)));
    }

    private static int SpellRangeForSpell(
        Character character,
        SpellDefinition spell) =>
        // A local source-shaped catalog row; production lookup remains
        // routed through KnownSpellDefinitions until all 107 rows are ported.
        MagicSpellRules.CalculateSpellRange(
            character,
            spell);

    private static int SpellDurationForSpell(
        Character character,
        SpellDefinition spell) =>
        MagicSpellRules.CalculateSpellDuration(
            character,
            spell);

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Caster",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private sealed class SequenceRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
