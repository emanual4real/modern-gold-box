namespace ChampionsOfKrynn.Formats.Characters;

public sealed class CharacterSaveConflictException(string message) : IOException(message);
