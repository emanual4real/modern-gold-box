namespace ChampionsOfKrynn.Formats.Characters;

public sealed record ModernPartySaveState(
    int Version,
    char Slot,
    int SelectedCharacterId,
    IReadOnlyList<PartySaveMemberReference> Members);
