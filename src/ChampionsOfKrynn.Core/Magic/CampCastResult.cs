namespace ChampionsOfKrynn.Core.Magic;

public sealed record CampCastResult(
    bool Succeeded,
    SpellId Spell,
    int HealingRolled = 0,
    int HealingApplied = 0,
    int EffectsRemoved = 0,
    int ItemsUnequipped = 0,
    bool TargetRestored = false,
    string? FailureReason = null,
    IReadOnlyList<SpellPresentationEvent>? PresentationEvents = null,
    bool CombatOnlyItemAccepted = false,
    bool ScrollReadFailed = false)
{
    public static CampCastResult Success(
        SpellId spell,
        int healingRolled,
        int healingApplied) =>
        new(true, spell, healingRolled, healingApplied);

    public static CampCastResult Success(
        SpellId spell,
        int effectsRemoved,
        bool targetRestored = false,
        int itemsUnequipped = 0) =>
        new(
            true,
            spell,
            EffectsRemoved: effectsRemoved,
            ItemsUnequipped: itemsUnequipped,
            TargetRestored: targetRestored);

    public static CampCastResult Failure(SpellId spell, string reason) =>
        new(false, spell, FailureReason: reason);

    public CampCastResult WithPresentationEvents(
        params SpellPresentationEvent[] events)
    {
        ArgumentNullException.ThrowIfNull(events);
        return this with
        {
            PresentationEvents =
                PresentationEvents is { Count: > 0 }
                    ? [.. events, .. PresentationEvents]
                    : events,
        };
    }
}
