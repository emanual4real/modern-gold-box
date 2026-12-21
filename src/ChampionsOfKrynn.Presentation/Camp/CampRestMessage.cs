namespace ChampionsOfKrynn.Presentation.Camp;

public sealed record CampRestMessage(
    CampRestMessageKind Kind,
    string Text,
    string? Character = null,
    bool CharacterOutOfPlay = false,
    string? Spell = null,
    ushort? Sound = null,
    bool CharacterReadyToTrain = false);
