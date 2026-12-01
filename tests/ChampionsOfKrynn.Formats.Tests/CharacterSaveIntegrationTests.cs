using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class CharacterSaveIntegrationTests
{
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
