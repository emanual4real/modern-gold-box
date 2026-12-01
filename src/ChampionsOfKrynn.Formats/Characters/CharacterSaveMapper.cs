using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class CharacterSaveMapper
{
    private readonly CharacterRecordMapper characterMapper = new();
    private readonly ItemRecordMapper itemMapper = new();

    public Character ToDomain(
        CharacterRecordDto characterRecord,
        IReadOnlyList<ItemRecordDto> itemRecords,
        IReadOnlyList<EffectRecordDto> effectRecords,
        CharacterId id,
        Func<int, Core.Items.ItemId> itemIdFactory)
    {
        ArgumentNullException.ThrowIfNull(characterRecord);
        ArgumentNullException.ThrowIfNull(itemRecords);
        ArgumentNullException.ThrowIfNull(effectRecords);
        ArgumentNullException.ThrowIfNull(itemIdFactory);

        var character = characterMapper.ToDomain(characterRecord, id);
        for (var index = 0; index < itemRecords.Count; index++)
        {
            character.AddItem(itemMapper.ToDomain(itemRecords[index], itemIdFactory(index)));
        }

        foreach (var effect in effectRecords)
        {
            character.AddEffect(new ActiveEffect(effect.Id, effect.Duration, effect.Strength, effect.OnRemove));
        }

        return character;
    }
}
