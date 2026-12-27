using Krynn.Core.Magic;
using ModernGoldBox.Core.Characters;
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
    public const string MagicWords = ModernGoldBox.Presentation.CampMagicMenu.Words;
    private const string ChooseSpellQuery = SpellPreparationScreen.ChooseSpellQuery;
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
    private SpellPreparationScreen? preparation;

    private DkkFrames Frm => frames;
    private int bonusSlots;
    private SpellMenuState spellMenu;

    private readonly record struct SpellMenuState(int SelectionType, bool Redraw, bool AllowExit, int ChoiceCount, int Rows, string Query, string Words);

    /// <summary>True when a flow has finished and wants the whole interface drawn again (CharHlp.DisplayNoncombatInterface).</summary>
    public bool RedrawRequested { get; private set; }

    public void TakeRedraw() => RedrawRequested = false;

    private void OpenMagic(IndexedCanvas canvas)
    {
        mode = Mode.Magic;
        magic.Open(canvas);
    }

    private void MagicAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        switch (magic.Answer(canvas, answer, extended))
        {
            case CampMagicChoice.Cast:
                StartFlow(canvas, CastFlow(canvas));
                break;
            case CampMagicChoice.Memorize:
                StartPreparation(canvas, false);
                break;
            case CampMagicChoice.Scribe:
                StartPreparation(canvas, true);
                break;
            case CampMagicChoice.Exit:
                Reopen(canvas);
                break;
            case CampMagicChoice.Display:
                StartDisplay(canvas);
                break;
            case CampMagicChoice.Rest:
                StartRest(canvas, Mode.Magic);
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
        ShowChangedParty(canvas);
        if (mode == Mode.Rest)
        {
            rest!.Advance(canvas, elapsedMilliseconds);
            RestAnswered(canvas);
            return;
        }
        if (mode == Mode.Treasure)
        {
            if (TreasureMenus.ShowingMessage)
            {
                TreasureMenus.Advance(canvas, elapsedMilliseconds);
                TreasureAnswered(canvas);
            }
            return;
        }
        if (mode == Mode.Preparation)
        {
            preparation!.Advance(canvas, elapsedMilliseconds);
            PreparationAnswered(canvas);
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
            frames.DrawTitleInset(canvas, state.MoonPhases);
        }
        var name = state.Current!;
        panel.DisplayCreatureName(canvas, name, 1, 1, true, state.Interface);
        text.DisplayString(canvas, name.Identity.Name.Length + 4, 1, LightGreen, 0, "Spells " + ListHeadings[(int)listMode]);
        // magic.pas:SpellSelection, 554-585.
        var query = ChooseSpellQuery;
        var words = "";
        var choiceCount = 0;
        var redraw = false;
        switch (selectionType)
        {
            case 1:
                words = "Cast";
                break;
            case 4:
                words = "Learn";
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
        spellMenu = new SpellMenuState(selectionType, redraw, selectionType != 4, choiceCount, 22, query, words);
        menu.Menu.EnableChoices(0);
        mode = Mode.Spell;
        OpenVertical(canvas);
        return mode == Mode.Spell;
    }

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

    private void StartPreparation(IndexedCanvas canvas, bool scribe)
    {
        // camp.pas:435 and 500: with no member there is nothing to do.
        if (state.Current is null)
        {
            OpenMagic(canvas);
            return;
        }
        preparation = new SpellPreparationScreen(text, panel, new PreparationHost(this));
        mode = Mode.Preparation;
        if (scribe)
        {
            preparation.OpenScribe(canvas);
        }
        else
        {
            preparation.OpenMemorize(canvas);
        }
        PreparationAnswered(canvas);
    }

    // After a key, a click or time: the menu closes once the shared screen is over.
    private void PreparationAnswered(IndexedCanvas canvas)
    {
        if (preparation is not { IsOpen: false } closed)
        {
            return;
        }
        preparation = null;
        if (closed.NeedsRedraw)
        {
            RedrawRequested = true;
            afterRedraw = OpenMagic;
            mode = Mode.Pause;
            return;
        }
        OpenMagic(canvas);
    }

    private sealed class PreparationHost(CampMenu owner) : ISpellPreparationHost
    {
        private SpellList? list;

        private DeathKnightsCharacter Current => owner.St.Current!;

        public IPartyMember Member => Current;

        public byte TextDelay => owner.St.TextDelay;

        public string? MemorizeRefusal() => Current.Spells is null
            ? SpellPreparationScreen.CannotMemorize
            : CampRules.CanDoSpellActivity(Current, SpellActivity.Memorize, owner.St.AntiMagic);

        public string? ScribeRefusal() => CampRules.CanDoSpellActivity(Current, SpellActivity.Scribe, owner.St.AntiMagic);

        public IReadOnlyList<VerticalMenuRow>? List(SpellPreparationList kind)
        {
            var mode = kind switch
            {
                SpellPreparationList.PendingMemorized => SpellRules.ListMode.Pending,
                SpellPreparationList.Known => SpellRules.ListMode.Known,
                SpellPreparationList.PendingScribed => SpellRules.ListMode.MarkedScrolls,
                _ => SpellRules.ListMode.AllScrolls,
            };
            var generated = SpellRules.GenerateSpellList(
                Current, mode, owner.St.Interface == InterfaceState.InCombat, owner.St.BaseItems!, null);
            owner.St.Current = generated.Character;
            list = generated.List;
            return list?.Rows.Select(r => new VerticalMenuRow(r.Name, r.Heading)).ToArray();
        }

        public bool DrawSlots(IndexedCanvas canvas, CanvasText text) => owner.DisplaySlots(canvas);

        public void DrawListFrame(IndexedCanvas canvas, bool memorize)
        {
            if (memorize)
            {
                owner.Frm.DrawMemorizeFrame(canvas, owner.St.MoonPhases);
            }
            else
            {
                owner.Frm.DrawTitleInset(canvas, owner.St.MoonPhases);
            }
        }

        public bool? Memorize(int entry) =>
            CampRules.TryMemorize(Current, list!.EntrySpellIds[entry], owner.bonusSlots, out var special) ? special : null;

        public string? Scribe(int entry) => CampRules.TryMarkScribe(Current, list!.EntrySpellIds[entry]) switch
        {
            ScribeResult.AlreadyKnown => CampSpellRules.AlreadyKnows,
            ScribeResult.AlreadyScribing => CampSpellRules.AlreadyScribing,
            ScribeResult.CannotScribe => CampSpellRules.CannotScribe,
            _ => null,
        };

        public void ResetMemorize() => CampRules.ResetMemorize(Current);

        public void ResetScribe() => CampRules.ResetScribe(Current);
    }
}
