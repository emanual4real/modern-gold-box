using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Console.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCharacterItemsTests
{
    [Fact]
    public void ViewItemsCanReadyAndUnreadySelectedItem()
    {
        // chargen.pas:192-193; viewchar.pas:348-369,460-520,621-631,658-665.
        var character = CreateCharacter();
        var item = AddItem(character, 3);
        var party = new Party([character]);
        using var output = new StringWriter();
        Run(party, "4\n1\ni\nr\n1\nr\n1\n\n\n9\ny\n", output, () => Catalog());

        Assert.False(item.Equipped);
        Assert.Equal(0, character.Runtime.HandsEquipped);
        Assert.Null(character.Runtime.Equipped[0]);
        Assert.Contains("Item 3 readied.", output.ToString());
        Assert.Contains("Item 3 unreadied.", output.ToString());
    }

    [Fact]
    public void ReadyingArmorShowsPartialEquipmentStatsAndUnreadyingRestoresThem()
    {
        // charhlp.pas:402-425,723-750 and viewchar.pas:270,519-525.
        var character = CreateCharacter();
        character.Progression = new() { BaseThac0 = 40, BaseArmorClass = 10, MovementBase = 12 };
        character.Progression.SetClassLevel(2, 1);
        AddItem(character, 3);
        var catalog = new BaseItemCatalog([
            new(new(3), new(2, 0, 0, 0, 0, 0, 0xB7, 0, 0, 0, 0, 0, 0, 0x08, 0)),
        ]);
        using var output = new StringWriter();
        Run(new([character]), "4\n1\ni\nr\n1\n\ni\nr\n1\n\n\n9\ny\n", output, () => catalog);

        var text = output.ToString();
        Assert.Contains("AC: 10 | THAC0: 20", text);
        Assert.Equal(2, text.Split("Equipment estimate (partial): AC 5 | THAC0 20 | Movement 12").Length - 1);
        Assert.Equal(2, text.Split("Equipment estimate (partial): AC 10 | THAC0 20 | Movement 12").Length - 1);
        Assert.Contains("Item 3 [equipped]", text);
    }

    [Fact]
    public void ReadyingWeaponShowsDecodedAdjustedThac0()
    {
        // charhlp.pas:334-366 adds weapon plus; viewchar.pas:270 displays 60 - thac0Adj.
        var character = CreateCharacter();
        character.Progression.BaseThac0 = 40;
        character.AddItem(new(new(3), "Weapon +1", new(3), new StandardItemData(0, new(0), 0)) { Plus = 1 });
        using var output = new StringWriter();
        Run(new([character]), "4\n1\ni\nr\n1\n\n\n9\ny\n", output, () => Catalog());

        Assert.Contains("THAC0 19", output.ToString());
    }

    [Fact]
    public void MissingCatalogAndCursedItemAreReported()
    {
        // viewchar.pas:621-628 refuses to unready cursed equipment.
        var character = CreateCharacter();
        var first = AddItem(character, 3);
        var cursed = AddItem(character, 4, equipped: true, cursed: true);
        using var output = new StringWriter();
        Run(new([character]), "4\n1\ni\nr\n1\nr\n2\n\n\n9\ny\n", output);

        Assert.False(first.Equipped);
        Assert.True(cursed.Equipped);
        Assert.Contains("requires an ITEMS file", output.ToString());
        Assert.Contains("It's cursed.", output.ToString());
        Assert.DoesNotContain("Equipment estimate", output.ToString());
    }

    [Fact]
    public void ImplementedSpecialEffectItemCanBeToggled()
    {
        // viewchar.pas:620-628,659-663 invokes a special-effect handler.
        var character = CreateCharacter();
        var item = AddItem(
            character,
            3,
            special: 0x80,
            effect: 24);
        using var output = new StringWriter();
        Run(new([character]), "4\n1\ni\nr\n1\nr\n1\n\n\n9\ny\n", output, () => Catalog());

        Assert.False(item.Equipped);
        Assert.Empty(character.Effects);
        Assert.Contains("Item 3 readied.", output.ToString());
        Assert.Contains("Item 3 unreadied.", output.ToString());
    }

    [Fact]
    public void SpecialItemIsReadiedEvenWhenItsRemovalHandlerIsNotPorted()
    {
        // viewchar.pas:598-602, effhndlr.pas:2118-2119: readying a kind 0
        // item adds its effect (duration 0, strength 255, onRemove True);
        // ToggleReadyItem never refuses an item for its special kind.
        var character = CreateCharacter();
        var item = AddItem(
            character,
            3,
            special: 0x80,
            effect: 13);
        using var output = new StringWriter();
        Run(
            new([character]),
            "4\n1\ni\nr\n1\n\n\n9\ny\n",
            output,
            () => Catalog());

        Assert.True(item.Equipped);
        Assert.Equal(
            new ActiveEffect(new(13), 0, 255, 1),
            Assert.Single(character.Effects));
        Assert.DoesNotContain(
            "not implemented",
            output.ToString());
    }

    [Fact]
    public void InvalidOrMissingDefinitionsLeaveItemUnchanged()
    {
        var character = CreateCharacter();
        var item = AddItem(character, 4);
        using var output = new StringWriter();
        Run(new([character]), "4\n1\ni\nr\n1\n\n\n9\ny\n", output, () => Catalog());

        Assert.False(item.Equipped);
        Assert.Contains("No base-item definition exists for item type 4", output.ToString());
    }

    [Fact]
    public void PendingThirdScrollByteUsesItsNoOpSpecialEffectHandler()
    {
        // viewchar.pas:620: the high bit of the variant's third byte triggers ToggleItemEffect.
        var character = CreateCharacter();
        var item = new Item(new(1), "Scroll", new(40), new ScrollData(
            new(new(0), false), new(new(0), false), new(new(1), true)));
        character.AddItem(item);
        using var output = new StringWriter();
        Run(new([character]), "4\n1\ni\nr\n1\n\n\n9\ny\n", output, () => Catalog());

        Assert.True(item.Equipped);
        Assert.Contains("Scroll readied.", output.ToString());
    }

    [Fact]
    public void CatalogLoadErrorIsReportedWithoutChangingItem()
    {
        var character = CreateCharacter();
        var item = AddItem(character, 3);
        using var output = new StringWriter();
        Run(new([character]), "4\n1\ni\nr\n1\n\n\n9\ny\n", output,
            () => throw new InvalidDataException("Invalid ITEMS file."));

        Assert.False(item.Equipped);
        Assert.Contains("Could not load item definitions: Invalid ITEMS file.", output.ToString());
    }

    private static Character CreateCharacter()
    {
        var character = new Character(
            new CharacterIdentity(new(1), "Fighter", Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new())
        {
            Progression = new() { BaseThac0 = 20, BaseArmorClass = 0, MovementBase = 12 },
        };
        character.Abilities[Ability.Strength] = new(10, 10);
        character.Abilities[Ability.Dexterity] = new(10, 10);
        character.Progression.SetClassLevel(2, 1);
        character.Runtime.ClassMask = 0x08;
        return character;
    }

    private static Item AddItem(
        Character character,
        byte type,
        bool equipped = false,
        bool cursed = false,
        byte special = 0,
        byte effect = 0)
    {
        var item = new Item(new(type), $"Item {type}", new(type), new StandardItemData(0, new(effect), special))
        {
            Equipped = equipped,
            Cursed = cursed,
            Quantity = 1,
        };
        character.AddItem(item);
        return item;
    }

    private static BaseItemCatalog Catalog() => new([
        new(new(3), new(0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 8, 0, 1, 0x08, 0)),
        new(new(40), new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 8, 0, 1, 0x08, 0)),
    ]);

    private static void Run(Party party, string text, TextWriter output, Func<BaseItemCatalog>? catalog = null)
    {
        using var input = new StringReader(text);
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException(), () => [], _ => throw new InvalidOperationException(), catalog)
            .Run(new(GameLoopPhase.MainMenu), party, new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                () => [], (_, _) => throw new InvalidOperationException());
    }
}
