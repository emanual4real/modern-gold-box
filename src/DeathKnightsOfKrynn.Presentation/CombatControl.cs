using Krynn.Core.Combat;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Audio;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Magic;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The player's turn in a fight (combat.pas:ManualControl, 285-415, with CombatMenu, MoveMenu and the aim menu of cbtacts.pas): the combat
/// menu on the bottom lines, the creature's panel on the right, and the commands carried out through <see cref="ManualActions"/>. It never
/// blocks: <see cref="Turn"/> yields while it waits, and the host feeds it <see cref="PressKey"/> and <see cref="Advance"/>.
/// </summary>
// Audited 2026-12-23: every command of the menu (Move, Aim, Use, Cast, Turn, Guard, Quick, Delay, Bandage, Yell, View, Speed, End) and the aim
// menu's Manual cursor are built. Unimplemented: the extended keys Ctrl-P and Ctrl-^ (end the round) (the victory cheat is built, in developer mode only);
// the second panel line of CombatPrintCreatureInfo for the readied weapon's description (PrintItemString); the move and missile animations (E3).
public sealed class CombatControl(CanvasText text, PartyPanel panel, HorizontalMenuView menu, CombatView view, FightSession fight, byte textDelay = 4) : IManualControl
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
    public const string HitPointsHeader = "hitpoints";
    public const string ArmorClassHeader = "AC";
    public const string HelplessText = "(helpless)";
    public const string CastingText = "(casting)";
    // gdconsts.pas:637-639 magicOnMsg and magicOffMsg.
    public const string MagicOnText = "magic on";
    public const string MagicOffText = "magic off";
    private const char MagicKey = (char)50;
    public const string SpellWords = "Next Prev Cast Exit";
    public const string ItemWords = "Next Prev Use Exit";
    public const string UsesAnItem = "uses an item: ";
    public const string Oops = "oops!";
    public const string SpeedLabel = "game speed: ";
    public const string SpeedWords = "Faster Slower Exit";
    public const string LeadershipTitle = "  Using leadership ability ";
    private const byte Yellow = 14;
    public const string PressToContinue = "Press button or enter to continue";
    public const string WantsToKill = "wants to kill ";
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

    private static readonly string[] StatusNames = ["Okay", "Animated", "tempgone", "Running", "Unconscious", "Dying", "Dead", "Stoned", "Gone"];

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
    public bool Paging { get; private set; }

    /// <summary>
    /// combat.pas:346-350 (the player's turn) and combatai.pas:510-514 (the computer's): Alt-M turns the computer's casting for party
    /// members on quick fight on or off, and the bottom line says which.
    /// </summary>
    // SOURCE DEFECT: combatai.pas:503-510 reads the key after the extended prefix without telling them apart, so during a computer turn a
    // plain '2' does the same as Alt-M (scan code 50).
    public void ToggleMagic(IndexedCanvas canvas) => PartyPanel.PrintBottomLine(canvas, pause, FlipMagic());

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
    private RoundCreature? mover;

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

    /// <summary>The player's turn is under way: the control draws the arena itself.</summary>
    public bool InTurn { get; private set; }

    private bool announcing;

    /// <summary>The leadership announcement is up and waits for a key.</summary>
    public bool Announcing => announcing;

    /// <summary>Told when the announcement is dismissed, so the host draws the arena again.</summary>
    public Action? AnnouncementClosed { get; set; }

    /// <summary>
    /// cbtacts.pas:UseLeadership (2229-2245): the window "Using leadership ability" with the first knight's "leads" line, until a key.
    /// </summary>
    // The window is shown only when a knight's LeadershipRoll succeeds (cbtacts.pas:2188-2205, 2219-2227), as in the source, and before the fight starts
    // (combat.pas:81). PORT DEFECT: the text is written with DisplayString, not DisplayMessageWindow's wrapping (cbtacts.pas:2232-2234).
    public void Announce(IndexedCanvas canvas, (RoundCreature Leader, RoundCreature Led) first, DkkFrames frames, IReadOnlyList<int> moonPhases)
    {
        frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, moonPhases);
        CanvasText.ClearRect(canvas, 1, 1, 38, 22);
        text.DisplayString(canvas, 1, 1, LightMagenta, Black, LeadershipTitle);
        text.DisplayString(canvas, 1, 3, White, Black, first.Leader.Character.Identity.Name + " leads " + first.Led.Character.Identity.Name + ".");
        // textrend.pas:DisplayAndPause (439-447): the prompt goes on the status row (24, column 0) below the frame, whose bottom border is row 23.
        text.PrintSpaces(canvas, 0, 24, Black, 40);
        text.DisplayString(canvas, 0, 24, LightMagenta, Black, PressToContinue);
        announcing = true;
    }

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
    public Func<RoundCreature, IEnumerable<bool>>? ViewSheet { get; set; }

    /// <summary>
    /// The host shows the full-screen spell list of cbtacts.pas:CastSpellCombat (viewchar.pas:SpellMenu) for the creature, yields while it is open and
    /// gives the spell picked (0 for none); without it the choice is made in the side panel.
    /// </summary>
    public Func<RoundCreature, Action<byte>, IEnumerable<bool>>? PickSpell { get; set; }

    public const string ContinueBattlePrompt = "continue battle? ";

    // combat.pas:446-448: MenuCore.YesNoMenu(continueBattle, noKey), asked when the party has won.
    public IEnumerable<bool> ContinueBattle(Action<bool> result)
    {
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        return YesNo(ContinueBattlePrompt, result);
    }

    /// <summary>combat.pas:AgingDeaths (148-178): each warning and death notice in the panel on the right, until a key.</summary>
    public IEnumerable<bool> ShowAging(IReadOnlyList<AgingPage<RoundCreature>> pages)
    {
        var window = new MessageWindow(text);
        foreach (var page in pages)
        {
            CanvasText.ClearRect(canvas, 23, 10, 38, 21);
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
            if (page.Kind == AgingPageKind.Creature)
            {
                // charhlp.pas:PrintCreatureMessage (1009-1027).
                panel.DisplayCreatureName(canvas, page.Creature.Character, 23, 10, false, InterfaceState.InCombat);
                window.Print(canvas, 23, 11, 38, 21, LightGreen, Black, true, page.Text);
            }
            else
            {
                window.Print(canvas, 23, 14, 38, 21, page.Kind == AgingPageKind.Witness ? Yellow : White, Black, true, page.Text);
            }
            text.DisplayString(canvas, 0, 24, LightMagenta, Black, PressToContinue);
            Paging = true;
            while (Paging)
            {
                yield return true;
            }
        }
        CanvasText.ClearRect(canvas, 23, 10, 38, 21);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
    }

    public IEnumerable<bool> Turn(RoundCreature creature, ManualActions actions)
    {
        InTurn = true;
        try
        {
            foreach (var wait in PlayTurn(creature, actions))
            {
                yield return wait;
            }
        }
        finally
        {
            InTurn = false;
        }
    }

    private IEnumerable<bool> PlayTurn(RoundCreature creature, ManualActions actions)
    {
        if (!creature.Character.Enabled)
        {
            actions.End(creature);
            yield break;
        }
        // combat.pas:CreatureAction (254-257): the view is centred on the creature whose turn it is, with the cursor on it (DisplayMapViewCentered, delta 2, cursor True) before its info
        // is printed; the party's turns are always shown (showTurn).
        view.DrawCursor(canvas, fight, creature.X, creature.Y, 2);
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
            byte chosen;
            while (true)
            {
                foreach (var wait in Ask(string.Empty, CommandWords, choices))
                {
                    yield return wait;
                }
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
                if (answer is { } value && value < 13)
                {
                    chosen = value;
                    break;
                }
            }
            CanvasText.ClearRect(canvas, 0, 23, 39, 24);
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
                    foreach (var angry in actions.Yell(creature))
                    {
                        foreach (var wait in Message(angry.Character.Identity.Name + " " + WantsToKill + creature.Character.Identity.Name))
                        {
                            yield return wait;
                        }
                    }
                    break;
                case 10:
                    if (ViewSheet is not null)
                    {
                        foreach (var wait in ViewSheet(creature))
                        {
                            yield return wait;
                        }
                        actions.AfterView(creature);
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
                view.DrawCursor(canvas, fight, creature.X, creature.Y, 2);
                PrintInfo(creature, actions);
            }
        }
    }

    private IndexedCanvas canvas = null!;

    /// <summary>The canvas the control draws on.</summary>
    public void Attach(IndexedCanvas canvas) => this.canvas = canvas;

    // MenuCore.EnableChoices / AppendChoice, then MenuHorizontal: the words of the choices offered, until one is answered.
    private IEnumerable<bool> Ask(string label, string words, IReadOnlyList<int> choices, int selected = 1, bool allowExit = false)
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
        menu.Open(canvas, label, words, allowExit);
        while (answer is null)
        {
            yield return true;
        }
    }

    // MenuCore.YesNoMenu(prompt, noKey): true for yes.
    private IEnumerable<bool> YesNo(string prompt, Action<bool> result)
    {
        answer = null;
        menu.OpenYesNo(canvas, prompt, 1);
        while (answer is null)
        {
            yield return true;
        }
        result(answer == 0);
    }

    // charhlp.pas:PrintBottomLine: the message for the text delay, then cleared.
    private IEnumerable<bool> Message(string message)
    {
        PartyPanel.PrintBottomLine(canvas, pause, message);
        while (pause.IsWaiting)
        {
            yield return true;
        }
    }

    // combat.pas:MoveMenu (450-540).
    private IEnumerable<bool> MoveMenu(RoundCreature creature, ManualActions actions)
    {
        var start = actions.BeginMove(creature);
        var finished = false;
        mover = creature;
        inMoveMenu = true;
        while (!finished)
        {
            CanvasText.ClearRect(canvas, 24, 24, 39, 24);
            foreach (var wait in Ask(MoveQuery + creature.Movement / 2, MoveWords, [0]))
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
                view.ScrollTo(canvas, fight, creature);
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
                view.Sound?.Invoke(SoundCommands.Step);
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
                    foreach (var wait in YesNo(FleePrompt, yes => flee = yes))
                    {
                        yield return wait;
                    }
                    if (flee)
                    {
                        actions.Flee(creature);
                    }
                    break;
                case MoveOutcome.CantGoThere:
                    foreach (var wait in Message(CantGoThere))
                    {
                        yield return wait;
                    }
                    break;
            }
            // cbtacts.pas:425-472: the view follows a creature the player moves when it is more than one cell from the middle.
            view.ScrollTo(canvas, fight, creature, 1);
            PrintInfo(creature, actions);
            finished = actions.TurnOver;
        }
        ManualActions.EndMove(creature);
    }

    // combat.pas:MeleeAttack and cbtacts.pas:ConfirmAttackTarget: the refusal, the question about an ally, then the attack.
    private bool attackMade;

    private IEnumerable<bool> Attack(RoundCreature creature, RoundCreature foe, ManualActions actions, bool melee)
    {
        attackMade = false;
        var outcome = melee ? actions.MeleeAttack(creature, foe, false) : actions.AimAttack(creature, foe, false);
        if (outcome == AttackOutcome.AskAttackAlly)
        {
            var yes = false;
            foreach (var wait in YesNo(AttackAllyPrompt, answered => yes = answered))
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

    // cbtacts.pas:CombatAimMenu (1665-1860) and AimTargetMenu: Next and Prev walk the targets nearest first, Target attacks, Center
    // recentres the view, Exit goes back.
    private IEnumerable<bool> AimMenu(RoundCreature creature, ManualActions actions)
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
            view.DrawCursor(canvas, fight, target.X, target.Y);
            PrintInfo(target, actions);
            text.DisplayString(canvas, 0, 23, LightGreen, Black, RangeLabel + actions.Distance(creature, target) + "  ");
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
                case 0:
                    index = (index + 1) % targets.Count;
                    break;
                case 1:
                    index = (index + targets.Count - 1) % targets.Count;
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
                    view.ScrollTo(canvas, fight, target);
                    break;
                case 5:
                    stop = true;
                    break;
            }
        }
        CanvasText.ClearRect(canvas, 0, 23, 39, 23);
        view.ScrollTo(canvas, fight, creature);
    }

    // Next and Prev walk a list of names shown in the side panel; the third word picks, the fourth (or Escape) gives up.
    private IEnumerable<bool> PickFrom(string title, IReadOnlyList<string> names, string words, Action<int> result)
    {
        var index = 0;
        var stop = false;
        result(-1);
        while (!stop)
        {
            text.DisplayString(canvas, 23, 12, LightGreen, Black, title);
            CanvasText.ClearRect(canvas, 23, 13, 38, 13);
            var name = names[index];
            text.DisplayString(canvas, 23, 13, White, Black, name.Length > 16 ? name[..16] : name);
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
    private IEnumerable<bool> SpeedMenu()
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
        CanvasText.ClearRect(canvas, 0, 23, 39, 24);
    }

    // combat.pas:ManualControl, Turn (312-319) over cbtacts.pas:CombatTurnUndead (681-745): the creature turns undead, and what happened is told.
    private IEnumerable<bool> TurnMenu(RoundCreature creature, ManualActions actions)
    {
        foreach (var wait in Message(creature.Character.Identity.Name + " " + TurnsUndeadText))
        {
            yield return wait;
        }
        var affected = actions.TurnUndead(creature);
        foreach (var turned in affected)
        {
            foreach (var wait in Message(turned.Creature.Character.Identity.Name + " " + (turned.Destroyed ? DestroyedText : TurnedText)))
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

    // viewchar.pas:UseItemMenu (417-567) and UseItem (762-830) in combat: the Use choice only.
    // PORT DEFECT: viewchar.pas:417-567 show the items as the vertical list with Ready, Use, Drop, Halve and Join; here Next and Prev walk the
    // items in the side panel and only Use is offered (Unimplemented: the other choices), and "uses an item" is the bottom line with the item's name.
    private IEnumerable<bool> ItemMenu(RoundCreature creature, ManualActions actions)
    {
        if (!actions.MayUseItems(creature) || creature.Character.Items.Count == 0)
        {
            yield break;
        }
        var items = creature.Character.Items;
        var names = items.Select(item => ItemNames.Build(item, true, false)).ToList();
        var itemIndex = -1;
        foreach (var wait in PickFrom("Item", names, ItemWords, picked => itemIndex = picked))
        {
            yield return wait;
        }
        PrintInfo(creature, actions);
        if (itemIndex < 0)
        {
            yield break;
        }
        var spells = actions.ItemSpells(creature, itemIndex);
        if (spells.Count == 0)
        {
            yield break;
        }
        var spell = spells[0];
        if (spells.Count > 1)
        {
            var chosen = -1;
            foreach (var wait in PickFrom("Spell", spells.Select(id => SpellNames.Get(id)).ToList(), SpellWords, picked => chosen = picked))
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
        if (!ItemRules.ItemReadable(creature.Character.Items[itemIndex]))
        {
            foreach (var wait in Message(UsesAnItem + ItemNames.Build(creature.Character.Items[itemIndex], false, false)))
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
    // PORT DEFECT: cbtacts.pas:1199 picks the spell on ViewChar.SpellMenu, a full-screen list; here Next and Prev walk the memorized spells
    // in the side panel (the spells are the same, each once).
    private IEnumerable<bool> CastMenu(RoundCreature creature, ManualActions actions)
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
            PrintInfo(creature, actions);
            if (got == 0)
            {
                yield break;
            }
            if (!ManualActions.CastInCombat(got))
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
        var names = spells.Select(spell => SpellNames.Get(spell)).ToList();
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
        if (!ManualActions.CastInCombat(picked))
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
    private IEnumerable<bool> RunCast(RoundCreature creature, ManualActions actions, byte spell) =>
        RunCast(creature, actions, spell == 0 ? creature.SpellCast : spell, answers => actions.Cast(creature, spell, answers));

    private IEnumerable<bool> RunCast(
        RoundCreature creature, ManualActions actions, byte aimSpell, Func<IReadOnlyList<ManualActions.CastAnswer>, ManualActions.CastStep> attempt)
    {
        var answers = new List<ManualActions.CastAnswer>();
        while (true)
        {
            var step = attempt(answers);
            if (step.Status == ManualActions.CastStatus.Done)
            {
                break;
            }
            if (step.Status == ManualActions.CastStatus.NeedAim)
            {
                AimResult? aim = null;
                foreach (var wait in SpellAim(creature, actions, aimSpell, step.GroundOk, result => aim = result))
                {
                    yield return wait;
                }
                answers.Add(new ManualActions.CastAnswer(aim, false));
            }
            else if (step.Status == ManualActions.CastStatus.NeedFlame)
            {
                // magic.pas:SpellFireShield: MenuHorizontal(flameTypePrompt, flameTypeMenu) until a flame is picked or the player confirms the abort.
                var flame = -1;
                var aborted = false;
                while (flame < 0 && !aborted)
                {
                    // Row 24 still holds the spell list's prompt; the menu draws over only as much as it needs.
                    CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                    foreach (var wait in Ask(FlameTypePrompt, FlameWords, [0, 1], 1, true))
                    {
                        yield return wait;
                    }
                    if (!answerExtended && answer is 0 or 1)
                    {
                        flame = answer!.Value;
                        continue;
                    }
                    CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                    foreach (var wait in YesNo(AbortSpellPrompt, result => aborted = result))
                    {
                        yield return wait;
                    }
                }
                answers.Add(new ManualActions.CastAnswer(null, aborted, flame));
            }
            else
            {
                var yes = false;
                foreach (var wait in YesNo(AbortSpellPrompt, result => yes = result))
                {
                    yield return wait;
                }
                answers.Add(new ManualActions.CastAnswer(null, yes));
            }
        }
        CanvasText.ClearRect(canvas, 0, 23, 39, 23);
        if (actions.TurnOver && creature.SpellCast > 0)
        {
            // cbtacts.pas:1218: CharHlp.PrintCreatureMessage(current, 'Begins Casting', 10, True).
            foreach (var wait in Message(BeginsCasting))
            {
                yield return wait;
            }
        }
        view.ScrollTo(canvas, fight, creature);
        PrintInfo(creature, actions);
    }

    // cbtacts.pas:CombatAimMenu in spell mode (1665-1860): Next and Prev walk the creatures nearest first, Target takes the one in the cursor
    // when the spell reaches it, Center recentres the view and Exit gives the aim up.
    private IEnumerable<bool> SpellAim(RoundCreature creature, ManualActions actions, byte spell, bool ground, Action<AimResult?> result)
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
            view.DrawCursor(canvas, fight, target.X, target.Y);
            PrintInfo(target, actions);
            // magic.pas:PrintCastSpellMsg (2812-2815) put "Spell:" and the spell's name on row 23 before the aim, and AimTargetMenu prints no range for a
            // spell (cbtacts.pas:1431-1432), so the row keeps the name. (The port printed the range for a spell and no name.)
            var distance = actions.Distance(creature, target);
            CanvasText.ClearRect(canvas, 0, 23, 39, 23);
            text.DisplayString(canvas, 0, 23, LightGreen, Black, CombatMessageText.SpellLabel + " " + SpellNames.Get(spell));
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
                case 0:
                    index = (index + 1) % targets.Count;
                    break;
                case 1:
                    index = (index + targets.Count - 1) % targets.Count;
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
                            result(new AimResult(cursor.Target, cursor.X, cursor.Y));
                            stop = true;
                        }
                        break;
                    }
                case 3:
                    result(new AimResult(target, target.X, target.Y));
                    stop = true;
                    break;
                case 4:
                    view.ScrollTo(canvas, fight, target);
                    break;
                case 5:
                    stop = true;
                    break;
            }
        }
        CanvasText.ClearRect(canvas, 0, 23, 39, 23);
    }

    private readonly record struct CursorResult(bool Accepted, RoundCreature? Target, int X, int Y);

    // cbtacts.pas:ManualAimCursor (1517-1620): the arrows move a cursor over the arena from the given cell; the cell's creature and the range
    // show, Target takes the cell when it is valid, Exit or Escape gives it up, and the space bar recentres the view.
    private IEnumerable<bool> ManualCursor(
        RoundCreature creature, ManualActions actions, byte range, bool attackMode, bool emptyOk, bool creatureOk, int startX, int startY,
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
            view.DrawCursor(canvas, fight, x, y);
            var cell = actions.CursorAt(creature, x, y, range, attackMode, emptyOk, creatureOk);
            if (attackMode && cell.InLine)
            {
                text.DisplayString(canvas, 0, 23, LightGreen, Black, RangeLabel + cell.Distance + "  ");
            }
            else if (attackMode)
            {
                CanvasText.ClearRect(canvas, 0, 23, 39, 23);
            }
            if (cell.Target is { } found)
            {
                PrintInfo(found, actions);
            }
            else
            {
                CanvasText.ClearRect(canvas, 23, 1, 38, 21);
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
        view.DrawCursor(canvas, fight, accepted ? x : startX, accepted ? y : startY);
    }

    // charhlp.pas:CombatPrintCreatureInfo (1620-1660): the creature's name, hit points, armor class, readied weapon and state in the panel.
    private void PrintInfo(RoundCreature creature, ManualActions actions)
    {
        var character = creature.Character;
        CanvasText.ClearRect(canvas, 23, 1, 38, 21);
        panel.DisplayCreatureName(canvas, character, 23, 1, false, InterfaceState.InCombat);
        text.DisplayString(canvas, 23, 3, LightGreen, Black, HitPointsHeader);
        panel.PrintHitPoints(canvas, character, 33, 3, false, false);
        text.DisplayString(canvas, 23, 5, LightGreen, Black, ArmorClassHeader);
        panel.PrintArmorClass(canvas, character, 26, 5);
        var row = 6;
        if (actions.WeaponName(creature) is { } weapon)
        {
            text.DisplayString(canvas, 23, 7, LightGreen, Black, weapon.Length > 16 ? weapon[..16] : weapon);
            row = 8;
        }
        if (!character.Enabled)
        {
            text.DisplayString(canvas, 23, row + 1, White, Black, StatusNames[(int)character.Status]);
        }
        else if (AttackResolver.IsHelpless(creature.Character))
        {
            text.DisplayString(canvas, 23, row + 1, White, Black, HelplessText);
        }
        else if (creature.SpellCast > 0)
        {
            text.DisplayString(canvas, 23, row + 1, White, Black, CastingText);
        }
    }

}
