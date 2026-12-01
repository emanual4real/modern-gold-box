namespace ChampionsOfKrynn.Core.Magic;

public sealed record CampMemorizeResult(bool Succeeded, string? FailureReason = null)
{
    public static CampMemorizeResult Success() => new(true);
    public static CampMemorizeResult Failure(string reason) => new(false, reason);
}
