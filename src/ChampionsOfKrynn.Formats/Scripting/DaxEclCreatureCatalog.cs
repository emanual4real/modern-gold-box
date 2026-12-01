using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class DaxEclCreatureCatalog : IEclCreatureCatalog
{
    private readonly DaxArchiveCodec archiveCodec = new();
    private readonly CharacterRecordCodec characterCodec = new();
    private readonly MonsterItemCollectionCodec itemCodec = new();
    private readonly EffectCollectionCodec effectCodec = new();
    private readonly CharacterSaveMapper mapper = new();
    private readonly DaxArchive characters;
    private readonly DaxArchive? specialEffects;
    private readonly DaxArchive? items;
    private readonly Func<byte, int, CharacterId> characterIdFactory;
    private readonly Func<byte, int, int, ItemId> itemIdFactory;

    public DaxEclCreatureCatalog(
        ReadOnlyMemory<byte> characterArchive,
        ReadOnlyMemory<byte> specialEffectArchive,
        ReadOnlyMemory<byte> itemArchive,
        Func<byte, int, CharacterId>? characterIdFactory = null,
        Func<byte, int, int, ItemId>? itemIdFactory = null)
    {
        characters = archiveCodec.Read(characterArchive.Span);
        specialEffects = specialEffectArchive.IsEmpty
            ? null
            : archiveCodec.Read(specialEffectArchive.Span);
        items = itemArchive.IsEmpty
            ? null
            : archiveCodec.Read(itemArchive.Span);
        this.characterIdFactory = characterIdFactory ??
            ((_, encounterIndex) => new(1_000 + encounterIndex));
        this.itemIdFactory = itemIdFactory ??
            ((_, encounterIndex, itemIndex) =>
                new(10_000 + encounterIndex * 1_000 + itemIndex));
    }

    public Character Create(byte creatureId, int encounterIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(encounterIndex);
        var characterEntry = archiveCodec.GetEntry(
            characters,
            creatureId);
        if (characterEntry.Data.Length != CharacterRecordCodec.SerializedLength)
        {
            throw new InvalidDataException(
                $"Monster character entry {creatureId} must be exactly {CharacterRecordCodec.SerializedLength} bytes; found {characterEntry.Data.Length}.");
        }

        var itemRecords = items is null
            ? []
            : archiveCodec.TryGetEntry(items, creatureId) is { } itemEntry
                ? itemCodec.Read(itemEntry.Data)
                : [];
        var effectRecords = specialEffects is null
            ? []
            : archiveCodec.TryGetEntry(
                specialEffects,
                creatureId) is { } effectEntry
                ? effectCodec.Read(effectEntry.Data)
                : [];
        return mapper.ToDomain(
            characterCodec.Read(characterEntry.Data),
            itemRecords,
            effectRecords,
            characterIdFactory(creatureId, encounterIndex),
            itemIndex => itemIdFactory(
                creatureId,
                encounterIndex,
                itemIndex));
    }

}
