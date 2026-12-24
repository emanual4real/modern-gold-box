using ModernGoldBox.Presentation.Menus;
using Krynn.Core.Moons;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Formats.Scripting;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;
namespace DeathKnightsOfKrynn.Presentation;

/// <summary>What the camp menu's player chose.</summary>
public enum CampChoice
{
    Save,
    View,
    Magic,
    Rest,
    Alter,
    Fix,
    Exit,

    /// <summary>An arrow key or Page key, which selects an adjacent party member (the code is in <see cref="CampAnswer.Key"/>).</summary>
    SelectAdjacent,

    /// <summary>The answer to "Quit to DOS" after a save: yes.</summary>
    QuitYes,

    /// <summary>The answer to "Quit to DOS" after a save: no.</summary>
    QuitNo,
}

public sealed record CampAnswer(CampChoice Choice, byte Key);

/// <summary>What the camp's menus change: the party, the member the menus act on, the difficulty and the text delay.</summary>
/// <remarks>As an <see cref="IRobeMoonSource"/> it gives zone0^.ecl[robeOrder + $4CF8], the phase of the moon of a robe order (camp.pas:355).</remarks>
public interface ICampState : IRobeMoonSource
{
    IReadOnlyList<DeathKnightsCharacter> Party { get; }

    /// <summary>GDVars.currentCharacter, as an index, or -1.</summary>
    int CurrentIndex { get; }

    /// <summary>viewchar.pas:SelectAdjacentCharacter: Up (72) the member before, Down (80) the one after.</summary>
    void SelectAdjacent(byte key);

    /// <summary>camp.pas:OrderMoveUp and OrderMoveDown: moves the current member and keeps it current.</summary>
    void MoveCurrent(bool up);

    /// <summary>The member the menus act on; setting it replaces that member in the party.</summary>
    DeathKnightsCharacter? Current { get; set; }

    /// <summary>GDVars.baseItems, which the spell lists need to tell what a class may cast in armor.</summary>
    BaseItemTable? BaseItems { get; }

    /// <summary>zone0^.antiMagic (types.pas:337): no casting in the area.</summary>
    bool AntiMagic { get; }

    /// <summary>Replaces a party member (camp.pas:RestForSpellPrep stores the preparation time in the member).</summary>
    void ReplaceMember(int index, DeathKnightsCharacter character);

    /// <summary>chargen.pas:RemoveCreature(False, True): the current member leaves the party, the one before it becomes current.</summary>
    void RemoveCurrent();

    /// <summary>saveload.pas:AddCharToParty: the character joins the end of the party.</summary>
    void AddMember(DeathKnightsCharacter character);

    /// <summary>GDVars.currentCharacter := the member at this index.</summary>
    void SelectMember(int index);

    /// <summary>zone1^.ecl[trainMaskIndex + $7C00]: the classes the trainer here teaches, as bits (0 where none does).</summary>
    byte TrainMask { get; set; }

    /// <summary>GDVars.itemTemplates[kind]: the item a starting kit or a shop is made from, or null for none.</summary>
    DeathKnightsOfKrynn.Core.Characters.Item? ItemTemplate(int kind);

    /// <summary>The roster of characters on disk, for the party menu.</summary>
    IPartyRoster? Roster { get; }

    /// <summary>The three moons' phases, for the frames.</summary>
    IReadOnlyList<int> MoonPhases { get; }

    /// <summary>The party's rest and Fix machinery for this camp (gametime.pas, camp.pas): it keeps the clock's counters between uses.</summary>
    CampWork Work { get; }

    /// <summary>zone0^.difficulty, 1..5.</summary>
    byte Difficulty { get; set; }

    /// <summary>GDVars.textDelay, 0 fastest to 9 slowest.</summary>
    byte TextDelay { get; set; }

    /// <summary>GDVars.interfaceState: the camp, the shop and temple, or the vault; it decides which words the sheet and the Items menu offer.</summary>
    InterfaceState Interface { get; set; }

    /// <summary>GDVars.pooledMoney[4..6]: the party's pooled steel, gems and jewelry, which a sale, an identification or a deposit may draw on or add to.</summary>
    (int Steel, int Gems, int Jewelry) PooledMoney { get; set; }

    /// <summary>GDVars.treasureItems: what the shop sells or the vault holds, in the order left.</summary>
    IList<DeathKnightsOfKrynn.Core.Characters.Item> TreasureItems { get; }

    /// <summary>saveload.pas:LoadVault: the treasure list and the pool become the vault's.</summary>
    void LoadVault();

    /// <summary>saveload.pas:WriteVaultFile: the vault keeps the treasure list and the pool.</summary>
    void WriteVault();

    /// <summary>The exploration scene (position, facing, time) that PrintMiscInfo reports, or null with no map.</summary>
    DkkViewScene? Scene { get; }

    /// <summary>zone1^.priceLevel[priceLevelIndex] (the byte at $7F6D): the shop's price level.</summary>
    byte PriceLevel { get; }

    /// <summary>zone1^.modPartyMove (the byte at $7F72), for CharHlp.RecalcStats.</summary>
    byte PartyMoveModifier { get; }
}

/// <summary>
/// camp.pas:CampMainMenu's menu (1295-1359) and the Alter menu under it (877-911, 757-798, 823-875): "the party makes camp" over the
/// horizontal menu Save View Magic Rest Alter Fix Exit, with the Quit to DOS question after a save, and Alter's Order, Speed and Level.
/// The host acts on what it returns, so the update loop never blocks.
/// </summary>
public sealed partial class CampMenu(CanvasText text, HorizontalMenuView menu, PartyPanel panel, ICampState state, DkkFrames frames, DkkGraphics graphics)
{
    /// <summary>GDVars.traceActive, which PrintMiscInfo marks with a star; the host keeps it current.</summary>
    public bool TraceActive { get; set; }

    public const string PartyMakesCamp = "the party makes camp";
    public const string Words = "Save View Magic Rest Alter Fix Exit";
    public const string AlterWords = "Order Drop Speed Icon Level Exit";
    public const string OrderQuery = "party order ";
    public const string OrderWords = "Select Place Exit";
    public const string SpeedLabel = "game speed: ";
    public const string SpeedWords = "Faster Slower Exit";
    public const string SpeedPrompt = "Game Speed (0=fastest 9=slowest) = ";
    public const string LevelWords = "Novice Squire Veteran Adept Champion";
    public const string QuitToDos = "Quit to DOS ";
    public const string HasBeenSelected = "has been selected";
    private const byte LightGreen = 10;
    private const byte Escape = 27;
    private const byte Up = 72;
    private const byte Down = 80;

    private enum Mode
    {
        Main,
        Journal,
        Quit,
        Alter,
        Order,
        Speed,
        Level,
        Magic,
        Spell,
        Question,
        Pause,
        RestMenu,
        Resting,
        StopQuestion,
        Messages,
        Display,
        Target,
        Icon,
        View,
        Items,
        Coin,
        Amount,
        RuleBook,
        Town,
        Choice,
        Name,
        ModifyKey,
    }

    private Mode mode;
    private readonly IconEditor icons = new(text, menu, graphics, frames);

    // camp.pas:903-906: CharGen.CustomizeIcon, then the interface is drawn again.
    private void StartIcon(IndexedCanvas canvas)
    {
        if (state.Current is not { } character)
        {
            OpenAlter(canvas);
            return;
        }
        mode = Mode.Icon;
        icons.Begin(canvas, character.Appearance, state.MoonPhases);
    }

    private void IconEdited(IndexedCanvas canvas, IconEditorResult result)
    {
        if (sheet is { } made)
        {
            // chargen.pas:CreateCharacterMenu 765: the new character's icon, then the creation goes on.
            made.Appearance.IconHead = result.Head;
            made.Appearance.IconBody = result.Body;
            made.Appearance.IconSize = result.Size;
            made.Appearance.IconColors = result.Colors;
            Resume(canvas);
            return;
        }
        if (state.Current is { } character)
        {
            character.Appearance.IconHead = result.Head;
            character.Appearance.IconBody = result.Body;
            character.Appearance.IconSize = result.Size;
            character.Appearance.IconColors = result.Colors;
        }
        RedrawRequested = true;
        afterRedraw = OpenAlter;
        mode = Mode.Pause;
    }
    private bool orderSelected;
    private int orderChoice = 1;
    private int speedChoice = 1;

    /// <summary>True from <see cref="Begin"/> until Exit.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>camp.pas:1306-1321: the message window is cleared, the heading is written, and the menu opens with the first word selected.</summary>
    public void Begin(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        text.DisplayString(canvas, 1, 18, LightGreen, 0, PartyMakesCamp);
        IsOpen = true;
        Reopen(canvas);
    }

    /// <summary>Told when the character sheet opened by <see cref="BeginView"/> is left (the combat menu's View).</summary>
    public Action? ViewClosed { get; set; }

    /// <summary>Told when the cast started by <see cref="BeginCast"/> is over (the exploration menu's Cast).</summary>
    public Action? CastClosed { get; set; }

    /// <summary>
    /// explore.pas:114 (Cast): the spell menu of the current member outside a fight, camp.pas:NoncombatCastMenu, without the camp menu behind
    /// it; the interface is drawn again afterwards when a spell was cast, and <see cref="CastClosed"/> follows.
    /// </summary>
    public void BeginCast(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        IsOpen = true;
        flowEnd = _ =>
        {
            IsOpen = false;
            CastClosed?.Invoke();
        };
        StartFlow(canvas, CastFlow(canvas));
    }

    private bool viewOnly;

    /// <summary>combat.pas:ManualControl, View (#10): the current member's character sheet and its menu, without the camp menu behind it.</summary>
    public void BeginView(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        IsOpen = true;
        viewOnly = true;
        StartView(canvas);
    }

    /// <summary>The menu again after a choice that returns to it (camp.pas:1322-1326).</summary>
    public void Reopen(IndexedCanvas canvas)
    {
        if (town != TownKind.None)
        {
            ReopenTown(canvas);
            return;
        }
        mode = Mode.Main;
        menu.Menu.EnableChoices(6);
        menu.Menu.SelectedChoice = 1;
        menu.Open(canvas, "", Words);
    }

    /// <summary>camp.pas:1342: after the save, YesNoMenu(quitToDosPrompt, noKey).</summary>
    public void AskQuit(IndexedCanvas canvas)
    {
        mode = Mode.Quit;
        menu.OpenYesNo(canvas, QuitToDos, 1);
    }

    public CampAnswer? PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (mode == Mode.Resting)
        {
            AskStop(canvas);
            return null;
        }
        if (mode is Mode.Pause or Mode.Messages)
        {
            return null;
        }
        if (mode == Mode.Icon)
        {
            if (icons.PressKey(canvas, key, extended) is { } edited)
            {
                IconEdited(canvas, edited);
            }
            return null;
        }
        if (mode == Mode.Display)
        {
            if (vertical.PressKey(canvas, key, extended) is not null)
            {
                DisplayDone();
            }
            return null;
        }
        if (mode == Mode.Spell)
        {
            if (vertical.PressKey(canvas, key, extended) is { } picked)
            {
                SpellPicked(canvas, picked);
            }
            return null;
        }
        if (mode == Mode.Items)
        {
            if (vertical.PressKey(canvas, key, extended) is { } chosen)
            {
                ItemsPicked(canvas, chosen);
            }
            return null;
        }
        if (mode == Mode.RuleBook)
        {
            RuleBookKey(canvas, key, extended);
            return null;
        }
        if (mode == Mode.Journal)
        {
            JournalKey(canvas, key, extended);
            return null;
        }
        if (mode == Mode.Coin)
        {
            if (vertical.PressKey(canvas, key, extended) is { } coin)
            {
                CoinPicked(canvas, coin);
            }
            return null;
        }
        if (mode == Mode.ModifyKey)
        {
            modifyKey = key;
            modifyExtended = extended;
            Resume(canvas);
            return null;
        }
        if (mode == Mode.Name)
        {
            if (nameLine.PressKey(canvas, key, extended) is { } typed)
            {
                nameResult = typed;
                Resume(canvas);
            }
            return null;
        }
        if (mode == Mode.Amount)
        {
            if (!extended)
            {
                AmountKey(canvas, key);
            }
            return null;
        }
        if (menu.PressKey(canvas, key, extended) is not { } answer)
        {
            return null;
        }
        return Interpret(canvas, answer);
    }

    public CampAnswer? PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        if (mode == Mode.Resting)
        {
            AskStop(canvas);
            return null;
        }
        if (mode is Mode.Pause or Mode.Messages)
        {
            return null;
        }
        if (mode == Mode.Icon)
        {
            if (icons.PressClick(canvas, column, row, context) is { } edited)
            {
                IconEdited(canvas, edited);
            }
            return null;
        }
        if (mode == Mode.Display)
        {
            if (vertical.PressClick(canvas, column, row, context) is not null)
            {
                DisplayDone();
            }
            return null;
        }
        if (mode == Mode.Spell)
        {
            if (vertical.PressClick(canvas, column, row, context) is { } picked)
            {
                SpellPicked(canvas, picked);
            }
            return null;
        }
        if (mode == Mode.Items)
        {
            if (vertical.PressClick(canvas, column, row, context) is { } chosen)
            {
                ItemsPicked(canvas, chosen);
            }
            return null;
        }
        if (mode == Mode.Coin)
        {
            if (vertical.PressClick(canvas, column, row, context) is { } coin)
            {
                CoinPicked(canvas, coin);
            }
            return null;
        }
        if (mode is Mode.Amount or Mode.RuleBook or Mode.Journal or Mode.Name or Mode.ModifyKey)
        {
            return null;
        }
        if (menu.PressClick(canvas, column, row, context) is not { } click)
        {
            return null;
        }
        return Interpret(canvas, click.Value);
    }

    private CampAnswer? Interpret(IndexedCanvas canvas, byte answer)
    {
        var extended = menu.Menu.ExtendedKey;
        switch (mode)
        {
            case Mode.Magic:
                MagicAnswer(canvas, answer, extended);
                return null;
            case Mode.Question:
                Question(canvas, answer);
                return null;
            case Mode.Target:
                TargetAnswer(canvas, answer, extended);
                return null;
            case Mode.RestMenu:
                RestMenuAnswer(canvas, answer, extended);
                return null;
            case Mode.StopQuestion:
                StopAnswer(canvas, answer);
                return null;
            case Mode.Spell:
            case Mode.Pause:
                return null;
            case Mode.Quit:
                return new CampAnswer(answer == 0 ? CampChoice.QuitYes : CampChoice.QuitNo, answer);
            case Mode.View:
                ViewAnswer(canvas, answer, extended);
                return null;
            case Mode.Choice:
                choiceAnswer = answer;
                choiceExtended = extended;
                Resume(canvas);
                return null;
            case Mode.Town:
                TownAnswer(canvas, answer, extended);
                return null;
            case Mode.Alter:
                AlterAnswer(canvas, answer, extended);
                return null;
            case Mode.Order:
                OrderAnswer(canvas, answer, extended);
                return null;
            case Mode.Speed:
                SpeedAnswer(canvas, answer, extended);
                return null;
            case Mode.Level:
                LevelAnswer(canvas, answer, extended);
                return null;
        }
        if (extended)
        {
            // camp.pas:1324-1330: Escape is Exit; any other extended key moves the current member.
            if (answer == Escape)
            {
                return new CampAnswer(CampChoice.Exit, answer);
            }
            SelectAdjacent(canvas, answer);
            return null;
        }
        var choice = (CampChoice)Math.Min(answer, (byte)6);
        if (choice == CampChoice.View)
        {
            StartView(canvas);
            return null;
        }
        if (choice == CampChoice.Alter)
        {
            OpenAlter(canvas);
            return null;
        }
        if (choice == CampChoice.Magic)
        {
            magicChoice = 1;
            OpenMagic(canvas);
            return null;
        }
        if (choice == CampChoice.Rest)
        {
            StartRest(canvas, Mode.Main);
            return null;
        }
        if (choice == CampChoice.Fix)
        {
            StartFix(canvas);
            return null;
        }
        return new CampAnswer(choice, answer);
    }

    // camp.pas:1323-1330, 889-895 and others: DisplayRoster(current, False), SelectAdjacentCharacter, DisplayRoster(current, True).
    private void SelectAdjacent(IndexedCanvas canvas, byte key)
    {
        panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, false, state.Interface, false);
        state.SelectAdjacent(key);
        panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, true, state.Interface, false);
    }

    // camp.pas:877-911 CampAlterMenu: the menu comes back after each choice until Exit.
    private void OpenAlter(IndexedCanvas canvas)
    {
        mode = Mode.Alter;
        menu.Menu.EnableChoices(5);
        menu.Menu.SelectedChoice = 1;
        menu.Open(canvas, "", AlterWords);
    }

    private void AlterAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        if (extended)
        {
            if (answer == Escape)
            {
                Reopen(canvas);
                return;
            }
            SelectAdjacent(canvas, answer);
            OpenAlter(canvas);
            return;
        }
        switch (answer)
        {
            case 0:
                orderSelected = false;
                orderChoice = 1;
                OpenOrder(canvas);
                break;
            case 2:
                speedChoice = 1;
                OpenSpeed(canvas);
                break;
            case 4:
                OpenLevel(canvas);
                break;
            case 5:
                Reopen(canvas);
                break;
            case 3:
                StartIcon(canvas);
                break;
            default:
                flowEnd = OpenAlter;
                StartFlow(canvas, DropFlow(canvas));
                break;
        }
    }

    // camp.pas:757-798 PartyOrderMenu.
    private void OpenOrder(IndexedCanvas canvas)
    {
        mode = Mode.Order;
        Array.Fill(menu.Menu.Ordinals, (byte)255);
        menu.Menu.Ordinals[0] = (byte)(orderSelected ? 1 : 0);
        menu.Menu.Ordinals[1] = 2;
        menu.Menu.SelectedChoice = orderChoice;
        menu.Open(canvas, OrderQuery, OrderWords);
    }

    private void OrderAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        orderChoice = menu.Menu.SelectedChoice;
        if (extended && answer == Escape || !extended && answer == 2)
        {
            OpenAlter(canvas);
            return;
        }
        if (extended)
        {
            if (!orderSelected)
            {
                SelectAdjacent(canvas, answer);
            }
            else
            {
                if (answer is Up or Down)
                {
                    state.MoveCurrent(answer == Up);
                }
                panel.DisplayParty(canvas, state.Party, state.CurrentIndex, state.Interface, false);
            }
        }
        else
        {
            orderSelected = !orderSelected;
            if (orderSelected && state.CurrentIndex >= 0)
            {
                PrintSelected(canvas);
            }
            else
            {
                PartyPanel.ClearMessageWindow(canvas, state.Interface);
            }
        }
        OpenOrder(canvas);
    }

    // charhlp.pas:PrintCreatureMessage (1009-1027), not in combat, without the pause.
    private void PrintSelected(IndexedCanvas canvas)
    {
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        panel.DisplayCreatureName(canvas, state.Party[state.CurrentIndex], 1, 18, false, state.Interface);
        text.DisplayString(canvas, 1, 19, LightGreen, 0, HasBeenSelected);
    }

    // camp.pas:843-875 CampSpeedMenu.
    private void OpenSpeed(IndexedCanvas canvas)
    {
        mode = Mode.Speed;
        text.DisplayString(canvas, 1, 18, LightGreen, 0, SpeedPrompt + state.TextDelay);
        Array.Fill(menu.Menu.Ordinals, (byte)255);
        byte count = 0;
        if (state.TextDelay > 0)
        {
            menu.Menu.AppendChoice(0, ref count);
        }
        if (state.TextDelay < 9)
        {
            menu.Menu.AppendChoice(1, ref count);
        }
        menu.Menu.AppendChoice(2, ref count);
        menu.Menu.SelectedChoice = speedChoice;
        menu.Open(canvas, SpeedLabel, SpeedWords);
    }

    private void SpeedAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        speedChoice = menu.Menu.SelectedChoice;
        var key = !extended ? RestMenuKey.Other : answer switch
        {
            Up => RestMenuKey.Up,
            Down => RestMenuKey.Down,
            Escape => RestMenuKey.Escape,
            _ => RestMenuKey.Other,
        };
        var (delay, done) = CampRules.StepGameSpeed(state.TextDelay, answer, extended, key);
        state.TextDelay = delay;
        if (done)
        {
            PartyPanel.ClearMessageWindow(canvas, state.Interface);
            OpenAlter(canvas);
            return;
        }
        // The prompt shows the new delay; the old digits are cleared by the longer redraw of the same width.
        OpenSpeed(canvas);
    }

    // camp.pas:823-841 CampDifficultyMenu.
    private void OpenLevel(IndexedCanvas canvas)
    {
        mode = Mode.Level;
        menu.Menu.EnableChoices(4);
        menu.Menu.SelectedChoice = state.Difficulty;
        menu.Open(canvas, "", LevelWords);
    }

    private void LevelAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        if (extended)
        {
            SelectAdjacent(canvas, answer);
        }
        state.Difficulty = CampRules.NextDifficulty(state.Difficulty, answer, extended);
        OpenAlter(canvas);
    }

    /// <summary>Called when the camp ends: true when a rest was interrupted, which runs the camp-interrupted script (eclvm.pas:1393-1397).</summary>
    public Action<bool>? Closed { get; set; }

    /// <summary>Ends the camp: the window and the bottom line are cleared and <see cref="Closed"/> is told.</summary>
    public void Close(IndexedCanvas canvas, bool interrupted)
    {
        End(canvas);
        Closed?.Invoke(interrupted);
    }

    /// <summary>camp.pas:1354-1357: the window and the bottom line are cleared when the camp ends.</summary>
    public void End(IndexedCanvas canvas)
    {
        IsOpen = false;
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
    }
}
