using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// camp.pas:CampMagicMenu (671-698), CampMemorizeMenu (433-487) and CampScribeMenu (489-570), with viewchar.pas:SpellMenu (1141-1170)
/// and magic.pas:SpellSelection (554-). Each Pascal procedure waits on menus, so each is an iterator that yields at a wait and is
/// resumed by the answer.
/// </summary>

public sealed partial class CampMenu
{
    public const string MagicWords = "Cast Memorize Scribe Display Rest Exit";
    public const string ChooseSpellQuery = "Choose Spell:";
    public const string SpellsOkQuery = "spells OK? ";
    public const string KeepWord = "Keep";
    public const string MemorizeWord = "Memorize";
    public const string ScribeWord = "Scribe";
    public const string ScribeConfirm = "scribe these spells? ";
    public const string CannotMemorize = "cannot memorize any spells";
    public const string NoCopyable = "has no copyable scrolls";
    public const string AlreadyKnows = "you already know that spell";
    public const string AlreadyScribing = "you are already scribing that spell";
    public const string CannotScribe = "you can not scribe that spell";
    private const string ClericLabel = "    Cleric :";
    private const string DruidLabel = "     Druid :";
    private const string SpecialLabel = "   Special :";
    private const string MagicUserLabel = "Magic-User :";
    private const string BonusLabel = "Bonus      :";
    private static readonly string[] SlotLabels = [ClericLabel, DruidLabel, SpecialLabel, MagicUserLabel];
    private static readonly string[] ListHeadings =
        ["in Memory", "in Grimoire", "on Scroll", "on Scrolls", "to Choose", "to Memorize", "to Scribe"];

    private readonly MessagePause pause = new(text);
    private readonly MenuClickContext verticalClick = new() { Interface = InterfaceState.Camping };
    private VerticalMenuView? verticalView;
    private VerticalMenuView vertical => verticalView ??= new VerticalMenuView(text, menu, verticalClick);
    private IEnumerator<bool>? flow;
    private SpellList? list;
    private int spellIndex = -1;
    private int? currentScrollIndex;
    private int spellTop;
    private byte pickedSpell;
    private bool listNotEmpty;
    private bool questionYes;
    private int bonusSlots;
    private SpellMenuState spellMenu;

    private readonly record struct SpellMenuState(int SelectionType, bool Redraw, bool AllowExit, int ChoiceCount, int Rows, string Query, string Words);

    /// <summary>True when a flow has finished and wants the whole interface drawn again (CharHlp.DisplayNoncombatInterface).</summary>
    public bool RedrawRequested { get; private set; }

    public void TakeRedraw() => RedrawRequested = false;

    private void OpenMagic(IndexedCanvas canvas)
    {
        mode = Mode.Magic;
        menu.Menu.EnableChoices(5);
        // camp.pas:671-700 CampMagicMenu: the highlighted choice is kept (savedChoice) while the menu is open, through a changed
        // character, a spell menu or a rest.
        menu.Menu.SelectedChoice = magicChoice;
        menu.Open(canvas, "", MagicWords);
    }

    private int magicChoice = 1;

    private void MagicAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        magicChoice = menu.Menu.SelectedChoice;
        if (extended)
        {
            if (answer == Escape)
            {
                Reopen(canvas);
                return;
            }
            SelectAdjacent(canvas, answer);
            OpenMagic(canvas);
            return;
        }
        switch (answer)
        {
            case 0:
                StartFlow(canvas, CastFlow(canvas));
                break;
            case 1:
                StartFlow(canvas, MemorizeFlow(canvas));
                break;
            case 2:
                StartFlow(canvas, ScribeFlow(canvas));
                break;
            case 5:
                Reopen(canvas);
                break;
            case 3:
                StartDisplay(canvas);
                break;
            case 4:
                StartRest(canvas, Mode.Magic);
                break;
            default:
                OpenMagic(canvas);
                break;
        }
    }

    // camp.pas:572-667 CampDisplayMenu: the spell effects on each member, in a framed list; any end of the list redraws the interface.
    private void StartDisplay(IndexedCanvas canvas)
    {
        var rows = CampRules.SpellEffectRows(state.Party).Select(r => new VerticalMenuRow(r.Text, r.Heading)).ToArray();
        frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);
        menu.Menu.EnableChoices(0);
        menu.Menu.SelectedChoice = 1;
        mode = Mode.Display;
        // The source passes -1 as the highest choice and 1 for redraw; the list has an Exit.
        var immediate = vertical.Open(canvas, "", "", rows, 1, 4, 38, 22, true, -1, 0, 0, true);
        if (immediate is not null)
        {
            DisplayDone();
        }
    }

    private void DisplayDone()
    {
        RedrawRequested = true;
        afterRedraw = OpenMagic;
        mode = Mode.Pause;
    }

    private void StartFlow(IndexedCanvas canvas, IEnumerable<bool> steps)
    {
        flow = steps.GetEnumerator();
        Resume(canvas);
    }

    // Runs the flow to its next wait; at its end the magic menu comes back.
    private void Resume(IndexedCanvas canvas)
    {
        if (flow is not null && flow.MoveNext())
        {
            return;
        }
        flow = null;
        var next = flowEnd ?? OpenMagic;
        flowEnd = null;
        if (RedrawRequested)
        {
            // CharHlp.DisplayNoncombatInterface: the host draws the interface; the menu follows it.
            afterRedraw = next;
            mode = Mode.Pause;
            return;
        }
        next(canvas);
    }

    /// <summary>The host has redrawn the interface after <see cref="RedrawRequested"/>: the magic menu comes back.</summary>
    public void InterfaceRedrawn(IndexedCanvas canvas)
    {
        RedrawRequested = false;
        var next = afterRedraw ?? OpenMagic;
        afterRedraw = null;
        next(canvas);
    }

    private Action<IndexedCanvas>? afterRedraw;

    // Where a finished flow goes on; the magic menu unless a flow of another menu says otherwise.
    private Action<IndexedCanvas>? flowEnd;

    /// <summary>Time passes: a message's pause runs out.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        if (mode is Mode.Resting or Mode.Messages)
        {
            AdvanceRest(canvas, elapsedMilliseconds);
            return;
        }
        if (mode != Mode.Pause || flow is null || RedrawRequested)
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
            PartyPanel.ClearMessageWindow(canvas, state.Interface);
        }
        Resume(canvas);
    }

    private void Question(IndexedCanvas canvas, byte answer)
    {
        questionYes = answer == 0;
        Resume(canvas);
    }

    private void SpellPicked(IndexedCanvas canvas, VerticalMenuResult result)
    {
        if (result.Key != 0 && result.Key != Escape)
        {
            // Another key: the source's repeat reopens the menu.
            OpenVertical(canvas);
            return;
        }
        spellIndex = vertical.Index;
        spellTop = vertical.Top;
        pickedSpell = 0;
        if (result.Key == 0 && result.Row is { } row && list is not null)
        {
            var count = list.Rows.Take(row).Count(r => !r.Heading);
            pickedSpell = list.EntrySpellIds[count];
        }
        mode = Mode.Magic;
        Resume(canvas);
    }

    // viewchar.pas:SpellMenu and magic.pas:SpellSelection up to the menu. Returns true when it waits for the player.
    private bool BeginSpellMenu(IndexedCanvas canvas, SpellRules.ListMode listMode, int selectionType)
    {
        var generated = SpellRules.GenerateSpellList(state.Current!, listMode, state.Interface == InterfaceState.InCombat, state.BaseItems!, currentScrollIndex);
        state.Current = generated.Character;
        list = generated.List;
        pickedSpell = 0;
        listNotEmpty = list is not null;
        if (list is null)
        {
            return false;
        }
        if (spellIndex < 0 || selectionType == 1)
        {
            if (selectionType == 2)
            {
                frames.DrawMemorizeFrame(canvas, state.MoonPhases);
            }
            else
            {
                frames.DrawTitleInset(canvas, state.MoonPhases);
            }
        }
        var name = state.Current!;
        panel.DisplayCreatureName(canvas, name, 1, 1, true, state.Interface);
        text.DisplayString(canvas, name.Identity.Name.Length + 4, 1, LightGreen, 0, "Spells " + ListHeadings[(int)listMode]);
        // magic.pas:SpellSelection, 554-585.
        var query = ChooseSpellQuery;
        var words = "";
        var rows = 22;
        var choiceCount = 0;
        var redraw = false;
        switch (selectionType)
        {
            case 1:
                words = "Cast";
                break;
            case 2:
                words = MemorizeWord;
                rows = 15;
                redraw = specialSelection;
                break;
            case 3:
                words = ScribeWord;
                break;
            case 4:
                words = "Learn";
                break;
            case 5:
                query = SpellsOkQuery;
                words = KeepWord;
                break;
            default:
                choiceCount = -1;
                query = "";
                break;
        }
        if (spellIndex < 0)
        {
            redraw = true;
            spellIndex = 0;
            spellTop = 0;
        }
        if (selectionType is 4 or 1)
        {
            redraw = true;
        }
        spellMenu = new SpellMenuState(selectionType, redraw, selectionType != 4, choiceCount, rows, query, words);
        menu.Menu.EnableChoices(0);
        mode = Mode.Spell;
        OpenVertical(canvas);
        return mode == Mode.Spell;
    }

    private bool specialSelection;
    private bool clearAfterPause;

    private void OpenVertical(IndexedCanvas canvas)
    {
        var rows = list!.Rows.Select(r => new VerticalMenuRow(r.Name, r.Heading)).ToArray();
        menu.Menu.SelectedChoice = 1;
        var result = vertical.Open(
            canvas, spellMenu.Query, spellMenu.Words, rows, 1, 5, 38, spellMenu.Rows, spellMenu.AllowExit, spellMenu.ChoiceCount,
            spellTop, spellIndex, spellMenu.Redraw);
        spellMenu = spellMenu with { Redraw = false };
        if (result is not null)
        {
            mode = Mode.Magic;
        }
    }

    // charhlp.pas:PrintCreatureMessage(current, message, 10, True): the name and the message, a pause, and the window cleared.
    private void BeginMessage(IndexedCanvas canvas, string message, bool wait = true) =>
        BeginMessage(canvas, state.Current!, message, wait);

    private void BeginMessage(IndexedCanvas canvas, DeathKnightsCharacter who, string message, bool wait = true)
    {
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        panel.DisplayCreatureName(canvas, who, 1, 18, false, state.Interface);
        var window = new MessageWindow(text);
        window.Print(canvas, 1, 19, 38, 22, LightGreen, 0, true, message);
        if (!wait)
        {
            return;
        }
        pause.TextDelay = state.TextDelay;
        pause.PauseOnly();
        clearAfterPause = true;
        mode = Mode.Pause;
    }

    // charhlp.pas:PrintBottomLine.
    private void BeginBottomLine(IndexedCanvas canvas, string message)
    {
        pause.TextDelay = state.TextDelay;
        PartyPanel.PrintBottomLine(canvas, pause, message);
        mode = Mode.Pause;
    }

    // camp.pas:301-386 DisplaySpellSlots: the free slots in the message area.
    private bool DisplaySlots(IndexedCanvas canvas)
    {
        var character = state.Current!;
        if (character.Spells is null)
        {
            return false;
        }
        var phase = character.Identity.RobeOrder > 0 ? state.RobeMoonPhase(character.Identity.RobeOrder) : (byte)0;
        var slots = CampRules.DisplaySpellSlots(character, phase);
        bonusSlots = slots.BonusSlots;
        if (!slots.Any)
        {
            return false;
        }
        CanvasText.ClearRect(canvas, 1, 18, 38, 21);
        var row = 1;
        for (var type = 0; type < 4; type++)
        {
            if (!slots.Available[type])
            {
                continue;
            }
            text.DisplayString(canvas, 1, row + 17, LightGreen, 0, SlotLabels[type]);
            var column = 13;
            for (var level = 0; level < 8; level++)
            {
                text.DisplayString(canvas, column + 1, row + 17, LightGreen, 0, slots.Text[type][level]);
                column += 3;
            }
            row++;
        }
        if (bonusSlots > 0)
        {
            text.DisplayString(canvas, 1, row + 17, LightGreen, 0, BonusLabel);
            text.DisplayString(canvas, 14, row + 17, LightGreen, 0, bonusSlots.ToString());
        }
        return true;
    }

    // camp.pas:433-487 CampMemorizeMenu.
    private IEnumerable<bool> MemorizeFlow(IndexedCanvas canvas)
    {
        var character = state.Current;
        if (character?.Spells is null)
        {
            if (character is not null)
            {
                BeginMessage(canvas, CannotMemorize);
                yield return true;
            }
            yield break;
        }
        if (CampRules.CanDoSpellActivity(character, SpellActivity.Memorize, state.AntiMagic) is { } refusal)
        {
            BeginMessage(canvas, refusal);
            yield return true;
            yield break;
        }
        var done = false;
        var redraw = true;
        spellIndex = -1;
        specialSelection = false;
        if (BeginSpellMenu(canvas, SpellRules.ListMode.Pending, 5))
        {
            yield return true;
        }
        if (listNotEmpty)
        {
            if (pickedSpell == 0)
            {
                CampRules.ResetMemorize(state.Current!);
            }
            else
            {
                done = true;
            }
        }
        else
        {
            redraw = false;
        }
        spellIndex = -1;
        while (!done)
        {
            var any = DisplaySlots(canvas);
            done = !any;
            if (done)
            {
                BeginMessage(canvas, CannotMemorize);
                yield return true;
                break;
            }
            if (BeginSpellMenu(canvas, SpellRules.ListMode.Known, 2))
            {
                yield return true;
            }
            redraw = true;
            if (pickedSpell == 0)
            {
                done = true;
            }
            else
            {
                var current = state.Current!;
                if (CampRules.TryMemorize(current, pickedSpell, bonusSlots, out var special))
                {
                    specialSelection = special;
                }
            }
        }
        if (spellIndex != -1)
        {
            spellIndex = -1;
            if (BeginSpellMenu(canvas, SpellRules.ListMode.Pending, 5))
            {
                yield return true;
            }
            if (listNotEmpty && pickedSpell == 0)
            {
                CampRules.ResetMemorize(state.Current!);
            }
        }
        RedrawRequested = redraw;
    }

    // camp.pas:489-570 CampScribeMenu.
    private IEnumerable<bool> ScribeFlow(IndexedCanvas canvas)
    {
        var character = state.Current;
        if (character is null)
        {
            yield break;
        }
        if (CampRules.CanDoSpellActivity(character, SpellActivity.Scribe, state.AntiMagic) is { } refusal)
        {
            BeginMessage(canvas, refusal);
            yield return true;
            yield break;
        }
        var done = false;
        var redraw = true;
        spellIndex = -1;
        if (BeginSpellMenu(canvas, SpellRules.ListMode.MarkedScrolls, 0))
        {
            yield return true;
        }
        if (listNotEmpty)
        {
            menu.OpenYesNo(canvas, ScribeConfirm, 0);
            mode = Mode.Question;
            yield return true;
            if (!questionYes)
            {
                CampRules.ResetScribe(state.Current!);
            }
            else
            {
                done = true;
            }
        }
        else
        {
            redraw = false;
        }
        spellIndex = -1;
        while (!done)
        {
            if (BeginSpellMenu(canvas, SpellRules.ListMode.AllScrolls, 3))
            {
                yield return true;
            }
            if (pickedSpell == 0)
            {
                done = true;
                if (!listNotEmpty)
                {
                    BeginMessage(canvas, NoCopyable);
                    yield return true;
                }
                else
                {
                    redraw = true;
                }
                continue;
            }
            redraw = true;
            var current = state.Current!;
            var result = CampRules.TryMarkScribe(current, pickedSpell);
            string? message = result switch
            {
                ScribeResult.AlreadyKnown => AlreadyKnows,
                ScribeResult.AlreadyScribing => AlreadyScribing,
                ScribeResult.CannotScribe => CannotScribe,
                _ => null,
            };
            if (message is not null)
            {
                BeginBottomLine(canvas, message);
                yield return true;
            }
        }
        if (spellIndex != -1)
        {
            spellIndex = -1;
            if (BeginSpellMenu(canvas, SpellRules.ListMode.MarkedScrolls, 0))
            {
                yield return true;
            }
            if (listNotEmpty)
            {
                menu.OpenYesNo(canvas, ScribeConfirm, 0);
                mode = Mode.Question;
                yield return true;
                if (!questionYes)
                {
                    CampRules.ResetScribe(state.Current!);
                }
            }
        }
        RedrawRequested = redraw;
    }
}
