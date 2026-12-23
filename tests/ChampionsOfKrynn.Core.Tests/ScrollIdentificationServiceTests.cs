using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ScrollIdentificationServiceTests
{
    [Fact]
    public void UnidentifiedScrollRemainsUnreadableWithoutIdentificationAbility()
    {
        var character = CreateCharacter();
        var scroll = CreateScroll(0xE7);
        var service = new ScrollIdentificationService(
            Catalog(scroll.Type, 12));

        var readable = service.CanRead(character, scroll);

        Assert.False(readable);
        Assert.Equal(0xE7, scroll.UnidentifiedMask);
    }

    [Fact]
    public void ReadMagicClearsOnlyIdentificationBits()
    {
        var character = CreateCharacter();
        character.AddEffect(new(KnownEffectIds.ReadMagic, 10, 1, 0));
        var scroll = CreateScroll(0xE7);

        var readable = new ScrollIdentificationService().CanRead(
            character,
            scroll);

        Assert.True(readable);
        Assert.Equal(0xE0, scroll.UnidentifiedMask);
    }

    [Fact]
    public void CurrentClericIdentifiesSlotTwelveScroll()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        var scroll = CreateScroll(0x07);

        var readable = new ScrollIdentificationService(
            Catalog(scroll.Type, 12)).CanRead(character, scroll);

        Assert.True(readable);
        Assert.Equal(0, scroll.UnidentifiedMask);
    }

    [Fact]
    public void EarlierClericUsesLevelAboveDualClassThreshold()
    {
        var character = CreateCharacter();
        character.Progression.DualClassThreshold = 2;
        character.Progression.SetEarlierClassLevel(
            (int)CharacterClass.Cleric,
            3);
        var scroll = CreateScroll(0x07);

        var readable = new ScrollIdentificationService(
            Catalog(scroll.Type, 12)).CanRead(character, scroll);

        Assert.True(readable);
    }

    [Fact]
    public void ClericDoesNotIdentifyOtherItemSlots()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        var scroll = CreateScroll(0x07);

        var readable = new ScrollIdentificationService(
            Catalog(scroll.Type, 11)).CanRead(character, scroll);

        Assert.False(readable);
        Assert.Equal(7, scroll.UnidentifiedMask);
    }

    [Fact]
    public void ListBuilderExcludesUnidentifiedButIncludesReadMagicScroll()
    {
        var character = CreateCharacter(1);
        var first = CreateScroll(0x27, 15);
        var second = CreateScroll(0x27, 21);
        character.AddItem(first);
        character.AddItem(second);
        character.AddEffect(new(KnownEffectIds.ReadMagic, 10, 1, 0));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.AllScrolls, false);

        Assert.Equal([15, 21], selection.Spells.Select(spell => spell.ChampionsNumber));
        Assert.Equal(0x20, first.UnidentifiedMask);
        Assert.Equal(0x20, second.UnidentifiedMask);
    }

    private static Character CreateCharacter(byte robeOrder = 0) =>
        new(
            new CharacterIdentity(
                new(1),
                "Caster",
                Race.Human,
                CharacterClass.Cleric,
                0,
                0)
            {
                RobeOrder = robeOrder,
            },
            new(),
            new());

    private static Item CreateScroll(
        byte unidentifiedMask,
        byte spell = 15) =>
        new(
            new((ushort)spell),
            "Scroll",
            new(40),
            new ScrollData(
                new(SpellId.FromChampions(spell), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = unidentifiedMask,
        };

    private static BaseItemCatalog Catalog(
        ItemTypeId type,
        byte slot) =>
        new(
        [
            new(
                type,
                new(
                    slot,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0)),
        ]);
}
