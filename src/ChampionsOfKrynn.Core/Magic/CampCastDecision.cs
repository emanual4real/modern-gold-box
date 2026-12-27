namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// The player's answers for one camp cast.
/// </summary>
/// <param name="ScrollReadChecked">
/// The caller already made the scroll-reading class/thief check
/// (viewchar.pas:796-804 makes it before CastSpell), so the cast does
/// not roll it again.
/// </param>
/// <param name="AnnounceCast">
/// CastSpell's ai argument (magic.pas:907, 943-944): when false, a
/// memorized spell's "casts" message is not printed. The camp Cast menu
/// passes 1 (camp.pas:299); the loot menu's Detect passes 0
/// (postcbt.pas:494). A miscast message is printed either way (lines
/// 935-941).
/// </param>
/// <param name="CampMenuChecked">
/// The caller is not the camp Cast menu and makes its own checks, so the
/// cast skips the camp menu's: NoncombatCastMenu's CanDoSpellActivity(1)
/// (camp.pas:293) and SpellMenu's ClassCanCastSpell filter
/// (magic.pas:733-743). CastSpell itself (magic.pas:907-990) checks
/// neither. The loot menu's Detect (postcbt.pas:470-480, 494) checks only
/// that the current character is in play with a detect spell memorized.
/// </param>
/// <param name="AbortFireShield">
/// Fire Shield's flame question was answered with Abort spell? Yes (magic.pas:2182-2203): the spell was already removed before its
/// handler ran (magic.pas:966-968), so it is lost and has no effect.
/// </param>
/// <param name="MiscastChecked">
/// The caller already rolled the miscast (<see cref="CampCastCommand.RollsMiscast"/>) before the target was picked.
/// </param>
public sealed record CampCastDecision(
    bool LoseCombatOnlySpell = false,
    bool AcceptCombatOnlyItem = false,
    bool? FireShieldHot = null,
    bool ScrollReadChecked = false,
    bool AnnounceCast = true,
    bool CampMenuChecked = false,
    bool AbortFireShield = false,
    bool MiscastChecked = false);
