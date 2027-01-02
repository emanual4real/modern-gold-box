using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>
/// The player's turn in a fight (combat.pas:ManualControl, 285-415, with CombatMenu, MoveMenu and the aim menu of cbtacts.pas, DKK): the
/// combat menu on the bottom lines, the creature's panel on the right, and the commands carried out through
/// <see cref="ICombatCommands{TCreature}"/>. It never blocks: a turn yields while it waits, and the host feeds it <see cref="PressKey"/>
/// and <see cref="Advance"/>. The game gives the names of its spells and items and what the panel says of a creature.
/// </summary>
// Audited 2026-12-23 (DKK): every command of the menu (Move, Aim, Use, Cast, Turn, Guard, Quick, Delay, Bandage, Yell, View, Speed, End) and the
// aim menu's Manual cursor are built, as are Alt-Q and Alt-A (scan codes 16 and 30, combat.pas:352-357). The victory cheat is built, in
// developer mode only.
public abstract class CombatControl<TCreature>(
    CanvasText text, PartyRosterPanel panel, HorizontalMenuView menu, CombatView<TCreature> view, ICombatScene<TCreature> fight, byte textDelay = 4)
    where TCreature : CombatCreature
{
    /// <summary>gdconsts.pas:commandChoices (1241).</summary>
    public const string CommandWords = "Move Aim Use Cast Turn Guard Quick@Delay Bandage Yell View Speed End";

    public const string MoveWords = "Done";
    public const string MoveQuery = "move/attack, move left = ";
    public const string AimWords = "Next Prev Manual Target Center Exit";
    public const string AimPrompt = "aim: ";
    public const string CursorPrompt = "(use cursor keys) ";
    public const string CursorWords = "Target Exit";
    public const string RangeLabel = "range = ";
    public const string FleePrompt = "flee ? ";
    public const string AttackAllyPrompt = "attack ally? ";
    public const string CantGoThere = "cant't go there";
    public const string NotWithWeapon = "not with that weapon";
    public const string HelplessText = "(helpless)";
    public const string CastingText = "(casting)";
    // gdconsts.pas:637-639 magicOnMsg and magicOffMsg.
    public const string MagicOnText = "magic on";
    public const string MagicOffText = "magic off";
    private const char MagicKey = (char)50;
    public const string SpellWords = "Next Prev Cast Exit";
    public const string UsesAnItem = "uses an item: ";
    public const string Oops = "oops!";
    public const string SpeedLabel = "game speed: ";
    public const string SpeedWords = "Faster Slower Exit";
    private const byte Yellow = 14;
    public const string PressToContinue = "Press button or enter to continue";
    public const string TurnsUndeadText = "turns undead...";
    public const string TurnedText = "is turned";
    public const string DestroyedText = "is destroyed";
    public const string NothingHappensText = "nothing happens";
    public const string SpellPrompt = "spell: ";
    public const string CampOnlySpell = "Camp Only Spell";
    public const string BeginsCasting = "Begins Casting";
    public const string FlameTypePrompt = "Flame type: ";
    public const string FlameWords = "Hot Cold";
    public const string AbortSpellPrompt = "abort the spell? ";
    public const string SpellLabel = "Spell:";

    private const byte LightGreen = 10;
    private const byte LightMagenta = 13;
    private const byte White = 15;
    private const byte Black = 0;

    // c_keys.pas: the extended keys the move menu reads (DOS scan codes).
    private const char Up = (char)72;
    private const char PageUp = (char)73;
    private const char Right = (char)77;
    private const char PageDown = (char)81;
    private const char Down = (char)80;
    private const char End = (char)79;
    private const char Left = (char)75;
    private const char Home = (char)71;

    private const char VictoryKey = (char)45;
    private const string GodsIntervene = "The Gods intervene!";

    /// <summary>
    /// Alt-X, the victory cheat, works only here.
    /// </summary>
    // PORT DEFECT: cbtacts.pas:1893-1894 enable the cheat when the second command-line argument is GDVars.debugPassword; the port enables it
    // in developer mode (user override, 2026-12-23). The AI turn's hyphen key (combatai.pas:528) is not read: the port reads no keys then.
    public bool DeveloperUnlocked { get; set; }

    /// <summary>GDVars.magicOn, the game's own setting (decision CS-6), which the fights read.</summary>
    public QuickFightMagic QuickFightMagic { get; set; } = new();

    private readonly MessagePause pause = new(text) { TextDelay = textDelay };
    private byte? answer;
    private bool answerExtended;

    /// <summary>A menu or a message is waiting for the player.</summary>
    public bool Waiting => announcing || Paging || menu.IsOpen || pause.IsWaiting;

    /// <summary>A message is up while the computer plays; the fight waits for it, as the source's delay does.</summary>
    public bool Noticing => Paging || (!InTurn && pause.IsWaiting);

    /// <summary>A page of the aging deaths is up and waits for a key.</summary>
    public bool Paging { get; protected set; }

    /// <summary>
    /// combat.pas:346-350 (the player's turn) and combatai.pas:510-514 (the computer's): Alt-M turns the computer's casting for party
    /// members on quick fight on or off, and the bottom line says which.
    /// </summary>
    // SOURCE DEFECT: combatai.pas:503-510 reads the key after the extended prefix without telling them apart, so during a computer turn a
    // plain '2' does the same as Alt-M (scan code 50).
    public void ToggleMagic(IndexedCanvas canvas) => PartyRosterPanel.PrintBottomLine(canvas, pause, FlipMagic());

    private string FlipMagic()
    {
        QuickFightMagic.IsOn = !QuickFightMagic.IsOn;
        return QuickFightMagic.IsOn ? MagicOnText : MagicOffText;
    }

    private void Dismiss(IndexedCanvas canvas)
    {
        announcing = false;
        CanvasText.ClearRect(canvas, 0, 23, 39, 23);
        AnnouncementClosed?.Invoke();
    }

    /// <summary>The message's clock.</summary>
    public void Advance(IndexedCanvas canvas, double milliseconds) => pause.Advance(canvas, milliseconds);

    /// <summary>A key for the open menu, or for the message that waits for one.</summary>
    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (Paging)
        {
            Paging = false;
            return;
        }
        if (announcing)
        {
            Dismiss(canvas);
            return;
        }
        if (menu.IsOpen)
        {
            if (menu.PressKey(canvas, key, extended) is { } chosen)
            {
                answer = chosen;
                answerExtended = menu.Menu.ExtendedKey;
            }
        }
        else if (pause.IsWaiting)
        {
            pause.PressKey();
        }
    }

    // The state of the menu a click lands on (menucore.pas:270-291): moving a creature, or the aim cursor and where it stands.
    private bool inMoveMenu;
    private bool cursorActive;
    private (int X, int Y) cursorCell;
    private TCreature? mover;

    /// <summary>
    /// A mouse click for the open menu (menucore.pas:MenuHorizontal's click rules): a word of the menu, a cell of the arena while moving or
    /// aiming (the arrow toward it from the creature or the cursor), a click in the arena on the aim menu (Manual) and so on. A click on
    /// a message that waits for a key is that key.
    /// </summary>
    public void PressClick(IndexedCanvas canvas, int column, int row)
    {
        if (Paging)
        {
            Paging = false;
            return;
        }
        if (announcing)
        {
            Dismiss(canvas);
            return;
        }
        if (menu.IsOpen)
        {
            var origin = cursorActive ? cursorCell : mover is { } moving ? (moving.X, moving.Y) : (0, 0);
            var context = new MenuClickContext
            {
                Interface = InterfaceState.InCombat,
                InMoveMenu = inMoveMenu,
                CursorActive = cursorActive,
                ArenaOrigin = (origin.Item1 - fight.Map.ViewOriginX + 1, origin.Item2 - fight.Map.ViewOriginY + 1),
            };
            if (menu.PressClick(canvas, column, row, context) is { } chosen)
            {
                answer = chosen.Value;
                answerExtended = chosen.Extended;
            }
        }
        else if (pause.IsWaiting)
        {
            pause.PressKey();
        }
    }

    // What a game words or lays out its own way. The defaults are the Krynn games'.

    /// <summary>The words of the combat menu; <see cref="ICombatCommands{TCreature}.CommandChoices"/> picks among them.</summary>
    protected virtual string MenuWords => CommandWords;

    protected virtual int MenuWordCount => 13;

    protected virtual string FleeQuestion => FleePrompt;

    protected virtual string AllyQuestion => AttackAllyPrompt;

    protected virtual string BlockedText => CantGoThere;

    protected virtual string ContinueQuestion => ContinueBattlePrompt;

    /// <summary>
    /// The command a word of the menu stands for, numbered as the places of <see cref="CommandWords"/>; null for none. A game
    /// with a submenu asks it here.
    /// </summary>
    protected virtual IEnumerable<bool> ResolveCommand(int word, TCreature creature, ICombatCommands<TCreature> actions, Action<int?> result)
    {
        result(word);
        yield break;
    }

    /// <summary>The last answer of a menu (<see cref="Ask"/>): a word's place, or the key when <see cref="AnswerExtended"/>.</summary>
    protected byte? Answer => answer;

    protected bool AnswerExtended => answerExtended;

    /// <summary>The player's turn is under way: the control draws the arena itself.</summary>
    public bool InTurn { get; private set; }

    private bool announcing;

    /// <summary>The game has drawn an announcement: it stays until a key.</summary>
    protected void AwaitAnnouncement() => announcing = true;

    /// <summary>The leadership announcement is up and waits for a key.</summary>
    public bool Announcing => announcing;

    /// <summary>Told when the announcement is dismissed, so the host draws the arena again.</summary>
    public Action? AnnouncementClosed { get; set; }

    /// <summary>GDVars.textDelay, 0 fastest to 9 slowest (the Speed command changes it).</summary>
    public byte TextDelay
    {
        get => pause.TextDelay;
        set => pause.TextDelay = value;
    }

    /// <summary>Told the new text delay when the Speed command changes it, so the host can keep it.</summary>
    public Action<byte>? TextDelayChanged { get; set; }

    /// <summary>
    /// ViewChar.ViewCharMenu for the creature (combat.pas:333-336): the host shows the character sheet and yields while it is open; with none
    /// the command does nothing.
    /// </summary>
    public Func<TCreature, bool, Action<int>, IEnumerable<bool>>? ViewSheet { get; set; }

    /// <summary>
    /// viewchar.pas:UseItemMenu (417-567) for the creature, the host's item list: told whether Use is offered, it reports the item to use;
    /// none when the list was left.
    /// </summary>
    public Func<TCreature, bool, Action<int>, IEnumerable<bool>>? PickItem { get; set; }

    /// <summary>
    /// The host shows the full-screen spell list of cbtacts.pas:CastSpellCombat (viewchar.pas:SpellMenu) for the creature, yields while it is open and
    /// gives the spell picked (0 for none); without it the choice is made in the side panel.
    /// </summary>
    public Func<TCreature, Action<byte>, IEnumerable<bool>>? PickSpell { get; set; }

    /// <summary>
    /// The same list for the spells of the scroll at a place in the creature's items (viewchar.pas:UseItem, DKK 769-775); without it the
    /// choice is made in the side panel.
    /// </summary>
    public Func<TCreature, int, Action<byte>, IEnumerable<bool>>? PickScrollSpell { get; set; }

    public const string ContinueBattlePrompt = "continue battle? ";

    // combat.pas:446-448: MenuCore.YesNoMenu(continueBattle, noKey), asked when the party has won.
    public IEnumerable<bool> ContinueBattle(Action<bool> result)
    {
        CanvasText.ClearRect(Canvas, 0, 23, 39, 24);
        return YesNo(ContinueQuestion, goOn =>
        {
            EndedByPlayer = !goOn;
            result(goOn);
        });
    }

    /// <summary>The player answered no to "continue battle?": the screen goes on at once.</summary>
    public bool EndedByPlayer { get; private set; }

    public IEnumerable<bool> Turn(TCreature creature, ICombatCommands<TCreature> actions)
    {
        InTurn = true;
        try
        {
            foreach (var wait in PlayTurn(creature, actions))
            {
                yield return wait;
            }
            // combatai.pas:CombatAiControl (52-53): the computer's turn starts with the bottom line clear, so what the player did
            // does not stay under it. The menu's row goes too (combat.pas:408).
            CanvasText.ClearRect(Canvas, 0, 23, 39, 24);
        }
        finally
        {
            InTurn = false;
        }
    }

    public const string LeadershipTitle = "  Using leadership ability ";

    /// <summary>
    /// cbtacts.pas:UseLeadership (DKK 2229-2245): the window "Using leadership ability" with the first knight's "leads" line, until a key.
    /// </summary>
    // The window is shown only when a knight's LeadershipRoll succeeds (cbtacts.pas:2188-2205, 2219-2227), as in the source, and before the
    // fight starts (combat.pas:81). PORT DEFECT: the text is written with DisplayString, not DisplayMessageWindow's wrapping
    // (cbtacts.pas:2232-2234).
    public void Announce(IndexedCanvas canvas, string leader, string led, Action<IndexedCanvas> drawWindow)
    {
        ArgumentNullException.ThrowIfNull(drawWindow);
        drawWindow(canvas);
        CanvasText.ClearRect(canvas, 1, 1, 38, 22);
        text.DisplayString(canvas, 1, 1, LightMagenta, Black, LeadershipTitle);
        text.DisplayString(canvas, 1, 3, White, Black, leader + " leads " + led + ".");
        // textrend.pas:DisplayAndPause (439-447): the prompt goes on the status row (24, column 0) below the frame, whose bottom border is row 23.
        text.PrintSpaces(canvas, 0, 24, Black, 40);
        text.DisplayString(canvas, 0, 24, LightMagenta, Black, PressToContinue);
        AwaitAnnouncement();
    }

    /// <summary>combat.pas:AgingDeaths (148-178): each warning and death notice in the panel on the right, until a key.</summary>
    public IEnumerable<bool> ShowAging(IReadOnlyList<AgingPage<TCreature>> pages)
    {
        var window = new MessageWindow(text);
        foreach (var page in pages)
        {
            CanvasText.ClearRect(Canvas, 23, 10, 38, 21);
            CanvasText.ClearRect(Canvas, 0, 24, 39, 24);
            if (page.Kind == AgingPageKind.Creature)
            {
                // charhlp.pas:PrintCreatureMessage (1009-1027).
                panel.DisplayCreatureName(Canvas, Member(page.Creature), 23, 10, false, InterfaceState.InCombat);
                window.Print(Canvas, 23, 11, 38, 21, LightGreen, Black, true, page.Text);
            }
            else
            {
                window.Print(Canvas, 23, 14, 38, 21, page.Kind == AgingPageKind.Witness ? Yellow : White, Black, true, page.Text);
            }
            text.DisplayString(Canvas, 0, 24, LightMagenta, Black, PressToContinue);
            Paging = true;
            while (Paging)
            {
                yield return true;
            }
        }
        CanvasText.ClearRect(Canvas, 23, 10, 38, 21);
        CanvasText.ClearRect(Canvas, 0, 24, 39, 24);
    }

    /// <summary>The creature as the panel names it.</summary>
    protected abstract IPartyMember Member(TCreature creature);

    /// <summary>What holds the creature as the panel says it (a status, helpless, casting), or null.</summary>
    protected abstract string? CreatureState(TCreature creature);

    protected abstract string SpellName(byte spell);

    /// <summary>The names of what the creature carries, as the item list shows them.</summary>
    protected abstract IReadOnlyList<string> CarriedItemNames(TCreature creature);

    /// <summary>The item is read (a scroll) rather than used.</summary>
    protected abstract bool ItemReadable(TCreature creature, int itemIndex);

    /// <summary>The name "uses an item" gives.</summary>
    protected abstract string UsedItemName(TCreature creature, int itemIndex);

    private IEnumerable<bool> PlayTurn(TCreature creature, ICombatCommands<TCreature> actions)
    {
        if (!creature.Character.InPlay)
        {
            actions.End(creature);
            yield break;
        }
        // combat.pas:CreatureAction (254-257): the view is centred on the creature whose turn it is, with the cursor on it (DisplayMapViewCentered, delta 2, cursor True) before its info
        // is printed; the party's turns are always shown (showTurn).
        view.DrawCursor(Canvas, fight, creature.X, creature.Y, 2, creature.IconSize);
        PrintInfo(creature, actions);
        var done = false;
        if (creature.SpellCast > 0)
        {
            // combat.pas:283-287: a spell begun on an earlier turn is cast before anything else.
            foreach (var wait in RunCast(creature, actions, 0))
            {
                yield return wait;
            }
            yield break;
        }
        while (!done)
        {
            var choices = actions.CommandChoices(creature);
            int chosen;
            while (true)
            {
                foreach (var wait in Ask(string.Empty, MenuWords, choices))
                {
                    yield return wait;
                }
                // combat.pas:408 (DKK): both rows of the menu are cleared after any answer, the keys that end the turn at once included.
                CanvasText.ClearRect(Canvas, 0, 23, 39, 24);
                if (answerExtended)
                {
                    if (answer == ' ')
                    {
                        actions.StopQuickFighting();
                    }
                    else if (answer == MagicKey)
                    {
                        foreach (var wait in Message(FlipMagic()))
                        {
                            yield return wait;
                        }
                    }
                    else if (answer is 16 or 30)
                    {
                        // combat.pas:352-357: Alt-Q and Alt-A hand every character to the computer and end this turn at once.
                        actions.QuickAll(creature);
                        yield break;
                    }
                    else if (answer == VictoryKey && DeveloperUnlocked)
                    {
                        // combat.pas:358-360: Alt-X tries cbtacts.pas:VictoryCheat, which ends every creature's actions; the turn is over.
                        actions.VictoryCheat();
                        foreach (var wait in Message(GodsIntervene))
                        {
                            yield return wait;
                        }
                        yield break;
                    }
                    continue;
                }
                if (answer is { } value && value < MenuWordCount)
                {
                    int? command = null;
                    foreach (var wait in ResolveCommand(value, creature, actions, picked => command = picked))
                    {
                        yield return wait;
                    }
                    if (command is { } resolved)
                    {
                        chosen = resolved;
                        break;
                    }
                }
            }
            // The previous command's (or turn's) ending must not leak into this one: a Move closed with Done would lose the turn.
            actions.BeginCommand();
            switch (chosen)
            {
                case 0:
                    foreach (var wait in MoveMenu(creature, actions))
                    {
                        yield return wait;
                    }
                    inMoveMenu = false;
                    break;
                case 1:
                    foreach (var wait in AimMenu(creature, actions))
                    {
                        yield return wait;
                    }
                    break;
                case 2:
                    foreach (var wait in ItemMenu(creature, actions))
                    {
                        yield return wait;
                    }
                    break;
                case 3:
                    foreach (var wait in CastMenu(creature, actions))
                    {
                        yield return wait;
                    }
                    break;
                case 4:
                    if (actions.CanTurnUndead(creature))
                    {
                        foreach (var wait in TurnMenu(creature, actions))
                        {
                            yield return wait;
                        }
                    }
                    break;
                case 5:
                    actions.Guard(creature);
                    break;
                case 6:
                    actions.Quick(creature);
                    break;
                case 7:
                    actions.Delay(creature);
                    break;
                case 8:
                    actions.Bandage(creature);
                    break;
                case 9:
                    // fxengine.pas:201-202: the engine queues each "wants to kill" message as the effect is added.
                    actions.Yell(creature);
                    break;
                case 10:
                    if (ViewSheet is not null)
                    {
                        int? used = null;
                        foreach (var wait in ViewSheet(creature, actions.MayUseItems(creature), index => used = index))
                        {
                            yield return wait;
                        }
                        actions.AfterView(creature);
                        if (used is { } fromSheet)
                        {
                            foreach (var wait in UseCarriedItem(creature, actions, fromSheet))
                            {
                                yield return wait;
                            }
                            // PORT DEFECT: viewchar.pas:315-395 (ViewCharMenu) goes back to the item list and then the sheet when the
                            // item was not used; here the item list opens again and leaving it goes to the arena.
                            if (!actions.TurnOver)
                            {
                                foreach (var wait in ItemMenu(creature, actions))
                                {
                                    yield return wait;
                                }
                            }
                        }
                    }
                    break;
                case 11:
                    foreach (var wait in SpeedMenu())
                    {
                        yield return wait;
                    }
                    break;
                case 12:
                    actions.End(creature);
                    break;
            }
            done = actions.TurnOver;
            if (!done)
            {
                // combat.pas:ManualControl (365-367): DisplayMapViewCentered(cr, 2, True), with the cursor on the creature.
                view.DrawCursor(Canvas, fight, creature.X, creature.Y, 2, creature.IconSize);
                PrintInfo(creature, actions);
            }
        }
    }

    /// <summary>The canvas the control draws on.</summary>
    protected IndexedCanvas Canvas { get; private set; } = null!;

    /// <summary>The canvas the control draws on.</summary>
    public void Attach(IndexedCanvas canvas) => Canvas = canvas;

    // MenuCore.EnableChoices / AppendChoice, then MenuHorizontal: the words of the choices offered, until one is answered.
    protected IEnumerable<bool> Ask(string label, string words, IReadOnlyList<int> choices, int selected = 1, bool allowExit = false)
    {
        menu.Menu.EnableChoices(0);
        byte count = 0;
        foreach (var choice in choices)
        {
            menu.Menu.AppendChoice((byte)choice, ref count);
        }
        for (var slot = count; slot < menu.Menu.Ordinals.Length; slot++)
        {
            menu.Menu.Ordinals[slot] = 255;
        }
        menu.Menu.SelectedChoice = selected;
        answer = null;
        menu.Open(Canvas, label, words, allowExit);
        while (answer is null)
        {
            yield return true;
        }
    }

    // MenuCore.YesNoMenu(prompt, noKey): true for yes.
    private IEnumerable<bool> YesNo(string prompt, Action<bool> result)
    {
        answer = null;
        menu.OpenYesNo(Canvas, prompt, 1);
        while (answer is null)
        {
            yield return true;
        }
        result(answer == 0);
    }

    // charhlp.pas:PrintBottomLine: the message for the text delay, then cleared.
    private IEnumerable<bool> Message(string message)
    {
        PartyRosterPanel.PrintBottomLine(Canvas, pause, message);
        while (pause.IsWaiting)
        {
            yield return true;
        }
    }

    // combat.pas:MoveMenu (450-540).
    private IEnumerable<bool> MoveMenu(TCreature creature, ICombatCommands<TCreature> actions)
    {
        var start = actions.BeginMove(creature);
        var finished = false;
        mover = creature;
        inMoveMenu = true;
        while (!finished)
        {
            CanvasText.ClearRect(Canvas, 24, 24, 39, 24);
            // combat.pas:449-451 (DKK), OVL25.PAS:272-278 (PoR): extended keys are on, so the digits 1 to 9 steer too.
            foreach (var wait in Ask(MoveQuery + creature.Movement / 2, MoveWords, [0], allowExit: true))
            {
                yield return wait;
            }
            if (!answerExtended)
            {
                // The Done word, or any key that is not an arrow: Done ends the menu.
                if (answer == 0)
                {
                    break;
                }
                continue;
            }
            var key = (char)answer!.Value;
            if (key == (char)27)
            {
                actions.Undo(creature, start);
                view.ScrollTo(Canvas, fight, creature);
                break;
            }
            var direction = key switch
            {
                Up => 0,
                PageUp => 1,
                Right => 2,
                PageDown => 3,
                Down => 4,
                End => 5,
                Left => 6,
                Home => 7,
                _ => -1,
            };
            if (direction < 0)
            {
                continue;
            }
            var outcome = actions.Move(creature, direction);
            if (outcome == MoveOutcome.Stepped)
            {
                // cbtacts.pas:458: the step sounds.
                view.PlayStep();
            }
            switch (outcome)
            {
                case MoveOutcome.Foe:
                    var foe = actions.Foe!;
                    foreach (var wait in Attack(creature, foe, actions, melee: true))
                    {
                        yield return wait;
                    }
                    break;
                case MoveOutcome.AskFlee:
                    var flee = false;
                    foreach (var wait in YesNo(FleeQuestion, yes => flee = yes))
                    {
                        yield return wait;
                    }
                    if (flee)
                    {
                        actions.Flee(creature);
                    }
                    break;
                case MoveOutcome.CantGoThere:
                    foreach (var wait in Message(BlockedText))
                    {
                        yield return wait;
                    }
                    break;
            }
            // cbtacts.pas:425-472: the view follows a creature the player moves when it is more than one cell from the middle.
            view.ScrollTo(Canvas, fight, creature, 1);
            PrintInfo(creature, actions);
            finished = actions.TurnOver;
        }
        ManualActions<TCreature>.EndMove(creature);
    }

    // combat.pas:MeleeAttack and cbtacts.pas:ConfirmAttackTarget: the refusal, the question about an ally, then the attack.
    private bool attackMade;

    private IEnumerable<bool> Attack(TCreature creature, TCreature foe, ICombatCommands<TCreature> actions, bool melee)
    {
        attackMade = false;
        var outcome = melee ? actions.MeleeAttack(creature, foe, false) : actions.AimAttack(creature, foe, false);
        if (outcome == AttackOutcome.AskAttackAlly)
        {
            var yes = false;
            foreach (var wait in YesNo(AllyQuestion, answered => yes = answered))
            {
                yield return wait;
            }
            if (yes)
            {
                outcome = melee ? actions.MeleeAttack(creature, foe, true) : actions.AimAttack(creature, foe, true);
            }
        }
        attackMade = outcome == AttackOutcome.Made;
        if (outcome == AttackOutcome.NotWithWeapon)
        {
            foreach (var wait in Message(NotWithWeapon))
            {
                yield return wait;
            }
        }
    }

    /// <summary>Whether Next and Prev fly the aim cursor from one target to the next, as the Krynn games do.</summary>
    protected virtual bool CursorFliesBetweenTargets => false;

    // The playback moves the flight on while the turn waits.
    private IEnumerable<bool> FlyCursor(TCreature from, TCreature to)
    {
        if (CursorFliesBetweenTargets && FlightPath.Cursor(CombatView<TCreature>.CursorSlot, from.X, from.Y, to.X, to.Y) is { } flight)
        {
            view.BeginFlight(Canvas, fight, flight);
            while (view.Flying)
            {
                yield return true;
            }
        }
    }

    // cbtacts.pas:CombatAimMenu (1665-1860) and AimTargetMenu: Next and Prev walk the targets nearest first, Target attacks, Center
    // recentres the view, Exit goes back.
    private IEnumerable<bool> AimMenu(TCreature creature, ICombatCommands<TCreature> actions)
    {
        var (targets, index) = actions.AimTargets(creature);
        if (targets.Count == 0)
        {
            yield break;
        }
        var stop = false;
        var choiceSlot = targets[index] != creature ? 4 : 1;
        while (!stop)
        {
            var target = targets[index];
            view.DrawCursor(Canvas, fight, target.X, target.Y, size: target.IconSize);
            PrintInfo(target, actions);
            text.DisplayString(Canvas, 0, 23, LightGreen, Black, RangeLabel + actions.Distance(creature, target) + "  ");
            List<int> choices = [0, 1, 2];
            if (actions.CanAimAt(creature, target))
            {
                choices.Add(3);
            }
            choices.AddRange([4, 5]);
            foreach (var wait in Ask(AimPrompt, AimWords, choices, Math.Min(choiceSlot, choices.Count)))
            {
                yield return wait;
            }
            if (answerExtended)
            {
                if (answer == 27)
                {
                    stop = true;
                }
                continue;
            }
            switch (answer)
            {
                case 0 or 1:
                    index = (index + (answer == 0 ? 1 : targets.Count - 1)) % targets.Count;
                    foreach (var wait in FlyCursor(target, targets[index]))
                    {
                        yield return wait;
                    }
                    break;
                case 2:
                    {
                        CursorResult cursor = default;
                        foreach (var wait in ManualCursor(creature, actions, actions.AimRange(creature), true, false, true, target.X, target.Y, found => cursor = found))
                        {
                            yield return wait;
                        }
                        if (cursor is { Accepted: true, Target: { } picked })
                        {
                            foreach (var wait in Attack(creature, picked, actions, melee: false))
                            {
                                yield return wait;
                            }
                            stop = attackMade;
                            var found = targets.ToList().IndexOf(picked);
                            if (!stop && found >= 0)
                            {
                                index = found;
                            }
                        }
                        break;
                    }
                case 3:
                    foreach (var wait in Attack(creature, target, actions, melee: false))
                    {
                        yield return wait;
                    }
                    stop = attackMade;
                    break;
                case 4:
                    view.ScrollTo(Canvas, fight, target);
                    break;
                case 5:
                    stop = true;
                    break;
            }
        }
        CanvasText.ClearRect(Canvas, 0, 23, 39, 23);
        view.ScrollTo(Canvas, fight, creature);
    }

    // Next and Prev walk a list of names shown in the side panel; the third word picks, the fourth (or Escape) gives up.
    private IEnumerable<bool> PickFrom(string title, IReadOnlyList<string> names, string words, Action<int> result)
    {
        var index = 0;
        var stop = false;
        result(-1);
        while (!stop)
        {
            text.DisplayString(Canvas, 23, 12, LightGreen, Black, title);
            CanvasText.ClearRect(Canvas, 23, 13, 38, 13);
            var name = names[index];
            text.DisplayString(Canvas, 23, 13, White, Black, name.Length > 16 ? name[..16] : name);
            foreach (var wait in Ask(SpellPrompt, words, [0, 1, 2, 3], 3))
            {
                yield return wait;
            }
            if (answerExtended)
            {
                stop = answer == 27;
                continue;
            }
            switch (answer)
            {
                case 0:
                    index = (index + 1) % names.Count;
                    break;
                case 1:
                    index = (index + names.Count - 1) % names.Count;
                    break;
                case 2:
                    result(index);
                    stop = true;
                    break;
                case 3:
                    stop = true;
                    break;
            }
        }
    }

    // combat.pas:SpeedMenu (567-587): Faster and Slower change the text delay until Exit.
    internal IEnumerable<bool> SpeedMenu()
    {
        var stop = false;
        while (!stop)
        {
            var delay = TextDelay;
            List<int> choices = [];
            if (delay > 0)
            {
                choices.Add(0);
            }
            if (delay < 9)
            {
                choices.Add(1);
            }
            choices.Add(2);
            foreach (var wait in Ask(SpeedLabel + "(" + delay + ") ", SpeedWords, choices))
            {
                yield return wait;
            }
            if (answerExtended)
            {
                stop = answer == 27;
                continue;
            }
            switch (answer)
            {
                case 0:
                    TextDelay = (byte)(delay - 1);
                    break;
                case 1:
                    TextDelay = (byte)(delay + 1);
                    break;
                case 2:
                    stop = true;
                    break;
            }
        }
        TextDelayChanged?.Invoke(TextDelay);
        CanvasText.ClearRect(Canvas, 0, 23, 39, 24);
    }

    // combat.pas:ManualControl, Turn (312-319) over cbtacts.pas:CombatTurnUndead (681-745): the creature turns undead, and what happened is told.
    private IEnumerable<bool> TurnMenu(TCreature creature, ICombatCommands<TCreature> actions)
    {
        foreach (var wait in Message(creature.Character.Name + " " + TurnsUndeadText))
        {
            yield return wait;
        }
        var affected = actions.TurnUndead(creature);
        foreach (var turned in affected)
        {
            // cbtacts.pas:723-725: the view is centred on the creature and its panel is shown.
            view.ScrollTo(Canvas, fight, turned.Creature);
            PrintInfo(turned.Creature, actions);
            foreach (var wait in Message(turned.Creature.Character.Name + " " + (turned.Destroyed ? DestroyedText : TurnedText)))
            {
                yield return wait;
            }
        }
        if (affected.Count == 0)
        {
            foreach (var wait in Message(NothingHappensText))
            {
                yield return wait;
            }
        }
    }

    // combat.pas (DKK) 297-301: UseItemMenu, which stays open until it is left or an item ends the turn.
    private IEnumerable<bool> ItemMenu(TCreature creature, ICombatCommands<TCreature> actions)
    {
        while (PickItem is not null && CarriedItemNames(creature).Count > 0)
        {
            int? used = null;
            foreach (var wait in PickItem(creature, actions.MayUseItems(creature), index => used = index))
            {
                yield return wait;
            }
            actions.AfterView(creature);
            PrintInfo(creature, actions);
            if (used is not { } itemIndex)
            {
                yield break;
            }
            foreach (var wait in UseCarriedItem(creature, actions, itemIndex))
            {
                yield return wait;
            }
            if (actions.TurnOver)
            {
                yield break;
            }
        }
    }

    // viewchar.pas:UseItem (762-830) in combat.
    // PORT DEFECT: viewchar.pas:781-790 prints "uses an item" and then "Item:" on row 23; here the bottom line has both.
    private IEnumerable<bool> UseCarriedItem(TCreature creature, ICombatCommands<TCreature> actions, int itemIndex)
    {
        var spells = actions.ItemSpells(creature, itemIndex);
        if (spells.Count == 0)
        {
            yield break;
        }
        var spell = spells[0];
        if (ItemReadable(creature, itemIndex) && PickScrollSpell is not null)
        {
            // viewchar.pas:769-775: a scroll's spell is picked on the full-screen list, also when it holds only one.
            byte got = 0;
            foreach (var wait in PickScrollSpell(creature, itemIndex, id => got = id))
            {
                yield return wait;
            }
            // As after Cast: the list's bottom row is left by drawing the combat frame again.
            CanvasText.ClearRect(Canvas, 0, 24, 39, 24);
            PrintInfo(creature, actions);
            if (got == 0)
            {
                yield break;
            }
            spell = got;
        }
        else if (spells.Count > 1)
        {
            var chosen = -1;
            foreach (var wait in PickFrom("Spell", spells.Select(id => SpellName(id)).ToList(), SpellWords, picked => chosen = picked))
            {
                yield return wait;
            }
            PrintInfo(creature, actions);
            if (chosen < 0)
            {
                yield break;
            }
            spell = spells[chosen];
        }
        if (!ItemReadable(creature, itemIndex))
        {
            foreach (var wait in Message(UsesAnItem + UsedItemName(creature, itemIndex)))
            {
                yield return wait;
            }
        }
        else if (!actions.MayCastFromItem(creature, itemIndex))
        {
            foreach (var wait in Message(Oops))
            {
                yield return wait;
            }
            yield break;
        }
        foreach (var wait in RunCast(creature, actions, spell, answers => actions.UseItem(creature, itemIndex, spell, answers)))
        {
            yield return wait;
        }
    }

    // cbtacts.pas:CastSpellCombat (1187-1245): the spell is picked, then cast.
    // The games supply PickSpell, the full-screen list of cbtacts.pas:1199 (ViewChar.SpellMenu). Without it, Next and Prev walk the
    // memorized spells in the side panel (the spells are the same, each once).
    private IEnumerable<bool> CastMenu(TCreature creature, ICombatCommands<TCreature> actions)
    {
        if (PickSpell is not null)
        {
            // cbtacts.pas:1206-1207: ViewChar.SpellMenu(0, 1): the full-screen list "Spells in Memory"; the combat screen is drawn again after it
            // (cbtacts.pas:1214-1218).
            byte got = 0;
            foreach (var wait in PickSpell(creature, spell => got = spell))
            {
                yield return wait;
            }
            // The list's "Cast Exit" is on the bottom row, which drawing the combat frame again (rows 0 to 23) leaves.
            CanvasText.ClearRect(Canvas, 0, 24, 39, 24);
            PrintInfo(creature, actions);
            if (got == 0)
            {
                yield break;
            }
            if (!actions.CanCastInCombat(got))
            {
                foreach (var wait in Message(CampOnlySpell))
                {
                    yield return wait;
                }
                yield break;
            }
            foreach (var wait in RunCast(creature, actions, got))
            {
                yield return wait;
            }
            yield break;
        }
        var spells = actions.CastableSpells(creature);
        if (spells.Count == 0)
        {
            yield break;
        }
        var names = spells.Select(spell => SpellName(spell)).ToList();
        var chosen = -1;
        foreach (var wait in PickFrom("Spell", names, SpellWords, picked => chosen = picked))
        {
            yield return wait;
        }
        var picked = chosen < 0 ? (byte)0 : spells[chosen];
        PrintInfo(creature, actions);
        if (picked == 0)
        {
            yield break;
        }
        if (!actions.CanCastInCombat(picked))
        {
            foreach (var wait in Message(CampOnlySpell))
            {
                yield return wait;
            }
            yield break;
        }
        foreach (var wait in RunCast(creature, actions, picked))
        {
            yield return wait;
        }
    }

    // CastSpellCombat's casting (Magic.CastSpell, magic.pas:992-): ask for each aim the spell needs, and for the abort of a given-up aim.
    private IEnumerable<bool> RunCast(TCreature creature, ICombatCommands<TCreature> actions, byte spell) =>
        RunCast(creature, actions, spell == 0 ? creature.SpellCast : spell, answers => actions.Cast(creature, spell, answers), announce: true);

    private IEnumerable<bool> RunCast(
        TCreature creature, ICombatCommands<TCreature> actions, byte aimSpell, Func<IReadOnlyList<ManualActions<TCreature>.CastAnswer>, ManualActions<TCreature>.CastStep> attempt,
        bool announce = false)
    {
        var answers = new List<ManualActions<TCreature>.CastAnswer>();
        while (true)
        {
            var step = attempt(answers);
            if (step.Status == ManualActions<TCreature>.CastStatus.Done)
            {
                break;
            }
            if (step.Status == ManualActions<TCreature>.CastStatus.NeedAim)
            {
                // magic.pas:942-944 (CoK), 1013-1016 (DKK): the announcement comes before the targets are picked.
                if (announce && answers.Count == 0)
                {
                    foreach (var wait in Message(actions.CastMessage))
                    {
                        yield return wait;
                    }
                }

                if (step.Refusal is { } refusal)
                {
                    foreach (var wait in Message(refusal))
                    {
                        yield return wait;
                    }
                }

                AimResult<TCreature>? aim = null;
                foreach (var wait in SpellAim(creature, actions, aimSpell, step.GroundOk, result => aim = result))
                {
                    yield return wait;
                }
                answers.Add(new ManualActions<TCreature>.CastAnswer(aim, false));
            }
            else if (step.Status == ManualActions<TCreature>.CastStatus.NeedFlame)
            {
                // magic.pas:SpellFireShield: MenuHorizontal(flameTypePrompt, flameTypeMenu) until a flame is picked or the player confirms the abort.
                var flame = -1;
                var aborted = false;
                while (flame < 0 && !aborted)
                {
                    // Row 24 still holds the spell list's prompt; the menu draws over only as much as it needs.
                    CanvasText.ClearRect(Canvas, 0, 24, 39, 24);
                    foreach (var wait in Ask(FlameTypePrompt, FlameWords, [0, 1], 1, true))
                    {
                        yield return wait;
                    }
                    if (!answerExtended && answer is 0 or 1)
                    {
                        flame = answer!.Value;
                        continue;
                    }
                    CanvasText.ClearRect(Canvas, 0, 24, 39, 24);
                    foreach (var wait in YesNo(AbortSpellPrompt, result => aborted = result))
                    {
                        yield return wait;
                    }
                }
                answers.Add(new ManualActions<TCreature>.CastAnswer(null, aborted, flame));
            }
            else
            {
                var yes = false;
                foreach (var wait in YesNo(AbortSpellPrompt, result => yes = result))
                {
                    yield return wait;
                }
                answers.Add(new ManualActions<TCreature>.CastAnswer(null, yes));
            }
        }
        CanvasText.ClearRect(Canvas, 0, 23, 39, 23);
        if (actions.TurnOver && creature.SpellCast > 0)
        {
            // cbtacts.pas:1218: CharHlp.PrintCreatureMessage(current, 'Begins Casting', 10, True).
            foreach (var wait in Message(BeginsCasting))
            {
                yield return wait;
            }
        }
        view.ScrollTo(Canvas, fight, creature);
        PrintInfo(creature, actions);
    }

    // cbtacts.pas:CombatAimMenu in spell mode (1665-1860): Next and Prev walk the creatures nearest first, Target takes the one in the cursor
    // when the spell reaches it, Center recentres the view and Exit gives the aim up.
    private IEnumerable<bool> SpellAim(TCreature creature, ICombatCommands<TCreature> actions, byte spell, bool ground, Action<AimResult<TCreature>?> result)
    {
        var (targets, index) = actions.AimTargets(creature);
        var range = actions.SpellRange(creature, spell);
        var stop = false;
        result(null);
        if (targets.Count == 0)
        {
            yield break;
        }
        while (!stop)
        {
            var target = targets[index];
            view.DrawCursor(Canvas, fight, target.X, target.Y, size: target.IconSize);
            PrintInfo(target, actions);
            // magic.pas:PrintCastSpellMsg (2812-2815) put "Spell:" and the spell's name on row 23 before the aim, and AimTargetMenu prints no range for a
            // spell (cbtacts.pas:1431-1432), so the row keeps the name. (The port printed the range for a spell and no name.)
            var distance = actions.Distance(creature, target);
            CanvasText.ClearRect(Canvas, 0, 23, 39, 23);
            text.DisplayString(Canvas, 0, 23, LightGreen, Black, SpellLabel + " " + SpellName(spell));
            List<int> choices = [0, 1, 2];
            if (range == 255 || distance <= range)
            {
                choices.Add(3);
            }
            choices.AddRange([4, 5]);
            foreach (var wait in Ask(AimPrompt, AimWords, choices, choices.Contains(3) ? 4 : 1))
            {
                yield return wait;
            }
            if (answerExtended)
            {
                stop = answer == 27;
                continue;
            }
            switch (answer)
            {
                case 0 or 1:
                    index = (index + (answer == 0 ? 1 : targets.Count - 1)) % targets.Count;
                    foreach (var wait in FlyCursor(target, targets[index]))
                    {
                        yield return wait;
                    }
                    break;
                case 2:
                    {
                        CursorResult cursor = default;
                        foreach (var wait in ManualCursor(creature, actions, range, false, ground, true, target.X, target.Y, found => cursor = found))
                        {
                            yield return wait;
                        }
                        if (cursor.Accepted)
                        {
                            result(new AimResult<TCreature>(cursor.Target, cursor.X, cursor.Y));
                            stop = true;
                        }
                        break;
                    }
                case 3:
                    result(new AimResult<TCreature>(target, target.X, target.Y));
                    stop = true;
                    break;
                case 4:
                    view.ScrollTo(Canvas, fight, target);
                    break;
                case 5:
                    stop = true;
                    break;
            }
        }
        CanvasText.ClearRect(Canvas, 0, 23, 39, 23);
    }

    private readonly record struct CursorResult(bool Accepted, TCreature? Target, int X, int Y);

    // cbtacts.pas:ManualAimCursor (1517-1620): the arrows move a cursor over the arena from the given cell; the cell's creature and the range
    // show, Target takes the cell when it is valid, Exit or Escape gives it up, and the space bar recentres the view.
    private IEnumerable<bool> ManualCursor(
        TCreature creature, ICombatCommands<TCreature> actions, byte range, bool attackMode, bool emptyOk, bool creatureOk, int startX, int startY,
        Action<CursorResult> result)
    {
        var x = startX;
        var y = startY;
        var dx = 0;
        var dy = 0;
        var accepted = false;
        var stop = false;
        cursorActive = true;
        while (!stop)
        {
            x = Math.Clamp(x + dx, 0, 49);
            y = Math.Clamp(y + dy, 0, 24);
            cursorCell = (x, y);
            view.DrawCursor(Canvas, fight, x, y);
            var cell = actions.CursorAt(creature, x, y, range, attackMode, emptyOk, creatureOk);
            if (attackMode && cell.InLine)
            {
                text.DisplayString(Canvas, 0, 23, LightGreen, Black, RangeLabel + cell.Distance + "  ");
            }
            else if (attackMode)
            {
                CanvasText.ClearRect(Canvas, 0, 23, 39, 23);
            }
            if (cell.Target is { } found)
            {
                PrintInfo(found, actions);
            }
            else
            {
                CanvasText.ClearRect(Canvas, 23, 1, 38, 21);
            }
            foreach (var wait in Ask(CursorPrompt, CursorWords, cell.TargetOk ? [0] : [1], 1, allowExit: true))
            {
                yield return wait;
            }
            dx = 0;
            dy = 0;
            if (answerExtended)
            {
                switch (answer)
                {
                    case 72: dy = -1; break;
                    case 73: dx = 1; dy = -1; break;
                    case 77: dx = 1; break;
                    case 81: dx = 1; dy = 1; break;
                    case 80: dy = 1; break;
                    case 79: dx = -1; dy = 1; break;
                    case 75: dx = -1; break;
                    case 71: dx = -1; dy = -1; break;
                    case 27:
                        stop = true;
                        break;
                }
            }
            else if (answer == 0)
            {
                accepted = true;
                stop = true;
                result(new CursorResult(true, cell.Target, x, y));
            }
            else if (answer == 1)
            {
                stop = true;
            }
        }
        cursorActive = false;
        if (!accepted)
        {
            result(new CursorResult(false, null, startX, startY));
        }
        view.DrawCursor(Canvas, fight, accepted ? x : startX, accepted ? y : startY);
    }

    // charhlp.pas:CombatPrintCreatureInfo (1620-1660): the creature's name, hit points, armor class, readied weapon and state in the panel.
    private void PrintInfo(TCreature creature, ICombatCommands<TCreature> actions) => PrintInfo(creature, actions, Canvas);

    internal void PrintInfo(TCreature creature, ICombatCommands<TCreature> actions, IndexedCanvas canvas) =>
        CombatCreaturePanel.Print(canvas, text, panel, Member(creature), actions.WeaponName(creature), CreatureState(creature));
}
