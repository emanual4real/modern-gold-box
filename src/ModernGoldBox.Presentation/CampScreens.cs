using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>What the shared camp screens need from a game's camp.</summary>
public interface ICampScreensHost : ICampMagicHost
{
    /// <summary>What Rest and Fix read and change.</summary>
    IRestScreenHost RestHost { get; }

    /// <summary>Called before Rest or Fix opens, so the host can read the party and clock.</summary>
    void PrepareRest();
}

/// <summary>What the camp's screens leave to the game.</summary>
public enum CampScreenResult
{
    /// <summary>A shared screen is still up.</summary>
    Stay,

    /// <summary>
    /// Save: the host runs what comes before the slot question, then calls <see cref="CampScreens.OpenSaveSlots"/>.
    /// </summary>
    Save,

    /// <summary>
    /// A slot was picked (<see cref="CampScreens.SaveSlot"/>): the host saves the game, then calls
    /// <see cref="CampScreens.OpenQuit"/>.
    /// </summary>
    SaveSlot,

    View,

    /// <summary>Alter's Icon: the host runs its icon editor, then calls <see cref="CampScreens.OpenAlter"/>.</summary>
    Icon,

    /// <summary>Exit or Escape on the camp menu.</summary>
    Exit,

    /// <summary>Quit to DOS answered yes, after a save or on Drop of the only member.</summary>
    Quit,

    /// <summary>An encounter interrupted a rest: the camp is left.</summary>
    Interrupted,
}

/// <summary>Which of the camp's screens is up, for a host that draws around it.</summary>
public enum CampShown
{
    Commands,
    Magic,
    Alter,
    Rest,
    Cast,
    Preparation,
    Display,

    /// <summary>The slot question of Save.</summary>
    SaveSlot,

    /// <summary>"Quit to DOS" after a save.</summary>
    Quit,

    /// <summary>A screen has ended and waits for the interface to be drawn.</summary>
    Redraw,
}

/// <summary>
/// The camp's menus and the screens under them that every game shares (camp.pas:CampMainMenu, DKK 1295-1357, CoK 1132-1199): Magic, Rest,
/// Alter, Fix and the questions of Save. The writing of the save, View and Icon are the game's. The host feeds it keys, clicks and time, and draws the interface when
/// <see cref="RedrawRequested"/> asks, then calls <see cref="InterfaceRedrawn"/>.
/// </summary>
public sealed class CampScreens(
    CanvasText text, HorizontalMenuView menu, PartyRosterPanel panel, ICampPartyState state, ICampScreensHost host)
{
    // DECIDED (user, 2026-12-24, CA-10): DKK's wording for both games (CoK camp.pas:1147 'The party makes camp...', DKK
    // camp.pas:1311, gdconsts.pas:629).
    public const string PartyMakesCamp = "the party makes camp";

    public const string QuitToDos = "Quit to DOS ";

    private const byte LightGreen = 10;

    private enum Screen
    {
        Commands,
        Magic,
        Alter,
        Rest,
        SaveSlot,
        Quit,

        /// <summary>A rest ended; its menu follows the host's redraw.</summary>
        Redraw,
    }

    private readonly CampCommandMenu commands = new(menu, panel, state);
    private readonly CampMagicScreens magic = new(text, menu, panel, state, host);
    private readonly CampAlterMenu alter = new(text, menu, panel, state);
    private RestScreen? rest;
    private Screen screen;
    private bool restFromMagic;
    private bool fixing;
    private bool redraw;

    /// <summary>The Rest and Fix screen.</summary>
    public RestScreen Rest => rest ??= new RestScreen(text, panel, host.RestHost);

    /// <summary>The Memorize or Scribe screen while it is up.</summary>
    public SpellPreparationScreen? Preparation => magic.Preparation;

    public CampShown Shown => screen switch
    {
        Screen.Commands => CampShown.Commands,
        Screen.Magic => magic.Shown,
        Screen.Alter => CampShown.Alter,
        Screen.Rest => CampShown.Rest,
        Screen.SaveSlot => CampShown.SaveSlot,
        Screen.Quit => CampShown.Quit,
        _ => CampShown.Redraw,
    };

    /// <summary>The camp menu's word last chosen or highlighted.</summary>
    public CampCommandChoice CommandWord => commands.Word;

    /// <summary>True when the interface is to be drawn again (CharHlp.DisplayNoncombatInterface).</summary>
    public bool RedrawRequested => screen == Screen.Magic ? magic.RedrawRequested : redraw;

    /// <summary>True while one of the menus beside the party list, Rest or a question of Save is up.</summary>
    public bool ShowsParty => screen is Screen.Commands or Screen.Alter or Screen.Rest or Screen.SaveSlot or Screen.Quit || (screen == Screen.Magic && magic.OnMenu);

    /// <summary>
    /// True while a menu that plays the camp picture waits (DKK camp.pas:682, 772, 832, 859, 890 and 1319, saveload.pas:887). Rest
    /// (gametime.pas:270) and the quit question (menucore.pas:1002) do not.
    /// </summary>
    public bool AnimatesPicture => screen is Screen.Commands or Screen.Alter or Screen.SaveSlot || (screen == Screen.Magic && magic.OnMenu);

    /// <summary>
    /// Enters camp: the message window is cleared, the heading is written once, and the camp menu opens with its first word
    /// selected (camp.pas CoK 1145-1147, DKK 1309-1311).
    /// </summary>
    public void Begin(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        text.DisplayString(canvas, 1, 18, LightGreen, 0, PartyMakesCamp);
        screen = Screen.Commands;
        redraw = false;
        commands.Begin(canvas);
    }

    /// <summary>The camp menu again, on the word last chosen.</summary>
    public void Open(IndexedCanvas canvas)
    {
        screen = Screen.Commands;
        redraw = false;
        commands.Open(canvas);
    }

    public void OpenAlter(IndexedCanvas canvas)
    {
        screen = Screen.Alter;
        redraw = false;
        alter.Open(canvas);
    }

    /// <summary>The slot picked, after <see cref="CampScreenResult.SaveSlot"/>.</summary>
    public char SaveSlot { get; private set; }

    /// <summary>"save which game: " and the letters A to J.</summary>
    public void OpenSaveSlots(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        screen = Screen.SaveSlot;
        redraw = false;
        CampSlotMenu.OpenSave(menu, canvas);
    }

    /// <summary>
    /// "Quit to DOS ", which every source asks after SaveGame, whether or not it saved (CoK camp.pas:1169, DKK
    /// camp.pas:1338, PoR OVL15.PAS:885). No is highlighted.
    /// </summary>
    public void OpenQuit(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        screen = Screen.Quit;
        redraw = false;
        menu.OpenYesNo(canvas, QuitToDos, 1);
    }

    public CampScreenResult PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        switch (screen)
        {
            case Screen.Commands:
                return menu.PressKey(canvas, key, extended) is { } word
                    ? CommandAnswer(canvas, word, menu.Menu.ExtendedKey)
                    : CampScreenResult.Stay;
            case Screen.Alter:
                return menu.PressKey(canvas, key, extended) is { } answer
                    ? AlterAnswer(canvas, answer, menu.Menu.ExtendedKey)
                    : CampScreenResult.Stay;
            case Screen.SaveSlot:
                return menu.PressKey(canvas, key, extended) is { } slot
                    ? SlotAnswer(canvas, slot, menu.Menu.ExtendedKey)
                    : CampScreenResult.Stay;
            case Screen.Quit:
                return menu.PressKey(canvas, key, extended) is { } quit
                    ? QuitAnswer(canvas, quit, menu.Menu.ExtendedKey)
                    : CampScreenResult.Stay;
            case Screen.Magic:
                return MagicAnswer(canvas, magic.PressKey(canvas, key, extended));
            case Screen.Rest:
                Rest.PressKey(canvas, key, extended);
                return RestAnswered(canvas);
            default:
                return CampScreenResult.Stay;
        }
    }

    /// <summary>A click at a character cell; on the camp, Magic and Alter menus, a click on the party list picks that member.</summary>
    public CampScreenResult PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(context);
        switch (screen)
        {
            case Screen.Commands:
                AllowPartyClicks(context);
                if (menu.PressClick(canvas, column, row, context) is not { } click)
                {
                    break;
                }
                if (click.PartyIndex is { } member)
                {
                    panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, false, state.Interface, false);
                    state.SelectMember(member);
                    panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, true, state.Interface, false);
                    commands.Open(canvas);
                    break;
                }
                return CommandAnswer(canvas, click.Value, click.Extended);
            case Screen.Alter:
                AllowPartyClicks(context);
                if (menu.PressClick(canvas, column, row, context) is not { } answer)
                {
                    break;
                }
                return answer.PartyIndex is { } clicked
                    ? Outcome(canvas, alter.ClickMember(canvas, clicked))
                    : AlterAnswer(canvas, answer.Value, answer.Extended);
            case Screen.SaveSlot:
                return menu.PressClick(canvas, column, row, context) is { PartyIndex: null } slot
                    ? SlotAnswer(canvas, slot.Value, slot.Extended)
                    : CampScreenResult.Stay;
            case Screen.Quit:
                return menu.PressClick(canvas, column, row, context) is { PartyIndex: null } quit
                    ? QuitAnswer(canvas, quit.Value, quit.Extended)
                    : CampScreenResult.Stay;
            case Screen.Magic:
                return MagicAnswer(canvas, magic.PressClick(canvas, column, row, context));
            case Screen.Rest:
                Rest.PressClick(canvas, column, row, context);
                return RestAnswered(canvas);
        }
        return CampScreenResult.Stay;
    }

    /// <summary>Time passes: a message's pause runs out, or a rest goes on.</summary>
    public CampScreenResult Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        switch (screen)
        {
            case Screen.Magic:
                magic.Advance(canvas, elapsedMilliseconds);
                break;
            case Screen.Alter:
                alter.Advance(canvas, elapsedMilliseconds);
                break;
            case Screen.Rest:
                Rest.Advance(canvas, elapsedMilliseconds);
                return RestAnswered(canvas);
        }
        return CampScreenResult.Stay;
    }

    /// <summary>The host has drawn the interface after <see cref="RedrawRequested"/>.</summary>
    public void InterfaceRedrawn(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (screen == Screen.Magic)
        {
            magic.InterfaceRedrawn(canvas);
            return;
        }
        redraw = false;
        if (screen != Screen.Redraw)
        {
            return;
        }
        if (restFromMagic)
        {
            screen = Screen.Magic;
            magic.Open(canvas);
        }
        else
        {
            Open(canvas);
        }
    }

    private CampScreenResult CommandAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        switch (commands.Answer(canvas, answer, extended))
        {
            case CampCommandChoice.Save:
                return CampScreenResult.Save;
            case CampCommandChoice.View:
                return CampScreenResult.View;
            case CampCommandChoice.Magic:
                screen = Screen.Magic;
                magic.Begin(canvas);
                break;
            case CampCommandChoice.Rest:
                return StartRest(canvas, fromMagic: false);
            case CampCommandChoice.Alter:
                OpenAlter(canvas);
                break;
            case CampCommandChoice.Fix:
                return StartFix(canvas);
            case CampCommandChoice.Exit:
                return CampScreenResult.Exit;
        }
        return CampScreenResult.Stay;
    }

    // saveload.pas:SaveGame: Escape leaves without saving, and the camp asks the quit question all the same; any other
    // extended key asks again.
    private CampScreenResult SlotAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        var letter = CampSlotMenu.Answer(answer, extended, out var leave);
        if (leave)
        {
            OpenQuit(canvas);
            return CampScreenResult.Stay;
        }
        if (letter is not { } chosen)
        {
            CampSlotMenu.OpenSave(menu, canvas);
            return CampScreenResult.Stay;
        }
        SaveSlot = chosen;
        return CampScreenResult.SaveSlot;
    }

    private CampScreenResult QuitAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        if (extended)
        {
            // menucore.pas:742-752: Escape or an arrow asks again.
            menu.OpenYesNo(canvas, QuitToDos, 1);
            return CampScreenResult.Stay;
        }
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        if (answer == 0)
        {
            return CampScreenResult.Quit;
        }
        Open(canvas);
        return CampScreenResult.Stay;
    }

    private CampScreenResult MagicAnswer(IndexedCanvas canvas, CampMagicResult result)
    {
        switch (result)
        {
            case CampMagicResult.Exit:
                Open(canvas);
                break;
            case CampMagicResult.Rest:
                return StartRest(canvas, fromMagic: true);
        }
        return CampScreenResult.Stay;
    }

    // menucore.pas:HandlePartyClick: the party list's rows start at 4.
    private void AllowPartyClicks(MenuClickContext context)
    {
        context.PartyCount = state.Party.Count;
        context.CurrentIndex = state.CurrentIndex;
        context.PartyPanel = (17, 38, 4, 3 + state.Party.Count);
    }

    private CampScreenResult AlterAnswer(IndexedCanvas canvas, byte answer, bool extended) =>
        Outcome(canvas, alter.Answer(canvas, answer, extended));

    private CampScreenResult Outcome(IndexedCanvas canvas, CampAlterOutcome outcome)
    {
        switch (outcome)
        {
            case CampAlterOutcome.Exit:
                Open(canvas);
                break;
            case CampAlterOutcome.Icon:
                return CampScreenResult.Icon;
            case CampAlterOutcome.Quit:
                return CampScreenResult.Quit;
        }
        return CampScreenResult.Stay;
    }

    // camp.pas:390-411 RestForSpellPrep: the Magic menu's Rest keeps that menu's highlight in both sources.
    private CampScreenResult StartRest(IndexedCanvas canvas, bool fromMagic)
    {
        host.PrepareRest();
        restFromMagic = fromMagic;
        fixing = false;
        screen = Screen.Rest;
        Rest.OpenRest(canvas, fromMagic ? 5 : 1);
        return CampScreenResult.Stay;
    }

    // camp.pas:926-1293 CampFixMenu.
    private CampScreenResult StartFix(IndexedCanvas canvas)
    {
        host.PrepareRest();
        restFromMagic = false;
        fixing = true;
        screen = Screen.Rest;
        Rest.OpenFix(canvas);
        return RestAnswered(canvas);
    }

    // After a key, a click or time: the camp takes over once the rest screen has closed.
    private CampScreenResult RestAnswered(IndexedCanvas canvas)
    {
        if (Rest.IsOpen)
        {
            return CampScreenResult.Stay;
        }
        if (Rest.Interrupted)
        {
            return CampScreenResult.Interrupted;
        }
        if (fixing)
        {
            Open(canvas);
        }
        else
        {
            // camp.pas:408-410: the party is redrawn.
            screen = Screen.Redraw;
            redraw = true;
        }
        return CampScreenResult.Stay;
    }
}
