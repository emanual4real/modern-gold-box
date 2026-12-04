using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class LevelUpSpellServiceTests
{
    [Fact]
    public void OrderOneOffersOnlyTheLevelOneTableNotYetKnown()
    {
        var character = CreateMage(1);
        character.Spells.SetKnown(new(11), true);
        character.Spells.SetKnown(new(15), true);
        character.SpellSlots.Set(3, 1, 1);

        var available = new LevelUpSpellService()
            .GetAvailableSpells(character);

        Assert.Equal(
            [10, 14, 16, 18, 19, 21],
            available.Select(spell => (int)spell.Value));
    }

    [Fact]
    public void OrderTwoOffersOnlyTheLevelTwoTableForAvailableSlots()
    {
        var character = CreateMage(2);
        character.Spells.SetKnown(new(29), true);
        character.SpellSlots.Set(3, 1, 0);
        character.SpellSlots.Set(3, 2, 1);

        var available = new LevelUpSpellService()
            .GetAvailableSpells(character);

        Assert.Equal(
            [30, 31, 32, 34, 35],
            available.Select(spell => (int)spell.Value));
    }

    [Fact]
    public void LearnsOnlyAnAvailableSpell()
    {
        var character = CreateMage(1);
        character.SpellSlots.Set(3, 1, 1);
        var service = new LevelUpSpellService();

        service.Learn(character, new(15));

        Assert.True(character.Spells.Known[14]);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => service.Learn(character, new(47)));
    }

    private static Character CreateMage(byte robeOrder)
    {
        var character = new Character(
            new(
                new(1),
                "Mage",
                Race.Human,
                CharacterClass.Mage,
                0,
                0)
            {
                RobeOrder = robeOrder,
            },
            new(),
            new());
        character.Progression.SetClassLevel(5, 1);
        return character;
    }
}
