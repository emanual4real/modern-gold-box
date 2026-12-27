using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ClassCastingRulesTests
{
    [Theory]
    [InlineData(0, 0, 0, 1, 0)]
    [InlineData(0, 5, 0, 1, 1)]
    [InlineData(2, 0, 0, 1, 2)]
    [InlineData(4, 0, 0, 1, 6)]
    [InlineData(5, 0, 1, 1, 7)]
    [InlineData(5, 0, 2, 1, 8)]
    [InlineData(6, 0, 0, 1, 9)]
    [InlineData(7, 0, 0, 1, 3)]
    [InlineData(7, 0, 0, 2, 4)]
    [InlineData(7, 0, 0, 3, 5)]
    public void MapsClassSuborders(
        int classCode,
        sbyte deity,
        byte robeOrder,
        byte knightOrder,
        byte expected)
    {
        var character = CreateCharacter();
        var identity = new CharacterIdentity(
            new(1),
            "Caster",
            Race.Human,
            CharacterClass.Fighter,
            0,
            0)
        {
            Deity = deity,
            RobeOrder = robeOrder,
            KnightOrder = knightOrder,
        };

        Assert.Equal(
            expected,
            ClassSuborderRules.GetIndex(
                new Character(identity, new(), new()),
                classCode));
    }

    [Fact]
    public void RejectsUndefinedSuborders()
    {
        var character = CreateCharacter();
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ClassSuborderRules.GetIndex(character, 1));
        Assert.Throws<InvalidOperationException>(
            () => ClassSuborderRules.GetIndex(character, 7));
    }

    [Theory]
    // User override 2026-12-23: the knight level is not reduced by 8 (DKK charhlp.pas:1464-1480; CoK charhlp.pas:1471-1481
    // gave 5 here).
    [InlineData(0, 5, 9, 9)]
    [InlineData(2, 5, 9, 9)]
    [InlineData(1, 0, 0, 0)]
    [InlineData(4, 0, 0, 12)]
    public void CalculatesCasterClassLevel(
        byte castClass,
        sbyte clericLevel,
        sbyte knightLevel,
        int expected)
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(0, clericLevel);
        character.Progression.SetClassLevel(7, knightLevel);
        if (castClass is 1 or 4)
        {
            character.Progression.SetClassLevel(5, 1);
        }

        Assert.Equal(
            expected,
            CasterLevelRules.Calculate(
                character,
                new(new(SpellKind.BlessCleric), 1, castClass)));
    }

    [Fact]
    public void MageRobeAndItemOverridesApplyExactly()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(5, 6);
        var identity = character.Identity;
        character = new(
            new(
                identity.Id,
                identity.Name,
                identity.Race,
                identity.CharacterClass,
                identity.Gender,
                identity.Alignment)
            {
                RobeOrder = 1,
            },
            character.Abilities,
            character.Spells);
        character.Progression.SetClassLevel(5, 6);
        var spell = new SpellDefinition(new(SpellKind.BlessCleric), 1, 3);
        var moon = new InMemoryKrynnWorld { MoonPhase = 2 };

        Assert.Equal(
            7,
            CasterLevelRules.Calculate(character, spell, moon));
        Assert.Equal(
            6,
            CasterLevelRules.Calculate(
                character,
                spell,
                moon,
                usedItem: true));
    }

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
