using ModernGoldBox.Scripting;

namespace DeathKnightsOfKrynn.Formats.Scripting;

public sealed record SoundEvent(byte Cue) : ScriptEvent;

/// <summary>
/// COMBAT with monsters loaded (eclvm.pas:EclCombat, lines 955-1001): the host
/// plays the fight. Nothing does yet, so the machine counts every monster as
/// defeated.
/// </summary>
public sealed record CombatEvent(
    IReadOnlyList<DeathKnightsOfKrynn.Core.Characters.DeathKnightsCharacter> Monsters,
    DeathKnightsOfKrynn.Core.Combat.CombatState? Start = null,
    FightSession? Fight = null)
    : ScriptEvent;

/// <summary>COMBAT with no monsters and the vault's flag set: the vault's menu (Vault.PoolVault).</summary>
public sealed record VaultEvent : ScriptEvent;

/// <summary>COMBAT with no monsters and the shop's flag set: the shop's menu (Shop.ShopMainMenu).</summary>
/// <param name="Stock">GDVars.treasureItems when the shop opened: what the shop sells, the first on the list first.</param>
public sealed record ShopEvent(IReadOnlyList<ModernGoldBox.Core.Items.Item>? Stock = null) : ScriptEvent;

/// <summary>COMBAT with no monsters and the temple's flag set: the temple's menu (Temple.TempleMainMenu).</summary>
public sealed record TempleEvent : ScriptEvent;

/// <summary>
/// After a fight, or a COMBAT with nothing else to do: the experience summary
/// and the loot menu (postcbt.pas:PostCombat, lines 520-575).
/// </summary>
/// <param name="Outcome">Which line the summary writes (postcbt.pas:249-270).</param>
/// <param name="ExperienceShare">What each character received (0 after a flight or a lost fight).</param>
/// <param name="Duel">The fight was a duel.</param>
/// <param name="MirrorDuel">No experience is shown (zone0^.mirrorDuel).</param>
/// <param name="Treasure">GDVars.treasureItems after the fight, the first of the list first; the pooled money is the machine's.</param>
public sealed record PostCombatEvent(
    PostCombatOutcome Outcome = PostCombatOutcome.Won,
    long ExperienceShare = 0,
    bool Duel = false,
    bool MirrorDuel = false,
    IReadOnlyList<ModernGoldBox.Core.Items.Item>? Treasure = null) : ScriptEvent;

/// <summary>The line postcbt.pas:PostCombatSummary writes first.</summary>
public enum PostCombatOutcome
{
    /// <summary>"the party has won."</summary>
    Won,

    /// <summary>"you have won the duel."</summary>
    WonDuel,

    /// <summary>"the party has fled."</summary>
    Fled,

    /// <summary>"you have lost the fight."</summary>
    Lost,

    /// <summary>No monster was killed: "the party has found treasure".</summary>
    NoFight,
}

/// <summary>
/// PROGRAM 9 (eclvm.pas:EclProgram 1437-1441), after the before-camp script has played: the host opens the camp menu and the script waits
/// until it closes.
/// </summary>
public sealed record CampEvent : ScriptEvent;

/// <summary>
/// The party has stepped (explore.pas:ResolveMovement, then MapView.DisplayMapView, eclvm.pas:1850-1851), before the after-move script runs: the
/// host draws the view and the position line for the new cell.
/// </summary>
public sealed record PartyMovedEvent : ScriptEvent;

/// <summary>
/// SETUP MONSTER and APPROACH (eclmenu.pas:DisplayMonster, lines 322-370): show
/// the monster's sprite in the 3D view, or its picture up close, at a distance
/// of 0 to 2 cells.
/// </summary>
public sealed record MonsterEvent(byte SpriteId, byte PictureId, byte Distance) : ScriptEvent;
