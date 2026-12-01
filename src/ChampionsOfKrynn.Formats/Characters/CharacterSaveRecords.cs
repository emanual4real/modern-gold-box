using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed record CharacterSaveRecords(
    CharacterRecordDto Character,
    IReadOnlyList<ItemRecordDto> Items,
    IReadOnlyList<EffectRecordDto> Effects);
