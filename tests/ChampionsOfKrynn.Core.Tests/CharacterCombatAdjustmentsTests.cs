using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterCombatAdjustmentsTests
{
    [Theory]
    [InlineData(0, -4)]
    [InlineData(3, -3)]
    [InlineData(15, 0)]
    [InlineData(16, 1)]
    [InlineData(20, 3)]
    [InlineData(23, 4)]
    [InlineData(25, 5)]
    public void DexterityMissileUsesSourceTable(byte dexterity, int expected)
    {
        var character = CreateCharacter(dexterity: dexterity);
        Assert.Equal(
            expected,
            CharacterCombatAdjustments.DexterityMissile(character));
    }

    [Theory]
    [InlineData(1, -4)]
    [InlineData(4, -3)]
    [InlineData(14, 0)]
    [InlineData(15, 1)]
    [InlineData(20, 4)]
    [InlineData(23, 5)]
    [InlineData(25, 6)]
    public void DexterityArmorUsesSourceTable(byte dexterity, int expected)
    {
        var character = CreateCharacter(dexterity: dexterity);
        Assert.Equal(
            expected,
            CharacterCombatAdjustments.DexterityArmor(character));
    }

    [Theory]
    [InlineData(18, 0, 18)]
    [InlineData(18, 1, 19)]
    [InlineData(18, 51, 20)]
    [InlineData(18, 76, 21)]
    [InlineData(18, 91, 22)]
    [InlineData(18, 100, 23)]
    [InlineData(19, 0, 24)]
    [InlineData(25, 0, 30)]
    public void TranslatesExceptionalStrength(
        byte strength,
        byte exceptional,
        byte expected)
    {
        var character = CreateCharacter(strength, exceptional);
        Assert.Equal(
            expected,
            CharacterCombatAdjustments.TranslatedStrength(character));
    }

    [Theory]
    [InlineData(1, -3, -2)]
    [InlineData(6, -1, 0)]
    [InlineData(16, 0, 1)]
    [InlineData(18, 1, 2)]
    [InlineData(25, 3, 8)]
    [InlineData(30, 7, 14)]
    public void StrengthBonusesUseTranslatedScale(
        byte translated,
        int toHit,
        int damage)
    {
        var strength = translated >= 24 ? translated - 5 : translated;
        var character = CreateCharacter((byte)strength);
        character.Progression = new() { UsesStrength = true };

        Assert.Equal(
            toHit,
            CharacterCombatAdjustments.StrengthToHit(character));
        Assert.Equal(
            damage,
            CharacterCombatAdjustments.StrengthDamage(character));
    }

    [Fact]
    public void StrengthAdjustmentsAreZeroWhenDisabled()
    {
        var character = CreateCharacter(25);

        Assert.Equal(
            0,
            CharacterCombatAdjustments.StrengthToHit(character));
        Assert.Equal(
            0,
            CharacterCombatAdjustments.StrengthDamage(character));
    }

    private static Character CreateCharacter(
        byte strength = 10,
        byte exceptional = 0,
        byte dexterity = 10)
    {
        var character = new Character(
            new(
                new(1),
                "Adjusted",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Abilities[Ability.Strength] =
            new(strength, strength);
        character.Abilities[Ability.Dexterity] =
            new(dexterity, dexterity);
        character.Progression.ExceptionalStrength = exceptional;
        return character;
    }
}
