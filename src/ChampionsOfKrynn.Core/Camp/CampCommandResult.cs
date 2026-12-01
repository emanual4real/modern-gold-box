namespace ChampionsOfKrynn.Core.Camp;

public sealed record CampCommandResult(
    bool Succeeded,
    bool RequiresCopyProtectionChallenge = false,
    bool RequiresQuitConfirmation = false,
    CampRequest? Request = null,
    string? Message = null);
