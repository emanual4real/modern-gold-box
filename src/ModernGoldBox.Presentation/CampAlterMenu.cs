using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>What the Alter menu changes: the party order, the member the menus act on, the difficulty and the game delay.</summary>
public interface ICampPartyState
{
    IReadOnlyList<IPartyMember> Party { get; }

    /// <summary>The member the menus act on, as an index, or -1.</summary>
    int CurrentIndex { get; }

    InterfaceState Interface { get; }

    /// <summary>viewchar.pas:SelectAdjacentCharacter: Up (72) the member before, Down (80) the one after.</summary>
    void SelectAdjacent(byte key);

    /// <summary>GDVars.currentCharacter := the member at this index.</summary>
    void SelectMember(int index);

    /// <summary>camp.pas:OrderMoveUp and OrderMoveDown: moves the current member and keeps it current.</summary>
    void MoveCurrent(bool up);

    /// <summary>chargen.pas:RemoveCreature(False, True): the current member leaves the party, the one before it becomes current.</summary>
    void RemoveCurrent();

    /// <summary>The difficulty, 1 (Novice) to 5 (Champion).</summary>
    byte Difficulty { get; set; }

    /// <summary>The game delay, 0 (fastest) to 9 (slowest).</summary>
    byte TextDelay { get; set; }
}

/// <summary>Where the Alter menu goes next; the host acts on anything but <see cref="Stay"/>.</summary>
public enum CampAlterOutcome
{
    /// <summary>The menu is still working (a submenu, or Alter again).</summary>
    Stay,

    /// <summary>Exit or Escape: back to the camp menu.</summary>
    Exit,

    /// <summary>Drop of the only member, with Quit to DOS answered yes: the host ends the game.</summary>
    Quit,

    /// <summary>Icon: the host runs its icon editor, then opens Alter again.</summary>
    Icon,
}

/// <summary>
/// camp.pas:CampAlterMenu (DKK 877-911) and the menus under it: Order (757-795), Drop (799-819; CoK 830-853), Speed (843-874) and
/// Level (823-839). Icon is the host's. The same menu serves every game; the host calls <see cref="Advance"/> for Drop's pauses.
/// </summary>
// DECIDED (user, 2026-12-24): DKK's menu for both games (compare/camp.md CA-8, CA-10, CA-11): CoK's Pics and animation toggle is gone
// (CoK camp.pas:916-960, alterMenuText 'Order Drop Speed Icon Pics Level Exit'), the wording and the remembered last word are DKK's.
public sealed class CampAlterMenu(CanvasText text, HorizontalMenuView menu, PartyRosterPanel panel, ICampPartyState state)
{
    public const string Words = "Order Drop Speed Icon Level Exit";
    public const string OrderQuery = "party order ";
    public const string OrderWords = "Select Place Exit";
    public const string SpeedLabel = "game speed: ";
    public const string SpeedWords = "Faster Slower Exit";
    public const string SpeedPrompt = "Game Speed (0=fastest 9=slowest) = ";
    public const string LevelWords = "Novice Squire Veteran Adept Champion";
    public const string HasBeenSelected = "has been selected";
    public const string QuitQuestion = "Quit to DOS ";
    // DECIDED (user, 2026-12-24, CA-10): DKK's wording for both games (CoK camp.pas:841 'will be gone', DKK gdconsts.pas:503).
    public const string GoneForever = "will be gone forever";
    public const string DropQuestion = "Drop from party? ";
    public const string BidsFarewell = "bids you farewell";
    public const string DumpedInDitch = "is dumped in a ditch";
    public const string SighOfRelief = "Breathes A sigh of relief";

    private const byte LightGreen = 10;
    private const byte Escape = 27;
    private const byte Up = 72;
    private const byte Down = 80;

    private enum Sub
    {
        Alter,
        Order,
        Speed,
        Level,
        QuitQuestion,
        DropQuestion,
        DropMessage,
    }

    private Sub sub;
    private bool orderSelected;
    private int orderChoice = 1;
    private int speedChoice = 1;
    private readonly MessagePause pause = new(text);
    private int? clickedMember;

    /// <summary>camp.pas:877-911: the menu comes back after each choice until Exit; the first word is selected each time.</summary>
    public void Open(IndexedCanvas canvas)
    {
        sub = Sub.Alter;
        menu.Menu.EnableChoices(5);
        menu.Menu.SelectedChoice = 1;
        menu.Open(canvas, "", Words);
    }

    /// <summary>Acts on the menu's answer: <paramref name="answer"/> is the choice, or the extended key when <paramref name="extended"/>.</summary>
    public CampAlterOutcome Answer(IndexedCanvas canvas, byte answer, bool extended)
    {
        switch (sub)
        {
            case Sub.Order:
                OrderAnswer(canvas, answer, extended);
                return CampAlterOutcome.Stay;
            case Sub.Speed:
                SpeedAnswer(canvas, answer, extended);
                return CampAlterOutcome.Stay;
            case Sub.Level:
                LevelAnswer(canvas, answer, extended);
                return CampAlterOutcome.Stay;
            case Sub.QuitQuestion:
            case Sub.DropQuestion:
                return DropAnswer(canvas, answer, extended);
            case Sub.DropMessage:
                return CampAlterOutcome.Stay;
        }
        if (extended)
        {
            if (answer == Escape)
            {
                return CampAlterOutcome.Exit;
            }
            SelectAdjacent(canvas, answer);
            Open(canvas);
            return CampAlterOutcome.Stay;
        }
        switch (answer)
        {
            case 0:
                orderSelected = false;
                orderChoice = 1;
                OpenOrder(canvas);
                return CampAlterOutcome.Stay;
            case 2:
                speedChoice = 1;
                OpenSpeed(canvas);
                return CampAlterOutcome.Stay;
            case 4:
                OpenLevel(canvas);
                return CampAlterOutcome.Stay;
            case 5:
                return CampAlterOutcome.Exit;
            case 3:
                return CampAlterOutcome.Icon;
            default:
                BeginDrop(canvas);
                return CampAlterOutcome.Stay;
        }
    }

    /// <summary>
    /// A click on another member's name (menucore.pas:HandlePartyClick): the menu gets an extended Up, and where the source then
    /// calls SelectAdjacentCharacter (viewchar.pas:1112-1118) the clicked member becomes current. A Drop question asks again.
    /// </summary>
    // DECIDED (user, 2026-12-27, CA-D11): in Order's Place mode and on the Speed menu a click does nothing, in both games. The
    // sources read the click's Up there, moving the current member up (camp.pas DKK 779-784) or slowing the game a step (DKK 865-867).
    public CampAlterOutcome ClickMember(IndexedCanvas canvas, int index)
    {
        // The click closed the menu, so it is opened again with the same word selected.
        if (sub == Sub.Order && orderSelected)
        {
            orderChoice = menu.Menu.SelectedChoice;
            OpenOrder(canvas);
            return CampAlterOutcome.Stay;
        }
        if (sub == Sub.Speed)
        {
            speedChoice = menu.Menu.SelectedChoice;
            OpenSpeed(canvas);
            return CampAlterOutcome.Stay;
        }
        clickedMember = index;
        var outcome = Answer(canvas, Up, true);
        clickedMember = null;
        return outcome;
    }

    /// <summary>Time passes: a Drop message stays for the text delay, then the window is cleared and the Alter menu returns.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        if (sub != Sub.DropMessage)
        {
            return;
        }
        pause.Advance(canvas, elapsedMilliseconds);
        EndMessage(canvas);
    }

    // camp.pas:799-819 CampDropMenu.
    private void BeginDrop(IndexedCanvas canvas)
    {
        if (state.CurrentIndex < 0)
        {
            Open(canvas);
            return;
        }
        if (state.Party.Count == 1)
        {
            // camp.pas:801-807: the only member cannot be dropped without leaving the game.
            sub = Sub.QuitQuestion;
            menu.OpenYesNo(canvas, QuitQuestion, 1);
            return;
        }
        sub = Sub.DropQuestion;
        PrintCreatureMessage(canvas, GoneForever);
        menu.OpenYesNo(canvas, DropQuestion, 1);
    }

    private CampAlterOutcome DropAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        if (extended)
        {
            // YesNoMenu asks again (menucore.pas:742-752).
            menu.OpenYesNo(canvas, sub == Sub.QuitQuestion ? QuitQuestion : DropQuestion, 1);
            return CampAlterOutcome.Stay;
        }
        var yes = answer == 0;
        if (sub == Sub.QuitQuestion)
        {
            if (!yes)
            {
                Open(canvas);
                return CampAlterOutcome.Stay;
            }
            state.RemoveCurrent();
            return CampAlterOutcome.Quit;
        }
        if (yes)
        {
            PrintCreatureMessage(canvas, state.Party[state.CurrentIndex].InPlay ? BidsFarewell : DumpedInDitch);
            // chargen.pas:RemoveCreature, then the party list is drawn again.
            // Unimplemented: freeing the member's icon animation (memory).
            state.RemoveCurrent();
            CanvasText.ClearRect(canvas, 17, 1, 38, 11);
            panel.DisplayParty(canvas, state.Party, state.CurrentIndex, state.Interface, false);
        }
        else
        {
            PrintCreatureMessage(canvas, SighOfRelief);
        }
        sub = Sub.DropMessage;
        pause.TextDelay = state.TextDelay;
        pause.PauseOnly();
        EndMessage(canvas);
        return CampAlterOutcome.Stay;
    }

    private void EndMessage(IndexedCanvas canvas)
    {
        if (!pause.IsWaiting)
        {
            CanvasText.ClearRect(canvas, 1, 17, 38, 22);
            Open(canvas);
        }
    }

    // charhlp.pas:PrintCreatureMessage (1009-1027), not in combat: the name, then the message under it.
    private void PrintCreatureMessage(IndexedCanvas canvas, string message)
    {
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        panel.DisplayCreatureName(canvas, state.Party[state.CurrentIndex], 1, 18, false, state.Interface);
        text.DisplayString(canvas, 1, 19, LightGreen, 0, message);
    }

    // camp.pas:1323-1330, 889-895 and others: DisplayRoster(current, False), SelectAdjacentCharacter, DisplayRoster(current, True).
    private void SelectAdjacent(IndexedCanvas canvas, byte key)
    {
        panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, false, state.Interface, false);
        if (clickedMember is { } member)
        {
            state.SelectMember(member);
        }
        else
        {
            state.SelectAdjacent(key);
        }
        panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, true, state.Interface, false);
    }

    // camp.pas:757-795 PartyOrderMenu.
    private void OpenOrder(IndexedCanvas canvas)
    {
        sub = Sub.Order;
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
            Open(canvas);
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
                PrintCreatureMessage(canvas, HasBeenSelected);
            }
            else
            {
                PartyRosterPanel.ClearMessageWindow(canvas, state.Interface);
            }
        }
        OpenOrder(canvas);
    }

    // camp.pas:843-874 CampSpeedMenu.
    private void OpenSpeed(IndexedCanvas canvas)
    {
        sub = Sub.Speed;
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
        var (delay, done) = StepGameSpeed(state.TextDelay, answer, extended);
        state.TextDelay = delay;
        if (done)
        {
            PartyRosterPanel.ClearMessageWindow(canvas, state.Interface);
            Open(canvas);
            return;
        }
        // The prompt shows the new delay; the old digits are cleared by the longer redraw of the same width.
        OpenSpeed(canvas);
    }

    // camp.pas:823-839 CampDifficultyMenu.
    private void OpenLevel(IndexedCanvas canvas)
    {
        sub = Sub.Level;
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
        state.Difficulty = NextDifficulty(state.Difficulty, answer, extended);
        Open(canvas);
    }

    /// <summary>camp.pas:CampDifficultyMenu: the level picked (the menu's 0..4) is stored as 1..5; an extended key leaves it.</summary>
    public static byte NextDifficulty(byte current, byte choice, bool extendedKey) =>
        !extendedKey && choice < 5 ? (byte)(choice + 1) : current;

    /// <summary>
    /// camp.pas:CampSpeedMenu: steps the game delay (0 fastest to 9 slowest) with Faster (0), Slower (1) or the arrow keys (Down faster,
    /// Up slower). Returns the new delay and whether the menu is done (Exit, or Escape).
    /// </summary>
    public static (byte Delay, bool Done) StepGameSpeed(byte delay, int choice, bool extendedKey)
    {
        if (extendedKey)
        {
            switch (choice)
            {
                case Down when delay > 0:
                    delay--;
                    break;
                case Up when delay < 9:
                    delay++;
                    break;
            }
            return (delay, choice == Escape);
        }
        return choice switch
        {
            0 => ((byte)(delay - 1), false),
            1 => ((byte)(delay + 1), false),
            _ => (delay, choice == 2),
        };
    }
}
