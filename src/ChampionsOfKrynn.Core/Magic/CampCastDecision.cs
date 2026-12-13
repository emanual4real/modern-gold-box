namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// The player's answers for one camp cast.
/// </summary>
/// <param name="ScrollReadChecked">
/// The caller already made the scroll-reading class/thief check
/// (viewchar.pas:796-804 makes it before CastSpell), so the cast does
/// not roll it again.
/// </param>
public sealed record CampCastDecision(
    bool LoseCombatOnlySpell = false,
    bool AcceptCombatOnlyItem = false,
    bool? FireShieldHot = null,
    bool ScrollReadChecked = false);
