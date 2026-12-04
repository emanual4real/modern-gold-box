using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class MagicSpellRulesTests
{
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
                    new((byte)spellId),
                    pending: slot % 2 == 0);
                var definition = KnownSpellDefinitions.All[
                    spellId - 1];
                Assert.Equal(
                    slot <= 56 && definition.CastClass == 2,
                    MagicSpellRules.SpellKnown(
                        character,
                        new((byte)spellId)));
            }
        }
    }

    [Theory]
    [InlineData(101, true)]
    [InlineData(102, true)]
    [InlineData(1, false)]
    public void SpellKnownOnlyMatchesCastClassTwoInFirst57Slots(
        byte spellId,
        bool expected)
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(
            56,
            new(spellId),
            pending: false);

        Assert.Equal(
            expected,
            MagicSpellRules.SpellKnown(
                character,
                new(spellId)));
    }

    [Fact]
    public void PendingSpellIsNotKnownForSpellKnown()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(
            56,
            new(2),
            pending: true);

        Assert.False(
            MagicSpellRules.SpellKnown(
                character,
                new(2)));
    }

    [Theory]
    [InlineData(0, 9, 1, true)]
    [InlineData(0, 8, 1, false)]
    [InlineData(2, 9, 1, true)]
    [InlineData(1, 9, 7, true)]
    [InlineData(1, 9, 6, false)]
    [InlineData(3, 9, 0, true)]
    [InlineData(4, 20, 0, false)]
    public void ClassCanCastMatchesSourceCastClasses(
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
            character.Abilities[Ability.Intelligence] =
                new(wisdom, wisdom);
        }

        var spellId = castClass switch
        {
            0 or 2 => new SpellId(1),
            1 => new SpellId(77),
            3 => new SpellId(9),
            _ => new SpellId(36),
        };

        Assert.Equal(
            expected,
            MagicSpellRules.ClassCanCastSpell(
                character,
                spellId));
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
                    new StandardItemData(0, new(0), 0)));
        }

        Assert.Equal(
            expected,
            MagicSpellRules.ClassCanCastSpell(
                character,
                new(9),
                inCombat));
    }

    [Fact]
    public void SpellRangeUsesSourceRangeBasePerLevelAndAreaRules()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(5, 3);
        var spell = new SpellDefinition(
            new(1),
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
            new(1),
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

    [Fact]
    public void CatalogRangeAndDurationMatchSourceRows()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(5, 3);

        Assert.Equal(
            18,
            MagicSpellRules.CalculateSpellRange(
                character,
                KnownSpellDefinitions.All.First(definition => definition.Id == new SpellId(15))));
        Assert.Equal(
            6,
            MagicSpellRules.CalculateSpellRange(
                character,
                new SpellId(12)));
        Assert.Equal(
            1,
            MagicSpellRules.CalculateSpellRange(
                character,
                new SpellId(4)));
        Assert.Equal(
            30,
            MagicSpellRules.CalculateSpellRange(
                character,
                new SpellId(15),
                castByItem: true));
        Assert.Equal(
            240,
            MagicSpellRules.CalculateSpellDuration(
                character,
                KnownSpellDefinitions.All.First(definition => definition.Id == new SpellId(10))));
        Assert.Equal(
            3780,
            MagicSpellRules.CalculateSpellDuration(
                character,
                new SpellId(26)));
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
}
