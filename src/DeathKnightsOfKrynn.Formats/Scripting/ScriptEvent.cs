namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// Something a script asks its host to show or do. The host answers a question
/// by setting the event's property before asking for the next event.
/// </summary>
public abstract record ScriptEvent;

/// <summary>
/// Text for the message window. <paramref name="Damage"/> marks a hit or a death from DAMAGE (eclmenu.pas:EclInflictDamage), which is written in
/// white and each on a line of its own.
/// </summary>
public sealed record TextEvent(string Text, bool NewPage, bool Damage = false) : ScriptEvent;

public sealed record NewLineEvent : ScriptEvent;

/// <summary>WHO (eclvm.pas:EclWho 1286-1298): the player picks the current party member, with the prompt, by Up and Down; the host moves the current member.</summary>
public sealed record WhoEvent(string Prompt) : ScriptEvent;

/// <summary>textrend.pas:PauseOnly (488-491): the script waits GDVars.textDelay x 100 ms.</summary>
public sealed record PauseEvent : ScriptEvent;

public sealed record ContinueEvent : ScriptEvent;

/// <summary>
/// The whole party is gone: a screen of its own, the frame alone on black, with the message and a key to wait for. After a lost fight
/// (postcbt.pas:560-566) or, with <paramref name="InCombat"/> false, after DAMAGE (eclvm.pas:1237-1245).
/// </summary>
public sealed record PartyDestroyedEvent(bool InCombat) : ScriptEvent;

public sealed record YesNoEvent : ScriptEvent
{
    public bool Yes { get; set; }
}

public sealed record MenuEvent(bool Vertical, string Prompt, IReadOnlyList<string> Options) : ScriptEvent
{
    /// <summary>The chosen option, counted from 0.</summary>
    public int Choice { get; set; }
}

/// <summary>Picture 255 redraws the area view.</summary>
public sealed record PictureEvent(byte Id) : ScriptEvent;

public sealed record SoundEvent(byte Cue) : ScriptEvent;

public sealed record MapLoadedEvent(byte Id) : ScriptEvent;

/// <summary>
/// LOAD PIECES: a WALLDEF block for a slot, or none (a null block empties the
/// slot). Block 0 stands for the load the source makes with no usable block.
/// </summary>
public sealed record WallSetLoad(int Slot, byte? Block);

public sealed record WallSetsEvent(IReadOnlyList<WallSetLoad> Loads) : ScriptEvent;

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
public sealed record ShopEvent(IReadOnlyList<DeathKnightsOfKrynn.Core.Characters.Item>? Stock = null) : ScriptEvent;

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
    IReadOnlyList<DeathKnightsOfKrynn.Core.Characters.Item>? Treasure = null) : ScriptEvent;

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

/// <summary>A command the machine passes on without acting on it.</summary>
public sealed record CommandEvent(byte Opcode, IReadOnlyList<ushort> Values) : ScriptEvent;

/// <summary>
/// JOURNAL ENTRY (eclvm.pas:1541-1555): "This is recorded as journal entry N."
/// in the message window, then a wait for a key.
/// </summary>
public sealed record JournalEntryEvent(ushort Entry) : ScriptEvent
{
    public string Text => $"This is recorded as journal entry {Entry}.";
}

/// <summary>INPUT STRING (eclvm.pas:547-558): up to 40 characters, typed by the player.</summary>
public sealed record InputStringEvent : ScriptEvent
{
    public string Reply { get; set; } = "";
}

/// <summary>
/// INPUT NUMBER (eclvm.pas:EclInputNumber, 535-545): a number typed by the player, 0 to 65535, stored at the script address of the second
/// operand.
/// </summary>
public sealed record InputNumberEvent : ScriptEvent
{
    public ushort Value { get; set; }
}

/// <summary>
/// SETUP MONSTER and APPROACH (eclmenu.pas:DisplayMonster, lines 322-370): show
/// the monster's sprite in the 3D view, or its picture up close, at a distance
/// of 0 to 2 cells.
/// </summary>
public sealed record MonsterEvent(byte SpriteId, byte PictureId, byte Distance) : ScriptEvent;
