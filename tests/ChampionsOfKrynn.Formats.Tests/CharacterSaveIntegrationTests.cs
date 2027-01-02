using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class CharacterSaveIntegrationTests
{
    [Fact]
    public void StrengthItemSurvivesRecordRoundTripAndUnready()
    {
        // fxengine.pas:815-816,830-832,927-932; saveload.pas:398-407.
        var character = new Character(
            new(new(1), "Synthetic", Race.Human, CharacterClass.Fighter, 0, 0), new(), new());
        character.Abilities[Ability.Strength] = new(18, 18);
        character.Progression.BaseExceptionalStrength = 35;
        character.Progression.ExceptionalStrength = 35;
        character.Runtime.ClassMask = 0x08;
        var item = new Item(new(1), "Test item", new(3), new StandardItemData(0, 0, 0x83));
        character.AddItem(item);
        var command = new EquipmentCommand(new([
            new(new(3), new(0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x08, 0)),
        ]));
        Assert.True(command.Toggle(character, item).Succeeded);

        var mapper = new CharacterSaveMapper();
        var records = mapper.ToRecords(character);
        var characterCodec = new CharacterRecordCodec();
        var itemCodec = new ItemCollectionCodec();
        var effectCodec = new EffectCollectionCodec();
        var restored = mapper.ToDomain(
            characterCodec.Read(characterCodec.Write(records.Character)),
            itemCodec.Read(itemCodec.Write(records.Items)),
            effectCodec.Read(effectCodec.Write(records.Effects)),
            new(1),
            index => new(index + 1));

        Assert.Equal(18, restored.Abilities[Ability.Strength].Current);
        Assert.Equal(100, restored.Progression.ExceptionalStrength);
        Assert.Equal(35, restored.Progression.BaseExceptionalStrength);
        Assert.True(command.Toggle(restored, Assert.Single(restored.Inventory)).Succeeded);
        Assert.Equal(18, restored.Abilities[Ability.Strength].Current);
        Assert.Equal(35, restored.Progression.ExceptionalStrength);
    }

    [Fact]
    public void GrantedItemEffectSurvivesRecordRoundTripAndUnready()
    {
        // viewchar.pas:621-628,658-665; effhndlr.pas:2111-2119;
        // saveload.pas:398-407 persists inventory and effects separately.
        var character = new Character(
            new(new(1), "Synthetic", Race.Human, CharacterClass.Fighter, 0, 0), new(), new());
        character.Runtime.ClassMask = 0x08;
        var item = new Item(new(1), "Test item", new(3), new StandardItemData(0, 24, 0x80));
        character.AddItem(item);
        var command = new EquipmentCommand(new([
            new(new(3), new(0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x08, 0)),
        ]));
        Assert.True(command.Toggle(character, item).Succeeded);
        var mapper = new CharacterSaveMapper();
        var records = mapper.ToRecords(character);
        var characterCodec = new CharacterRecordCodec();
        var itemCodec = new ItemCollectionCodec();
        var effectCodec = new EffectCollectionCodec();
        var restored = mapper.ToDomain(
            characterCodec.Read(characterCodec.Write(records.Character)),
            itemCodec.Read(itemCodec.Write(records.Items)),
            effectCodec.Read(effectCodec.Write(records.Effects)),
            new(1),
            index => new(index + 1));

        var restoredItem = Assert.Single(restored.Inventory);
        Assert.True(restoredItem.Equipped);
        Assert.Equal(new ActiveEffect(new(EffectKind.Effect24), 0, 255, 1), Assert.Single(restored.Effects));
        Assert.True(command.Toggle(restored, restoredItem).Succeeded);
        Assert.False(restoredItem.Equipped);
        Assert.Empty(restored.Effects);
    }

    [Fact]
    public void LoadsCharacterItemsAndEffectsIntoOneAggregate()
    {
        var characterBytes = CreateCharacterRecord();
        var itemBytes = CreateItemRecord();
        var effectBytes = CreateEffectRecord();
        var characterRecord = new CharacterRecordCodec().Read(characterBytes);
        var itemRecords = new ItemCollectionCodec().Read(itemBytes);
        var effectRecords = new EffectCollectionCodec().Read(effectBytes);

        var character = new CharacterSaveMapper().ToDomain(
            characterRecord,
            itemRecords,
            effectRecords,
            new(11),
            index => new(100 + index));

        Assert.Equal(11, character.Identity.Id.Value);
        Assert.Single(character.Inventory);
        Assert.Equal(100, character.Inventory[0].Id.Value);
        Assert.Single(character.Effects);
        Assert.Equal(KnownEffectIds.PoisonDamage, character.Effects[0].Id);
        Assert.Equal(12, character.Effects[0].Duration);
    }

    private static byte[] CreateCharacterRecord()
    {
        var bytes = new byte[CharacterRecordCodec.SerializedLength];
        PascalString15.Create("Save test").WriteTo(bytes);
        bytes[90] = 6;
        bytes[91] = 2;
        bytes[392] = 0;
        bytes[98] = 20;
        bytes[407] = 20;
        return bytes;
    }

    private static byte[] CreateItemRecord()
    {
        var bytes = new byte[ItemRecordCodec.SerializedLength];
        PascalString40.Create("Synthetic item").WriteTo(bytes);
        bytes[46] = 67;
        bytes[57] = 1;
        return bytes;
    }

    private static byte[] CreateEffectRecord()
    {
        var bytes = new byte[EffectRecordCodec.SerializedLength];
        bytes[0] = 15;
        bytes[1] = 12;
        bytes[2] = 0;
        bytes[3] = 4;
        return bytes;
    }
}
