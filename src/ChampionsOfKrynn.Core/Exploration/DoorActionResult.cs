namespace ChampionsOfKrynn.Core.Exploration;

public sealed record DoorActionResult(
    bool Opened,
    int? SuccessfulMemberId,
    IReadOnlyList<int> Rolls);
