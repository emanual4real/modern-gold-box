namespace ChampionsOfKrynn.Core.Exploration;

/// <param name="ClearsBashChoice">See <see cref="BashDoorResult.ClearsBashChoice"/>.</param>
public sealed record DoorActionResult(
    bool Opened,
    int? SuccessfulMemberId,
    IReadOnlyList<int> Rolls,
    bool ClearsBashChoice = false);
