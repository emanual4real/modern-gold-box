namespace Krynn.Core.Characters;

/// <summary>
/// The menu both Krynn games show when a script adds a non-player character to a full party: the player may dismiss one to make room.
/// </summary>
// DECIDED (user, 2026-12-31): CoK eclvm.pas:EclAddNpc (1649-1665) with saveload.pas:585, and DKK eclvm.pas:1300-1316 with saveload.pas:640,
// add no one, say nothing and give the current character the newcomer's NPC morale, so a player's character becomes an NPC. The port says
// the party is full and offers to dismiss an NPC; declining changes nothing.
public static class FullPartyOffer
{
    /// <summary>The message when there is an NPC to dismiss.</summary>
    public const string DismissPrompt = "Your party is full. Dismiss whom?";

    /// <summary>The message when every member is the player's own.</summary>
    public const string NoRoomPrompt = "Your party is full.";

    public static string Prompt(IReadOnlyList<string> npcNames) => npcNames.Count == 0 ? NoRoomPrompt : DismissPrompt;

    /// <summary>
    /// The rows: the refusal first, where the highlight starts, so that Enter or Escape at once dismisses no one; then the NPCs in party
    /// order. Choice n above 0 names the nth of <paramref name="npcNames"/>.
    /// </summary>
    public static IReadOnlyList<string> Options(IReadOnlyList<string> npcNames) =>
        npcNames.Count == 0 ? ["Continue"] : ["No one", .. npcNames];
}
