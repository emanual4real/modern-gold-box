using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>The lists the Memorize and Scribe menus show (the list modes of magic.pas:GenerateSpellList they use).</summary>
public enum SpellPreparationList
{
    /// <summary>"Spells to Memorize": the member's spells waiting on a rest.</summary>
    PendingMemorized,

    /// <summary>"Spells in Grimoire": the spells the member can choose to memorize.</summary>
    Known,

    /// <summary>"Spells to Scribe": the scroll spells marked for scribing.</summary>
    PendingScribed,

    /// <summary>"Spells on Scrolls": every scroll spell the member can read.</summary>
    Scrolls,
}

/// <summary>The current member's spells in one game, and the parts of the screen the game draws itself.</summary>
public interface ISpellPreparationHost
{
    IPartyMember Member { get; }

    /// <summary>How long a message stays, in tenths of a second.</summary>
    byte TextDelay { get; }

    /// <summary>Why the member cannot memorize (camp.pas:CanDoSpellActivity, or no spell book), or null.</summary>
    string? MemorizeRefusal();

    /// <summary>Why the member cannot scribe, or null.</summary>
    string? ScribeRefusal();

    /// <summary>Builds a list: its lines, level headings included, or null when it is empty.</summary>
    IReadOnlyList<VerticalMenuRow>? List(SpellPreparationList list);

    /// <summary>camp.pas:DisplaySpellSlots: draws the free slots; false, drawing nothing, when there are none to show.</summary>
    bool DrawSlots(IndexedCanvas canvas, CanvasText text);

    /// <summary>border.pas:DrawMemorizeFrame for the list to choose from, else DrawTitleInset.</summary>
    void DrawListFrame(IndexedCanvas canvas, bool memorize);

    /// <summary>
    /// Marks the spell of an entry of the last <see cref="SpellPreparationList.Known"/> list (its headings not counted) as waiting on a
    /// rest. Null when no slot is free; else whether it is one of the special (deity's gift) spells.
    /// </summary>
    bool? Memorize(int entry);

    /// <summary>Marks the spell of an entry of the last <see cref="SpellPreparationList.Scrolls"/> list; the refusal when it cannot be.</summary>
    string? Scribe(int entry);

    void ResetMemorize();

    void ResetScribe();
}

/// <summary>
/// The camp's Memorize and Scribe menus: camp.pas:CampMemorizeMenu (CoK 454-513, DKK 433-487) and CampScribeMenu (CoK 520-601, DKK 489-570),
/// with viewchar.pas:SpellMenu (CoK 1122-1150, DKK 1141-1174) and magic.pas:SpellSelection (CoK 489-547, DKK 554-612), built from DKK's screen.
/// Each Pascal procedure waits on menus, so each is an iterator that yields at a wait and is resumed by the answer. The host feeds it keys,
/// clicks and time until <see cref="IsOpen"/> is false, then draws the interface again when <see cref="NeedsRedraw"/>.
/// </summary>
// DECIDED (user, 2026-12-24): DKK's menus for both games (compare/camp.md CA-7, CA-10): the pending spells to memorize are kept on the
// "spells OK?" list (CoK asks Yes or No), and the scribe question is DKK's.
public sealed class SpellPreparationScreen(CanvasText text, PartyRosterPanel panel, ISpellPreparationHost host)
{
    public const string ChooseSpellQuery = "Choose Spell:";
    public const string SpellsOkQuery = "spells OK? ";
    public const string KeepWord = "Keep";
    public const string MemorizeWord = "Memorize";
    public const string ScribeWord = "Scribe";
    public const string ScribeConfirm = "scribe these spells? ";
    public const string CannotMemorize = "cannot memorize any spells";
    public const string NoCopyable = "has no copyable scrolls";

    private const byte LightGreen = 10;
    private const byte Escape = 27;

    private enum Wait
    {
        None,
        List,
        Question,
        Pause,
    }

    private readonly HorizontalMenuView menu = new(text, new HorizontalMenu());
    private readonly MenuClickContext listClick = new() { Interface = InterfaceState.Camping };
    private readonly MessagePause pause = new(text);
    private VerticalMenuView? vertical;
    private IEnumerator<bool>? flow;
    private Wait wait;
    private bool clearAfterPause;
    private bool yes;
    private bool special;
    private IReadOnlyList<VerticalMenuRow>? rows;
    private int index = -1;
    private int top;
    private int? picked;
    private (string Query, string Words, int Choices, int Bottom, bool Redraw) window;

    private VerticalMenuView List => vertical ??= new VerticalMenuView(text, menu, listClick);

    public bool IsOpen => flow is not null;

    /// <summary>True when the lists drew over the interface, so it has to be drawn again (CharHlp.DisplayNoncombatInterface).</summary>
    public bool NeedsRedraw { get; private set; }

    public void OpenMemorize(IndexedCanvas canvas) => Start(canvas, MemorizeFlow(canvas));

    public void OpenScribe(IndexedCanvas canvas) => Start(canvas, ScribeFlow(canvas));

    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (wait == Wait.List)
        {
            if (List.PressKey(canvas, key, extended) is { } result)
            {
                Picked(canvas, result);
            }
        }
        else if (wait == Wait.Question && menu.PressKey(canvas, key, extended) is { } answer)
        {
            Answered(canvas, answer);
        }
    }

    /// <summary>A click at a character cell.</summary>
    public void PressClick(IndexedCanvas canvas, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (wait == Wait.List)
        {
            if (List.PressClick(canvas, column, row, listClick) is { } result)
            {
                Picked(canvas, result);
            }
        }
        else if (wait == Wait.Question && menu.PressClick(canvas, column, row, listClick) is { } click)
        {
            if (click.Extended)
            {
                // A question takes Yes or No only and is asked again.
                menu.OpenYesNo(canvas, ScribeConfirm, 0);
                return;
            }
            Answered(canvas, click.Value);
        }
    }

    /// <summary>Time passes: a message's pause runs out.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (wait != Wait.Pause)
        {
            return;
        }
        pause.Advance(canvas, elapsedMilliseconds);
        if (pause.IsWaiting)
        {
            return;
        }
        if (clearAfterPause)
        {
            clearAfterPause = false;
            PartyRosterPanel.ClearMessageWindow(canvas, InterfaceState.Camping);
        }
        Resume();
    }

    private void Start(IndexedCanvas canvas, IEnumerable<bool> steps)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        NeedsRedraw = false;
        index = -1;
        flow = steps.GetEnumerator();
        Resume();
    }

    private void Resume()
    {
        wait = Wait.None;
        if (flow is not null && !flow.MoveNext())
        {
            flow = null;
        }
    }

    private void Answered(IndexedCanvas canvas, byte answer)
    {
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        yes = answer == 0;
        Resume();
    }

    private void Picked(IndexedCanvas canvas, VerticalMenuResult result)
    {
        if (result.Key != 0 && result.Key != Escape)
        {
            // Another key: the source's repeat reopens the menu.
            OpenList(canvas);
            return;
        }
        index = List.Index;
        top = List.Top;
        picked = result.Key == 0 && result.Row is { } row && rows is not null ? rows.Take(row).Count(r => !r.Heading) : null;
        Resume();
    }

    // viewchar.pas:SpellMenu and magic.pas:SpellSelection up to the menu; true when it waits for the player.
    private bool BeginList(IndexedCanvas canvas, SpellPreparationList list, int selectionType)
    {
        picked = null;
        rows = host.List(list);
        if (rows is null)
        {
            return false;
        }
        if (index < 0)
        {
            host.DrawListFrame(canvas, selectionType == 2);
        }
        var name = host.Member.Name;
        panel.DisplayCreatureName(canvas, host.Member, 1, 1, true, InterfaceState.Camping);
        var heading = list switch
        {
            SpellPreparationList.PendingMemorized => "to Memorize",
            SpellPreparationList.Known => "in Grimoire",
            SpellPreparationList.PendingScribed => "to Scribe",
            _ => "on Scrolls",
        };
        text.DisplayString(canvas, name.Length + 4, 1, LightGreen, 0, "Spells " + heading);
        window = selectionType switch
        {
            2 => (ChooseSpellQuery, MemorizeWord, 0, 15, special),
            3 => (ChooseSpellQuery, ScribeWord, 0, 22, false),
            5 => (SpellsOkQuery, KeepWord, 0, 22, false),
            _ => ("", "", -1, 22, false),
        };
        if (index < 0)
        {
            window.Redraw = true;
            index = 0;
            top = 0;
        }
        menu.Menu.EnableChoices(0);
        OpenList(canvas);
        return wait == Wait.List;
    }

    private void OpenList(IndexedCanvas canvas)
    {
        menu.Menu.SelectedChoice = 1;
        var result = List.Open(
            canvas, window.Query, window.Words, rows!, 1, 5, 38, window.Bottom, true, window.Choices, top, index, window.Redraw);
        window.Redraw = false;
        wait = result is null ? Wait.List : Wait.None;
    }

    // charhlp.pas:PrintCreatureMessage(current, message, 10, True): the name and the message, a pause, and the window cleared.
    private void Message(IndexedCanvas canvas, string message)
    {
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        panel.DisplayCreatureName(canvas, host.Member, 1, 18, false, InterfaceState.Camping);
        new MessageWindow(text).Print(canvas, 1, 19, 38, 22, LightGreen, 0, true, message);
        pause.TextDelay = host.TextDelay;
        pause.PauseOnly();
        clearAfterPause = true;
        wait = Wait.Pause;
    }

    // charhlp.pas:PrintBottomLine.
    private void BottomLine(IndexedCanvas canvas, string message)
    {
        pause.TextDelay = host.TextDelay;
        PartyRosterPanel.PrintBottomLine(canvas, pause, message);
        wait = Wait.Pause;
    }

    private void AskScribe(IndexedCanvas canvas)
    {
        menu.OpenYesNo(canvas, ScribeConfirm, 0);
        wait = Wait.Question;
    }

    // camp.pas:CampMemorizeMenu.
    private IEnumerable<bool> MemorizeFlow(IndexedCanvas canvas)
    {
        if (host.MemorizeRefusal() is { } refusal)
        {
            Message(canvas, refusal);
            yield return true;
            yield break;
        }
        var done = false;
        var redraw = true;
        special = false;
        if (BeginList(canvas, SpellPreparationList.PendingMemorized, 5))
        {
            yield return true;
        }
        if (rows is null)
        {
            redraw = false;
        }
        else if (picked is null)
        {
            host.ResetMemorize();
        }
        else
        {
            done = true;
        }
        index = -1;
        while (!done)
        {
            if (!host.DrawSlots(canvas, text))
            {
                Message(canvas, CannotMemorize);
                yield return true;
                break;
            }
            if (BeginList(canvas, SpellPreparationList.Known, 2))
            {
                yield return true;
            }
            redraw = true;
            if (picked is not { } entry)
            {
                done = true;
            }
            else if (host.Memorize(entry) is { } gift)
            {
                special = gift;
            }
        }
        if (index != -1)
        {
            index = -1;
            if (BeginList(canvas, SpellPreparationList.PendingMemorized, 5))
            {
                yield return true;
            }
            if (rows is not null && picked is null)
            {
                host.ResetMemorize();
            }
        }
        NeedsRedraw = redraw;
    }

    // camp.pas:CampScribeMenu.
    private IEnumerable<bool> ScribeFlow(IndexedCanvas canvas)
    {
        if (host.ScribeRefusal() is { } refusal)
        {
            Message(canvas, refusal);
            yield return true;
            yield break;
        }
        var done = false;
        var redraw = true;
        if (BeginList(canvas, SpellPreparationList.PendingScribed, 0))
        {
            yield return true;
        }
        if (rows is null)
        {
            redraw = false;
        }
        else
        {
            AskScribe(canvas);
            yield return true;
            if (yes)
            {
                done = true;
            }
            else
            {
                host.ResetScribe();
            }
        }
        index = -1;
        while (!done)
        {
            if (BeginList(canvas, SpellPreparationList.Scrolls, 3))
            {
                yield return true;
            }
            if (picked is not { } entry)
            {
                done = true;
                if (rows is null)
                {
                    Message(canvas, NoCopyable);
                    yield return true;
                }
                else
                {
                    redraw = true;
                }
                continue;
            }
            redraw = true;
            if (host.Scribe(entry) is { } why)
            {
                BottomLine(canvas, why);
                yield return true;
            }
        }
        if (index != -1)
        {
            index = -1;
            if (BeginList(canvas, SpellPreparationList.PendingScribed, 0))
            {
                yield return true;
            }
            if (rows is not null)
            {
                AskScribe(canvas);
                yield return true;
                if (!yes)
                {
                    host.ResetScribe();
                }
            }
        }
        NeedsRedraw = redraw;
    }
}
