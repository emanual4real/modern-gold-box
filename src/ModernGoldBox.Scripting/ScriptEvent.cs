namespace ModernGoldBox.Scripting;

/// <summary>
/// Something a script asks its host to show or do. The host answers a question
/// by setting the event's property before asking for the next event.
/// </summary>
public abstract record ScriptEvent
{
    /// <summary>A script ended before this was asked for: the text cursor is back at the message window's corner.</summary>
    public bool CursorHome { get; set; }
}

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

    /// <summary>Words before a horizontal menu's choices on the menu line itself, such as a door's "Locked. ".</summary>
    public string Label { get; init; } = string.Empty;
}

/// <summary>Picture 255 redraws the area view.</summary>
public sealed record PictureEvent(byte Id) : ScriptEvent;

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

public sealed record MapLoadedEvent(byte Id) : ScriptEvent;

/// <summary>
/// LOAD PIECES: a WALLDEF block for a slot, or none (a null block empties the
/// slot). Block 0 stands for the load the source makes with no usable block.
/// </summary>
public sealed record WallSetLoad(int Slot, byte? Block);

public sealed record WallSetsEvent(IReadOnlyList<WallSetLoad> Loads) : ScriptEvent;

/// <summary>
/// SETUP MONSTER and APPROACH (eclmenu.pas:DisplayMonster, lines 322-370): show
/// the monster's sprite in the 3D view, or its picture up close, at a distance
/// of 0 to 2 cells.
/// </summary>
public sealed record MonsterEvent(byte SpriteId, byte PictureId, byte Distance) : ScriptEvent;
