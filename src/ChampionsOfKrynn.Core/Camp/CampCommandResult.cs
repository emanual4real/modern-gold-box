namespace ChampionsOfKrynn.Core.Camp;

public sealed record CampCommandResult(
    bool Succeeded,
    CampRequest? Request = null,
    string? Message = null);
