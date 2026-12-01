namespace ChampionsOfKrynn.Core.Magic;

public sealed record CampScribeResult(bool Succeeded, string? FailureReason = null)
{
    public static CampScribeResult Success() => new(true);
    public static CampScribeResult Failure(string reason) => new(false, reason);
}
