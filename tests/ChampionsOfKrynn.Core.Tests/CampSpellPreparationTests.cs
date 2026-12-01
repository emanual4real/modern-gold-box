using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampSpellPreparationTests
{
    private readonly CampSpellPreparation preparation = new(
    [
        new(new(1), 0),
        new(new(2), 1),
        new(new(3), 2),
        new(new(4), 3),
    ]);

    [Fact]
    public void NoPendingSpellsTakesNoPreparation()
    {
        var character = CreateCharacter();

        Assert.Equal(0, preparation.CalculateMinutes(character));
        Assert.Equal(0, character.Spells.SpellPreparation);
    }

    [Fact]
    public void LevelZeroMemorizedSpellCountsAsLevelOne()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(1), true);

        Assert.Equal(255, preparation.CalculateMinutes(character));
        Assert.Equal(4, character.Spells.SpellPreparation);
    }

    [Fact]
    public void PendingHighLevelSpellUsesSixHourBase()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(4), true);

        Assert.Equal(405, preparation.CalculateMinutes(character));
        Assert.Equal(6, character.Spells.SpellPreparation);
    }

    [Fact]
    public void PendingScrollSpellUsesScribeAndMemorizeTotals()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(2), true);
        character.AddItem(new(
            new(2),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(3), true),
                new(new(4), false),
                new(new(1), false))));

        Assert.Equal(285, preparation.CalculateMinutes(character));
        Assert.Equal(4, character.Spells.SpellPreparation);
    }

    [Fact]
    public void NormalItemVariantIsIgnored()
    {
        var character = CreateCharacter();
        character.AddItem(new(
            new(1),
            "Item",
            new(1),
            new StandardItemData(1, KnownEffectIds.Cursed, 0x80)));

        Assert.Equal(0, preparation.CalculateMinutes(character));
    }

    [Fact]
    public void MissingPendingSpellDefinitionFailsExplicitly()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(99), true);

        Assert.Throws<InvalidOperationException>(() => preparation.CalculateMinutes(character));
    }

    private static Character CreateCharacter()
    {
        var identity = new CharacterIdentity(
            new(1),
            "Test character",
            Race.Human,
            CharacterClass.Fighter,
            0,
            0);
        return new(identity, new(), new());
    }
}
