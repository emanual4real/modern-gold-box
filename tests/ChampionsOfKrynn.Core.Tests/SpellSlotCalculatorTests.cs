using Krynn.Core.Characters;
using Krynn.Core.Spells;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SpellSlotCalculatorTests
{
    private readonly SpellSlotCalculator calculator = new(
    [
        new(new(SpellKind.BlessCleric), 1, 0),
        new(new(SpellKind.Curse), 2, 0),
        new(new(KrynnSpells.ProtectionFromEvilRadiusGift), 1, 2),
        new(new(KrynnSpells.SilenceRadiusGift), 1, 2),
    ]);

    [Fact]
    public void NormalListReturnsUsedAndRemainingSlots()
    {
        var character = CreateCharacter();
        character.SpellSlots.Set(0, 1, 3);
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric));
        character.Spells.SetMemorized(1, new(SpellKind.BlessCleric), true);

        var availability = calculator.Calculate(character, 1, 0);

        Assert.Equal(2, availability.Used);
        Assert.Equal(1, availability.Remaining);
    }

    [Fact]
    public void OverfilledAllowanceNeverReturnsNegative()
    {
        var character = CreateCharacter();
        character.SpellSlots.Set(0, 1, 1);
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric));
        character.Spells.SetMemorized(1, new(SpellKind.BlessCleric), true);

        var availability = calculator.Calculate(character, 1, 0);

        Assert.Equal(0, availability.Remaining);
    }

    [Theory]
    [InlineData(4, 2, 1)]
    [InlineData(6, 0, 2)]
    [InlineData(2, 1, 0)]
    public void SpecialAllowanceUsesDeityAndSpecialSpellCount(
        sbyte deity,
        int expected,
        int usedSpecialSpells)
    {
        var character = CreateCharacter();
        character.Identity.Deity = deity;
        character.Progression.SetClassLevel((int)CharacterClass.Cleric, 1);
        if (usedSpecialSpells >= 1)
        {
            character.Spells.SetMemorized(0, new(KrynnSpells.ProtectionFromEvilRadiusGift));
        }

        if (usedSpecialSpells == 2)
        {
            character.Spells.SetMemorized(1, new(KrynnSpells.SilenceRadiusGift));
        }

        var availability = calculator.Calculate(character, 1, 2, 7);

        Assert.Equal(expected, availability.Remaining);
        Assert.Equal(7, availability.Used);
    }

    [Fact]
    public void SpecialListWithoutClericLevelsFailsExplicitly()
    {
        Assert.Throws<InvalidOperationException>(() => calculator.Calculate(CreateCharacter(), 1, 2));
    }

    [Theory]
    [InlineData(7, 0)]
    [InlineData(0, 0)]
    [InlineData(6, 4)]
    [InlineData(1, 4)]
    public void ASpellWithNoSlotRowHasNoAvailability(byte level, byte spellClass)
    {
        // types.pas:336 slots is array[0..3, 1..5]: Restoration (level 7,
        // class 0) and the class 4 spells have no row. SOURCE DEFECT:
        // camp.pas:243-250 reads past it; the port rejects them
        // (docs/archived/cok/reference/camp-notes.md).
        var character = CreateCharacter();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => calculator.Calculate(character, level, spellClass));
        Assert.Null(calculator.TryCalculate(character, level, spellClass));
    }

    [Fact]
    public void TryCalculateAnswersLikeCalculateWhenThereIsARow()
    {
        var character = CreateCharacter();
        character.SpellSlots.Set(0, 1, 3);
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric));

        Assert.Equal(
            calculator.Calculate(character, 1, 0),
            calculator.TryCalculate(character, 1, 0));
    }

    private static Character CreateCharacter()
    {
        var identity = new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Cleric, 0, 0);
        return new(identity, new(), new());
    }
}
