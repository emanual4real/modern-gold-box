namespace ChampionsOfKrynn.Core.Magic;

public sealed record CampCastResult(
    bool Succeeded,
    SpellId Spell,
    int HealingRolled = 0,
    int HealingApplied = 0,
    int EffectsRemoved = 0,
    bool TargetRestored = false,
    string? FailureReason = null)
{
    public static CampCastResult Success(
        SpellId spell,
        int healingRolled,
        int healingApplied) =>
        new(true, spell, healingRolled, healingApplied);

    public static CampCastResult Success(
        SpellId spell,
        int effectsRemoved,
        bool targetRestored = false) =>
        new(
            true,
            spell,
            EffectsRemoved: effectsRemoved,
            TargetRestored: targetRestored);

    public static CampCastResult Failure(SpellId spell, string reason) =>
        new(false, spell, FailureReason: reason);
}
