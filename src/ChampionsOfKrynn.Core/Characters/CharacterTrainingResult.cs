namespace ChampionsOfKrynn.Core.Characters;

public sealed record CharacterTrainingResult(
    CharacterTrainingResultKind Kind,
    byte TrainedClassMask,
    bool SpellSelectionRequired = false);
