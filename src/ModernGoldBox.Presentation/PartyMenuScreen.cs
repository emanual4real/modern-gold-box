using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>What the party menu asks its host to run; the menu waits until <see cref="FlowScreen.Continue"/>.</summary>
public enum PartyMenuTask
{
    None,
    Create,
    Modify,
    Train,

    /// <summary>The entry the host names with <see cref="IPartyMenuHost.PromotionCaption"/>.</summary>
    Promote,

    View,
}

/// <summary>One character on disk, as the Add list shows it.</summary>
public sealed record PartyMenuCandidate(string Name, bool InParty);

/// <summary>The game behind <see cref="PartyMenuScreen"/>: its party, its files and what its choices start.</summary>
public interface IPartyMenuHost
{
    IReadOnlyList<IPartyMember> Party { get; }

    /// <summary>The current member's index, or -1 with no party.</summary>
    int CurrentIndex { get; }

    void Select(int index);

    /// <summary>Whether Train and the promotion are offered (the zone's train mask).</summary>
    bool TrainingOffered { get; }

    string PromotionCaption { get; }

    /// <summary>The words of "Pick Character".</summary>
    string PickWords { get; }

    /// <summary>Whether Escape on the list of functions asks to exit (else it is ignored).</summary>
    bool EscapeAsksExit { get; }

    double MessageMilliseconds { get; }

    /// <summary>False until the party has changed since the last save.</summary>
    bool RecentlySaved { get; set; }

    void DrawWindow(IndexedCanvas canvas);

    /// <summary>Deletes the current member's files and removes it. Returns a message when that failed, and the member stays.</summary>
    string? DropCurrent();

    /// <summary>
    /// Writes the current member to its own file. Returns the name of the saved character in the way, having written nothing, when there is
    /// one and <paramref name="overwrite"/> is false; else null.
    /// </summary>
    string? SaveCurrent(bool overwrite);

    /// <summary>Gives the current member a new name; false when it cannot name a file.</summary>
    bool RenameCurrent(string name);

    /// <summary>Why the last <see cref="SaveCurrent"/> failed, or null.</summary>
    string? SaveFailure { get; }

    /// <summary>The current member leaves the party, its file kept.</summary>
    void RemoveCurrent();

    /// <summary>The last member has been dropped or removed.</summary>
    void Emptied();

    /// <summary>The query and words of the Add menu's choice of sources, or null when there is only one source.</summary>
    (string Query, string Words)? AddSources { get; }

    /// <summary>The characters on disk; source is the chosen word's place, 0 when there is no choice.</summary>
    IReadOnlyList<PartyMenuCandidate> Candidates(int source);

    /// <summary>Adds a candidate of the last <see cref="Candidates"/>. Returns the refusal or failure to show, or null.</summary>
    string? Add(int index);

    /// <summary>No more can be added, which ends the Add list.</summary>
    bool PartyFull { get; }

    IReadOnlyList<char> ExistingSlots { get; }

    bool HasQuickSave { get; }

    /// <summary>Loads a slot, or the quick save for null. Returns a message when that failed.</summary>
    string? Load(char? slot);

    /// <summary>Saves the game to a slot. Returns a message when that failed.</summary>
    string? Save(char slot);

    void Begin();

    void Exit();

    bool MouseOn { get; }

    void SwitchMouse(bool on);

    /// <summary>
    /// The 'J' key on the list of functions, the developers' training cheat (PoR OVL16.PAS:305-310). Returns the message
    /// to show when the game takes it, and the list is drawn again; else null, and the key does nothing.
    /// </summary>
    string? TrainingCheat() => null;
}

/// <summary>
/// chargen.pas:MainMenu (CoK 115-257, DKK 99-258), the party menu: the list of functions over the party, with Drop, Add, Remove, Load,
/// Save, Begin Adventuring and Exit. Create, Modify, Train, the knight's petition and View are the host's screens: the menu stops with
/// <see cref="Task"/> set, and goes on when the host calls <see cref="FlowScreen.Continue"/>.
/// </summary>
// DECIDED (user, 2026-12-27; compare/chargen.md PM-1 to PM-5): DKK's labels, drop messages and exit order for both games, and a party
// emptied by Drop or Remove resets the game (PM-2).
// Unimplemented: CoK chargen.pas:MainMenu's 'J' (237-243), the developer's "Free training on/off" switch.
// DECIDED (user, 2026-12-27; PM-6): entries are picked as the originals pick them; CoK's port also took an entry's first letter, and F1.
public sealed class PartyMenuScreen(CanvasText text, InterfaceState interfaceState, PartyRosterPanel panel, IPartyMenuHost host) : FlowScreen(text, interfaceState)
{
    public const string SelectWord = "Select";
    public const string PickCharacterQuery = "Pick Character ";
    public const string DropPrefix = "drop ";
    public const string ForeverText = " forever ";
    public const string AreYouSureQuery = "Are you sure? ";
    public const string PartyBidsFarewell = " bids you farewell.";
    public const string DumpedOutBack = " is dumped out back.";

    // DECIDED (user, 2026-12-27; PM-4): DKK gdconsts.pas:557 reads " breathe a sigh of relief."; CoK chargen.pas:878 reads " breathes ...".
    public const string PartySighOfRelief = " breathes a sigh of relief.";

    public const string AddCharacterQuery = "add a character: ";
    public const string AddWord = "Add";
    public const string QuitToDosQuery = "Quit to DOS ";
    public const string QuitUnsavedQuery = "game not saved. quit anyway? ";
    public const string LoadWhichGame = "load which game: ";
    public const string QuickWord = "Quick";
    public const string LoadingMessage = "Loading...Please Wait";
    public const string SavingMessage = "Saving...Please Wait";
    public const string InitInputQuery = "Init mouse/joystick: ";
    public const string MouseOnText = "mouse on";
    public const string MouseOffText = "mouse off";
    public const string DisableBothText = "disable both";

    private const byte Escape = 27;
    private const byte Up = 72;
    private const byte Down = 80;
    private const byte QuickOrdinal = 10;

    private readonly StringPrompt prompt = new(text);
    private bool picked;
    private bool picking;
    private char? slot;
    private bool quick;
    private bool begun;
    private bool listing;
    private string? notice;
    private int index;

    /// <summary>What the host is to run, while the menu waits on it.</summary>
    public PartyMenuTask Task => WaitsOnHost ? task : PartyMenuTask.None;

    private PartyMenuTask task;

    private enum Entry
    {
        Create,
        Drop,
        Modify,
        Train,
        Promote,
        View,
        Add,
        Remove,
        Load,
        Save,
        Begin,
        Mouse,
        Exit,
    }

    public override void PressKey(IndexedCanvas canvas, char key, bool extendedKey)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (listing && !extendedKey && key is 'j' or 'J' && host.TrainingCheat() is { } message)
        {
            notice = message;
            Open(canvas);
            return;
        }
        base.PressKey(canvas, key, extendedKey);
    }

    protected override MenuClickContext ClickContext()
    {
        var context = base.ClickContext();
        if (picking)
        {
            context.PartyCount = host.Party.Count;
            context.CurrentIndex = host.CurrentIndex;
            context.PartyPanel = (1, 38, 4, 3 + host.Party.Count);
        }
        return context;
    }

    // chargen.pas:135-165 (DKK): the enabled choices only are listed.
    private List<Entry> Entries()
    {
        if (host.CurrentIndex < 0)
        {
            return [Entry.Create, Entry.Add, Entry.Load, Entry.Mouse, Entry.Exit];
        }
        // A game with no promotion gives no caption, and the entry is left out.
        return host.TrainingOffered
            ? TrainingEntries()
            : [Entry.Create, Entry.Drop, Entry.Modify, Entry.View, Entry.Add, Entry.Remove, Entry.Save, Entry.Begin, Entry.Exit];
    }

    // A game with no promotion gives no caption, and the entry is left out.
    private List<Entry> TrainingEntries()
    {
        List<Entry> entries =
        [
            Entry.Create, Entry.Drop, Entry.Modify, Entry.Train, Entry.Promote, Entry.View, Entry.Add, Entry.Remove, Entry.Save,
            Entry.Begin, Entry.Exit,
        ];
        if (host.PromotionCaption.Length == 0)
        {
            entries.Remove(Entry.Promote);
        }
        return entries;
    }

    private string Caption(Entry entry) => entry switch
    {
        Entry.Create => "Create New Character",
        Entry.Drop => "Drop Character",
        Entry.Modify => "Modify Character",
        Entry.Train => "Train Character",
        Entry.Promote => host.PromotionCaption,
        Entry.View => "View Character",
        Entry.Add => "Add Character to Party",
        Entry.Remove => "Remove Character from Party",
        Entry.Load => "Load Saved Game",
        Entry.Save => "Save Current Game",
        Entry.Begin => "Begin Adventuring",
        Entry.Mouse => "Initialize Mouse/Joystick",
        _ => "Exit to DOS",
    };

    private VerticalMenuView List()
    {
        var bottom = new HorizontalMenuView(Text, new HorizontalMenu());
        bottom.Menu.EnableChoices(0);
        return new VerticalMenuView(Text, bottom, ClickContext());
    }

    private void DrawParty(IndexedCanvas canvas)
    {
        if (host.Party.Count > 0)
        {
            panel.DisplayParty(canvas, host.Party, host.CurrentIndex, InterfaceState.MainMenu, false);
        }
    }

    private void Redraw(IndexedCanvas canvas)
    {
        host.DrawWindow(canvas);
        DrawParty(canvas);
    }

    protected override IEnumerable<bool> Run(IndexedCanvas canvas)
    {
        // A game can open the menu again later, as Pool of Radiance's training halls do.
        begun = false;
        listing = false;
        // The cheat opens the menu again, on the row it was on.
        if (notice is null)
        {
            index = 0;
        }
        while (!begun)
        {
            Redraw(canvas);
            if (notice is { } message)
            {
                notice = null;
                foreach (var step in BottomLine(canvas, message, host.MessageMilliseconds))
                {
                    yield return step;
                }
            }
            var entries = Entries();
            var list = List();
            var rows = entries.Select(entry => new VerticalMenuRow(Caption(entry), false)).ToList();
            list.Open(canvas, "", SelectWord, rows, 9, 12, 38, 22, false, 0, 0, Math.Min(index, rows.Count - 1), true);
            listing = true;
            yield return WaitForList(list);
            listing = false;
            Entry entry;
            if (ListResult?.Row is { } row)
            {
                index = row;
                entry = entries[row];
            }
            else if (host.EscapeAsksExit)
            {
                entry = Entry.Exit;
            }
            else
            {
                continue;
            }
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
            if (entry is not (Entry.Save or Entry.Exit))
            {
                host.RecentlySaved = false;
            }
            foreach (var step in Choose(canvas, entry))
            {
                yield return step;
            }
        }
    }

    private IEnumerable<bool> Choose(IndexedCanvas canvas, Entry entry) => entry switch
    {
        Entry.Create => Hosted(PartyMenuTask.Create),
        Entry.Drop => Drop(canvas),
        Entry.Modify => PickedThen(canvas, PartyMenuTask.Modify),
        Entry.Train => PickedThen(canvas, PartyMenuTask.Train),
        Entry.Promote => PickedThen(canvas, PartyMenuTask.Promote),
        Entry.View => PickedThen(canvas, PartyMenuTask.View),
        Entry.Add => Add(canvas),
        Entry.Remove => Remove(canvas),
        Entry.Load => Load(canvas),
        Entry.Save => Save(canvas),
        Entry.Begin => BeginAdventuring(),
        Entry.Mouse => MouseJoystick(canvas),
        _ => Quit(canvas),
    };

    private IEnumerable<bool> Hosted(PartyMenuTask hosted)
    {
        task = hosted;
        yield return WaitForHost();
        task = PartyMenuTask.None;
    }

    private IEnumerable<bool> PickedThen(IndexedCanvas canvas, PartyMenuTask hosted)
    {
        foreach (var step in Pick(canvas))
        {
            yield return step;
        }
        if (picked)
        {
            foreach (var step in Hosted(hosted))
            {
                yield return step;
            }
        }
    }

    // viewchar.pas:PickCharacter (CoK 1193-1210, DKK 1237-1260): Up, Down and a click move the current member.
    private IEnumerable<bool> Pick(IndexedCanvas canvas)
    {
        picked = false;
        picking = true;
        while (host.CurrentIndex >= 0)
        {
            DrawParty(canvas);
            Menu.Menu.EnableChoices((byte)(host.PickWords.Contains(' ', StringComparison.Ordinal) ? 1 : 0));
            Menu.Menu.SelectedChoice = 1;
            Menu.Open(canvas, PickCharacterQuery, host.PickWords, true);
            yield return WaitForRow();
            if (!Extended)
            {
                picked = Answer == 0;
                break;
            }
            if (Answer == Escape)
            {
                break;
            }
            var count = host.Party.Count;
            if (ClickedMember is { } clicked && clicked >= 0 && clicked < count)
            {
                host.Select(clicked);
            }
            else if (Answer == Down)
            {
                host.Select((host.CurrentIndex + 1) % count);
            }
            else if (Answer == Up)
            {
                host.Select((host.CurrentIndex + count - 1) % count);
            }
        }
        picking = false;
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
    }

    private bool OpenQuestion(IndexedCanvas canvas, string question)
    {
        Menu.OpenYesNo(canvas, question, 1);
        return WaitForQuestion();
    }

    // chargen.pas:DropCharacterMenu (CoK 858-886, DKK 870-894).
    private IEnumerable<bool> Drop(IndexedCanvas canvas)
    {
        foreach (var step in Pick(canvas))
        {
            yield return step;
        }
        if (picked)
        {
            foreach (var step in DropPicked(canvas))
            {
                yield return step;
            }
        }
    }

    private IEnumerable<bool> DropPicked(IndexedCanvas canvas)
    {
        var member = host.Party[host.CurrentIndex];
        var name = member.Name;
        var inPlay = member.InPlay;
        yield return OpenQuestion(canvas, DropPrefix + name + ForeverText);
        var drop = Answer == 0;
        if (drop)
        {
            yield return OpenQuestion(canvas, AreYouSureQuery);
            drop = Answer == 0;
        }
        var message = name + PartySighOfRelief;
        var dropped = false;
        if (drop)
        {
            var failure = host.DropCurrent();
            dropped = failure is null;
            message = failure ?? name + (inPlay ? PartyBidsFarewell : DumpedOutBack);
        }
        if (dropped)
        {
            Redraw(canvas);
        }
        foreach (var step in BottomLine(canvas, message, host.MessageMilliseconds))
        {
            yield return step;
        }
        if (dropped && host.Party.Count == 0)
        {
            host.Emptied();
        }
    }

    // chargen.pas:MainMenu, 'R' (CoK 197-204, DKK 195-203): the member goes back to its file and leaves.
    // DECIDED (user, 2026-12-28): a non-player character is saved and removed too. CoK chargen.pas:197-201 (and DKK) send one to
    // DropCharacterMenu instead, which deletes it.
    private IEnumerable<bool> Remove(IndexedCanvas canvas)
    {
        foreach (var step in Pick(canvas))
        {
            yield return step;
        }
        if (!picked)
        {
            yield break;
        }
        // saveload.pas:SaveChar (CoK 383-393, DKK 360-369): a name already saved is overwritten, or a new one is asked for.
        var taken = host.SaveCurrent(overwrite: false);
        while (taken is not null)
        {
            yield return OpenQuestion(canvas, CharacterCreationScreen.OverwritePrefix + taken + CharacterCreationScreen.OverwriteSuffix);
            if (Answer == 0)
            {
                host.SaveCurrent(overwrite: true);
                break;
            }
            do
            {
                prompt.Begin(canvas, CharacterCreationScreen.NewFileNameQuery, 10, 0, 8);
                yield return WaitForLine(prompt);
            }
            while (Typed.Length == 0 || !host.RenameCurrent(Typed));
            taken = host.SaveCurrent(overwrite: false);
        }
        if (host.SaveFailure is { } failure)
        {
            foreach (var step in BottomLine(canvas, failure, host.MessageMilliseconds))
            {
                yield return step;
            }
            yield break;
        }
        host.RemoveCurrent();
        if (host.Party.Count == 0)
        {
            host.Emptied();
        }
    }

    // chargen.pas:AddCharacterMenu (CoK 1155-1242, DKK 1206-1284).
    private IEnumerable<bool> Add(IndexedCanvas canvas)
    {
        CanvasText.ClearRect(canvas, 1, 1, 38, 22);
        var source = 0;
        if (host.AddSources is { } sources)
        {
            Menu.Menu.EnableChoices(2);
            Menu.Menu.SelectedChoice = 1;
            Menu.Open(canvas, sources.Query, sources.Words);
            yield return WaitForRow();
            // The last word is Exit (DKK chargen.pas:1229-1235).
            if (Extended || Answer > 1)
            {
                yield break;
            }
            source = Answer;
        }
        var candidates = host.Candidates(source);
        if (candidates.Count == 0)
        {
            yield break;
        }
        // PORT DEFECT: saveload.pas:LoadCharlist (CoK 155-160, DKK 131-140) leaves a character already in the party out of the list, and
        // chargen.pas (CoK 1193-1200) marks only the characters added in this menu; the port (user request, 2026-12-23) lists those in
        // the party marked too, so they cannot be picked.
        var added = candidates.Select(candidate => candidate.InParty).ToArray();
        var index = 0;
        var top = 0;
        while (true)
        {
            CanvasText.ClearRect(canvas, 1, 1, 38, 22);
            var list = List();
            var rows = candidates.Select((candidate, i) => new VerticalMenuRow((added[i] ? "* " : "") + candidate.Name, false)).ToList();
            list.Open(canvas, AddCharacterQuery, AddWord, rows, 1, 2, 38, 22, true, 0, top, index, true);
            yield return WaitForList(list);
            if (ListResult?.Row is not { } row)
            {
                yield break;
            }
            // Only Enter or the word Add adds (CoK chargen.pas:1190-1191); Exit leaves.
            if (ListResult.Key != 0)
            {
                yield break;
            }
            index = row;
            top = list.Top;
            if (added[row])
            {
                continue;
            }
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
            if (host.Add(row) is { } refusal)
            {
                foreach (var step in BottomLine(canvas, refusal, host.MessageMilliseconds))
                {
                    yield return step;
                }
            }
            else
            {
                added[row] = true;
            }
            if (host.PartyFull)
            {
                yield break;
            }
        }
    }

    // saveload.pas:LoadGame and SaveGame: the slot, asked for a letter; Escape leaves, and any other extended key asks again.
    private IEnumerable<bool> AskSlot(IndexedCanvas canvas, bool saving)
    {
        slot = null;
        quick = false;
        var existing = saving ? [] : host.ExistingSlots;
        var hasQuick = !saving && host.HasQuickSave;
        if (!saving && existing.Count == 0 && !hasQuick)
        {
            // saveload.pas:727 (DKK): nothing saved, so the menu is not shown.
            yield break;
        }
        while (true)
        {
            Array.Fill(Menu.Menu.Ordinals, (byte)255);
            Array.Fill(Menu.Menu.Keys, (char)255);
            if (saving)
            {
                CampSlotMenu.OpenSave(Menu, canvas);
            }
            else
            {
                CanvasText.ClearRect(canvas, 1, 1, 38, 22);
                for (var index = 0; index < existing.Count; index++)
                {
                    Menu.Menu.Ordinals[index] = (byte)(existing[index] - 'A');
                }
                if (hasQuick)
                {
                    Menu.Menu.Ordinals[existing.Count] = QuickOrdinal;
                }
                Menu.Menu.SelectedChoice = 1;
                Menu.Open(canvas, LoadWhichGame, hasQuick ? CampSlotMenu.Words + " " + QuickWord : CampSlotMenu.Words);
            }
            yield return WaitForRow();
            if (Extended)
            {
                if (Answer == Escape)
                {
                    break;
                }
                continue;
            }
            if (Answer == QuickOrdinal && hasQuick)
            {
                quick = true;
                break;
            }
            if (Answer <= 9)
            {
                slot = (char)('A' + Answer);
                break;
            }
        }
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
    }

    // The message is drawn for one frame, then the file is read or written and any failure is shown.
    private IEnumerable<bool> Notice(IndexedCanvas canvas, string notice, Func<string?> work)
    {
        foreach (var step in BottomLine(canvas, notice, 0))
        {
            yield return step;
        }
        if (work() is { } failure)
        {
            foreach (var step in BottomLine(canvas, failure, host.MessageMilliseconds))
            {
                yield return step;
            }
        }
    }

    private IEnumerable<bool> Load(IndexedCanvas canvas)
    {
        foreach (var step in AskSlot(canvas, saving: false))
        {
            yield return step;
        }
        if (slot is null && !quick)
        {
            yield break;
        }
        foreach (var step in Notice(canvas, LoadingMessage, () => host.Load(slot)))
        {
            yield return step;
        }
    }

    private IEnumerable<bool> Save(IndexedCanvas canvas)
    {
        foreach (var step in AskSlot(canvas, saving: true))
        {
            yield return step;
        }
        if (slot is not { } letter)
        {
            yield break;
        }
        foreach (var step in Notice(canvas, SavingMessage, () =>
        {
            var failure = host.Save(letter);
            host.RecentlySaved = failure is null;
            return failure;
        }))
        {
            yield return step;
        }
    }

    // chargen.pas:MainMenu, 'B': needs a party; the host starts the game and the menu is over.
    private IEnumerable<bool> BeginAdventuring()
    {
        if (host.Party.Count > 0)
        {
            begun = true;
            host.Begin();
        }
        yield break;
    }

    // chargen.pas:InitMouseJoystick (CoK 1995-2147, DKK 2005-2147): the mouse's state and "disable both"; Select on the mouse turns it
    // over and the menu comes back with the new word until Exit or Escape.
    // DECIDED (user, 2026-12-22; D7): the source's "joystick on" or "joystick off" row is left out, since the port has no joystick.
    private IEnumerable<bool> MouseJoystick(IndexedCanvas canvas)
    {
        var index = 0;
        while (true)
        {
            var on = host.MouseOn;
            List<VerticalMenuRow> rows = [new(on ? MouseOnText : MouseOffText, false), new(DisableBothText, false)];
            var list = List();
            list.Open(canvas, InitInputQuery, SelectWord, rows, 9, 12, 38, 22, true, 0, 0, index, true);
            yield return WaitForList(list);
            if (ListResult?.Row is not { } row || ListResult.Key != 0)
            {
                yield break;
            }
            index = row;
            host.SwitchMouse(row == 0 && !on);
        }
    }

    // chargen.pas:MainMenu, 'E'.
    private IEnumerable<bool> Quit(IndexedCanvas canvas)
    {
        yield return OpenQuestion(canvas, QuitToDosQuery);
        if (Answer != 0)
        {
            yield break;
        }
        if (host.Party.Count > 0 && !host.RecentlySaved)
        {
            yield return OpenQuestion(canvas, QuitUnsavedQuery);
            if (Answer != 0)
            {
                // DECIDED (user, 2026-12-27; PM-1): DKK chargen.pas:241-246, No saves the game and the game ends after it either way;
                // CoK (chargen.pas:230-236) returns to the menu.
                foreach (var step in Save(canvas))
                {
                    yield return step;
                }
            }
        }
        begun = true;
        host.Exit();
    }
}
