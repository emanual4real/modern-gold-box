namespace ChampionsOfKrynn.Formats.Characters;

public sealed class PartySaveConflictException(string message) : IOException(message);
