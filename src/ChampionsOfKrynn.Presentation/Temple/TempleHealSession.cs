using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items.Shop;
using ChampionsOfKrynn.Core.Temple;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Temple;

/// <summary>
/// The temple's Heal menu for the current character
/// (temple.pas:HealMenu, lines 355-409), with the ConfirmCureAnyway and
/// ConfirmCureCost prompts (lines 36-79). Payment comes from the
/// character's coins, else from the shared SHOP_TEMPLE pool.
/// </summary>
public sealed class TempleHealSession
{
    private const int TitleLength = 40;

    // gdconsts.pas:templeMenuItems[1..10]. HealMenu allocates only ten
    // list members (temple.pas, line 370), so the eleventh, "Exit", is
    // never listed and selection index 10 (line 401) is unreachable.
    private static readonly string[] ServiceNames =
    [
        "Cure Blindness",
        "Cure Disease",
        "Cure Light Wounds",
        "Cure Serious Wounds",
        "Cure Critical Wounds",
        "Heal",
        "Neutralize Poison",
        "Raise Dead",
        "Remove Curse",
        "Stone to Flesh",
    ];

    private readonly ShopSession money;
    private readonly TempleService service;
    private readonly Action<string> printBottomLine;
    private readonly double pauseSeconds;
    private readonly PresentationPause curedPause = new();
    private TempleServiceKind pending;
    private bool cureAnyway;

    /// <param name="money">The SHOP_TEMPLE pool and money commands.</param>
    /// <param name="printBottomLine">
    /// charhlp.pas:PrintBottomLine, for "Not enough money.".
    /// </param>
    /// <param name="pauseSeconds">
    /// textrend.pas:PauseOnly, for the "is cured." message.
    /// </param>
    public TempleHealSession(
        ShopSession money,
        Character character,
        TempleService service,
        Action<string> printBottomLine,
        double pauseSeconds)
    {
        this.money = money ?? throw new ArgumentNullException(nameof(money));
        Character = character ??
            throw new ArgumentNullException(nameof(character));
        this.service = service ??
            throw new ArgumentNullException(nameof(service));
        this.printBottomLine = printBottomLine ??
            throw new ArgumentNullException(nameof(printBottomLine));
        ArgumentOutOfRangeException.ThrowIfNegative(pauseSeconds);
        this.pauseSeconds = pauseSeconds;
    }

    /// <summary>GDVars.curChar when the Heal menu opened.</summary>
    public Character Character { get; }

    public TempleHealMode Mode { get; private set; } = TempleHealMode.List;

    public bool ExitRequested { get; private set; }

    /// <summary>
    /// The highlighted service. SOURCE DEFECT: temple.pas:HealMenu passes
    /// its local selectionIndex to MenuVertical uninitialized (lines 362
    /// and 386-387), so the first highlight depends on stack contents; the
    /// port starts on the first service.
    /// </summary>
    public int ListSelection { get; private set; }

    /// <summary>The highlighted command of the Heal/Exit row.</summary>
    public int ActionSelection { get; private set; }

    /// <summary>
    /// The highlighted Yes/No answer. menucore.pas:YesNoMenu, line 746,
    /// starts on No.
    /// </summary>
    public int YesNoSelection { get; private set; } = 1;

    /// <summary>Row 1, white (temple.pas, lines 384-385): a String[40].</summary>
    public string Title
    {
        get
        {
            var title = Character.Identity.Name + ", how can we help you?";
            return title.Length > TitleLength ? title[..TitleLength] : title;
        }
    }

    /// <summary>The list window: columns 2-38, rows 4-15 (line 386).</summary>
    public IReadOnlyList<string> Rows => ServiceNames;

    public IReadOnlyList<string> ActionOptions { get; } = ["Heal", "Exit"];

    public IReadOnlyList<string> YesNoOptions { get; } = ["Yes", "No"];

    /// <summary>The query before the bottom-row menu.</summary>
    public string Query => Mode switch
    {
        TempleHealMode.ConfirmAnyway => "cast cure anyway: ",
        TempleHealMode.ConfirmCost => "pay for cure ",
        _ => string.Empty,
    };

    public IReadOnlyList<string> CurrentOptions => Mode switch
    {
        TempleHealMode.List => ActionOptions,
        TempleHealMode.ConfirmAnyway or
        TempleHealMode.ConfirmCost => YesNoOptions,
        _ => [],
    };

    public int CurrentOptionSelection => Mode switch
    {
        TempleHealMode.List => ActionSelection,
        TempleHealMode.ConfirmAnyway or
        TempleHealMode.ConfirmCost => YesNoSelection,
        _ => 0,
    };

    /// <summary>
    /// The message window, or null when blank. A declined or unaffordable
    /// cure leaves its price showing: ConfirmCureCost clears the window
    /// only after a payment (temple.pas, lines 74-77).
    /// </summary>
    public TempleMessageWindow? Window { get; private set; }

    /// <summary>
    /// The name and hit points are shown on row 19 unless a creature message has that row.
    /// </summary>
    // DECIDED (user, 2026-12-26): temple.pas:HealMenu (CoK 355-409) shows no hit points; this is DKK's line (temple.pas:203-276 there).
    public bool ShowsHitPoints => Window?.CreatureName is null;

    /// <summary>True while "is cured." holds input (lines 76 and 987-989).</summary>
    public bool ShowingCured => Mode == TempleHealMode.Cured;

    /// <summary>The result of the last paid cure, for callers and tests.</summary>
    public TempleServiceResult? LastResult { get; private set; }

    public static string ServiceName(TempleServiceKind kind) =>
        ServiceNames[(int)kind];

    /// <summary>Advances the "is cured." pause; the window clears when it ends.</summary>
    public void Advance(double elapsedSeconds)
    {
        if (Mode == TempleHealMode.Cured &&
            curedPause.Advance(elapsedSeconds))
        {
            // charhlp.pas:ClearMessageWindow.
            Window = null;
            Mode = TempleHealMode.List;
        }
    }

    /// <summary>Left and Right: the bottom-row highlight, wrapping.</summary>
    public void MoveSelection(int amount)
    {
        switch (Mode)
        {
            case TempleHealMode.List:
                ActionSelection = SelectionCursor.Move(
                    ActionSelection,
                    amount,
                    ActionOptions.Count);
                break;
            case TempleHealMode.ConfirmAnyway:
            case TempleHealMode.ConfirmCost:
                YesNoSelection = SelectionCursor.Move(
                    YesNoSelection,
                    amount,
                    YesNoOptions.Count);
                break;
        }
    }

    /// <summary>
    /// Up and Down: the list highlight, wrapping within the page
    /// (menucore.pas:MenuVertical, MoveLine, lines 619-638). The ten
    /// services fit the twelve-row window, so the page is the list.
    /// </summary>
    public void MoveVertical(int amount)
    {
        if (Mode == TempleHealMode.List)
        {
            ListSelection = SelectionCursor.Move(
                ListSelection,
                amount,
                ServiceNames.Length);
        }
    }

    /// <summary>Enter: takes the highlighted bottom-row option.</summary>
    public void Activate()
    {
        switch (Mode)
        {
            case TempleHealMode.List:
                Choose(ActionOptions[ActionSelection][0]);
                break;
            case TempleHealMode.ConfirmAnyway:
            case TempleHealMode.ConfirmCost:
                Answer(YesNoSelection == 0);
                break;
        }
    }

    /// <summary>A letter key: the option whose hotkey it is.</summary>
    public bool ActivateHotkey(char key)
    {
        var upper = char.ToUpperInvariant(key);
        switch (Mode)
        {
            case TempleHealMode.List:
                var index = IndexOf(ActionOptions, upper);
                if (index < 0)
                {
                    // 'P' and 'N' turn pages in MenuVertical (lines
                    // 684-685). SOURCE DEFECT: with ten members in a
                    // twelve-row window, 'N' moves the page top to -2
                    // (lines 604-606) and the highlight onto a member
                    // FindListMember cannot find (nil). The port ignores
                    // both keys here.
                    return false;
                }
                ActionSelection = index;
                Choose(upper);
                return true;
            case TempleHealMode.ConfirmAnyway:
            case TempleHealMode.ConfirmCost:
                var answer = IndexOf(YesNoOptions, upper);
                if (answer < 0)
                {
                    return false;
                }
                YesNoSelection = answer;
                Answer(answer == 0);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Escape leaves the list (MenuVertical returns NONE, line 686;
    /// HealMenu, line 403). YesNoMenu ignores it (lines 747-749).
    /// </summary>
    public void Cancel()
    {
        if (Mode == TempleHealMode.List)
        {
            ExitRequested = true;
        }
    }

    /// <summary>HealMenu, lines 388-404: 'H' runs the highlighted service; 'E' is NONE.</summary>
    private void Choose(char key)
    {
        switch (key)
        {
            case 'H':
                Begin((TempleServiceKind)ListSelection);
                break;
            case 'E':
                ExitRequested = true;
                break;
        }
    }

    private void Begin(TempleServiceKind kind)
    {
        pending = kind;
        cureAnyway = false;
        if (TempleService.HasTreatableCondition(Character, kind))
        {
            AskCost();
            return;
        }

        // temple.pas:ConfirmCureAnyway, line 38.
        Window = new(
            Character.Identity.Name,
            Character.InPlay,
            NotNeededMessage(Character, kind),
            CharacterTrainingService.IsReadyToTrain(Character));
        YesNoSelection = 1;
        Mode = TempleHealMode.ConfirmAnyway;
    }

    /// <summary>temple.pas:ConfirmCureCost, lines 55-57.</summary>
    private void AskCost()
    {
        Window = new(
            null,
            true,
            $"{ServiceName(pending)} will only cost " +
            $"{TempleService.CostInSteel(pending)} steel pieces.");
        YesNoSelection = 1;
        Mode = TempleHealMode.ConfirmCost;
    }

    private void Answer(bool yes)
    {
        if (Mode == TempleHealMode.ConfirmAnyway)
        {
            if (!yes)
            {
                // charhlp.pas:ClearMessageWindow, line 40.
                Window = null;
                Mode = TempleHealMode.List;
                return;
            }
            cureAnyway = true;
            AskCost();
            return;
        }

        if (!yes)
        {
            Mode = TempleHealMode.List;
            return;
        }

        var result = service.Execute(
            Character,
            pending,
            money.Pool,
            acceptPayment: true,
            acceptCureWithoutCondition: cureAnyway);
        money.ReplacePool(result.Pool);
        LastResult = result;
        if (result.Outcome == TempleServiceOutcome.InsufficientFunds)
        {
            // temple.pas, lines 68-70; the price stays in the window.
            Mode = TempleHealMode.List;
            printBottomLine("Not enough money.");
            return;
        }

        // temple.pas, lines 74-77: reported for any paid cure, whether or
        // not it changed anything.
        Window = new(Character.Identity.Name, Character.InPlay, "is cured.");
        Mode = TempleHealMode.Cured;
        curedPause.Start(pauseSeconds);
    }

    private static string NotNeededMessage(
        Character character,
        TempleServiceKind kind) =>
        kind switch
        {
            TempleServiceKind.CureBlindness => "is not blind.",
            TempleServiceKind.CureDisease => "is not Diseased.",
            TempleServiceKind.NeutralizePoison => "is not poisoned.",
            TempleServiceKind.RemoveCurse => "is not cursed.",
            TempleServiceKind.StoneToFlesh => "is not stoned.",
            // temple.pas:RaiseDead, lines 214-220: a Silvanesti or
            // Qualinesti elf cannot be raised, dead or not.
            TempleServiceKind.RaiseDead =>
                character.Identity.Race < Race.HalfElf
                    ? "cannot be raised"
                    : "is not dead.",
            _ => throw new ArgumentOutOfRangeException(
                nameof(kind),
                kind,
                "This service never asks first."),
        };

    private static int IndexOf(IReadOnlyList<string> options, char key)
    {
        for (var index = 0; index < options.Count; index++)
        {
            if (options[index][0] == key)
            {
                return index;
            }
        }
        return -1;
    }
}
