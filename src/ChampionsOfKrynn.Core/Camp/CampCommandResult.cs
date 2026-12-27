namespace ChampionsOfKrynn.Core.Camp;

public sealed record CampCommandResult(
    bool Succeeded,
    bool RequiresQuitConfirmation = false,
    CampRequest? Request = null,
    string? Message = null);
