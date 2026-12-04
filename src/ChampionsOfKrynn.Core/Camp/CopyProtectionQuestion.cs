namespace ChampionsOfKrynn.Core.Camp;

public sealed record CopyProtectionQuestion(
    byte WordNumber,
    byte EntryNumber,
    byte PageNumber,
    string Answer);
