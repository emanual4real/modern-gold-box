namespace ChampionsOfKrynn.Core.Magic;

public sealed record CampCastDecision(
    bool LoseCombatOnlySpell = false,
    bool AcceptCombatOnlyItem = false,
    bool? FireShieldHot = null);
