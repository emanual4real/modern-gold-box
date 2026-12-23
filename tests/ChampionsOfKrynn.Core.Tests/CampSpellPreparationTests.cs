using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampSpellPreparationTests
{
    private readonly CampSpellPreparation preparation = new(
    [
        new(new(SpellKind.BlessCleric), 0),
        new(new(SpellKind.Curse), 1),
        new(new(SpellKind.CureLightWounds), 2),
        new(new(SpellKind.CauseLightWounds), 3),
    ]);

    [Fact]
    public void NoPendingSpellsTakesNoPreparation()
    {
        var character = CreateCharacter();

        Assert.Equal(0, preparation.CalculateTotalMinutes(character));
        Assert.Equal(0, character.Spells.SpellPreparation);
    }

    [Fact]
    public void LevelZeroMemorizedSpellCountsAsLevelOne()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric), true);

        Assert.Equal(255, preparation.CalculateTotalMinutes(character));
        Assert.Equal(4, character.Spells.SpellPreparation);
    }

    [Fact]
    public void PendingHighLevelSpellUsesSixHourBase()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(SpellKind.CauseLightWounds), true);

        Assert.Equal(405, preparation.CalculateTotalMinutes(character));
        Assert.Equal(6, character.Spells.SpellPreparation);
    }

    [Fact]
    public void PendingScrollSpellUsesScribeAndMemorizeTotals()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(SpellKind.Curse), true);
        character.AddItem(new(
            new(2),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.CureLightWounds), true),
                new(new(SpellKind.CauseLightWounds), false),
                new(new(SpellKind.BlessCleric), false))));

        Assert.Equal(285, preparation.CalculateTotalMinutes(character));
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
            new StandardItemData(1, KnownEffectIds.Cursed.ChampionsNumber, 0x80)));

        Assert.Equal(0, preparation.CalculateTotalMinutes(character));
    }

    [Fact]
    public void MissingPendingSpellDefinitionFailsExplicitly()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(SpellKind.Spell99), true);

        Assert.Throws<InvalidOperationException>(() => preparation.CalculateTotalMinutes(character));
    }

    [Fact]
    public void PendingLevelTotalWrapsAsASourceByte()
    {
        // SOURCE DEFECT: camp.pas:56-57 declares the level totals as
        // Byte and camp.pas:73 adds to them unchecked. All 58 slots
        // at level 3 total 174 and fit; at level 5 they total 290,
        // which wraps to 34.
        var character = CreateCharacter();
        for (var slot = 0; slot < 58; slot++)
        {
            character.Spells.SetMemorized(slot, new(SpellKind.CauseLightWounds), true);
        }

        Assert.Equal(
            6 * 60 + 174 * 15,
            preparation.CalculateTotalMinutes(character));

        var wrapping = new CampSpellPreparation([new(new(SpellKind.CauseLightWounds), 5)]);

        Assert.Equal(
            6 * 60 + (58 * 5 - 256) * 15,
            wrapping.CalculateTotalMinutes(character));
    }

    [Fact]
    public void PendingSpellOnAnUnreadableItemIsNotCounted()
    {
        // camp.pas:76: only readable items (types 39 and 40,
        // magic.pas:2580-2586) are scanned for pending scribing.
        var character = CreateCharacter();
        character.AddItem(new(
            new(1),
            "Item",
            new(1),
            new ScrollData(
                new(new(SpellKind.CureLightWounds), true),
                new(new(0), false),
                new(new(0), false))));

        Assert.Equal(0, preparation.CalculateTotalMinutes(character));
        Assert.Equal(0, character.Spells.SpellPreparation);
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
