using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The player's turn in a fight (combat.pas:ManualControl, 285-415, with CombatMenu, MoveMenu and the aim menu of cbtacts.pas): the combat
/// menu on the bottom lines, the creature's panel on the right, and the commands carried out through <see cref="ManualActions"/>. It never
/// blocks: <see cref="Turn"/> yields while it waits, and the host feeds it <see cref="PressKey"/> and <see cref="Advance"/>.
/// </summary>
// Unimplemented: the commands Use, Cast, Turn, Yell, View and Speed (they are not offered); the aim menu's Manual cursor; the extended keys
// Alt-M (magic), Ctrl-P and Ctrl-^ (end the round), and the victory cheat; the second panel line of CombatPrintCreatureInfo for the readied
// weapon's description (PrintItemString); the cursor icon and the move and missile animations (E3).
public sealed class CombatControl(CanvasText text, PartyPanel panel, HorizontalMenuView menu, CombatView view, FightSession fight, byte textDelay = 4) : IManualControl
{
    /// <summary>gdconsts.pas:commandChoices (1241).</summary>
    public const string CommandWords = "Move Aim Use Cast Turn Guard Quick@Delay Bandage Yell View Speed End";

    public const string MoveWords = "Done";
    public const string MoveQuery = "move/attack, move left = ";
    public const string AimWords = "Next Prev Manual Target Center Exit";
    public const string AimPrompt = "aim: ";
    public const string RangeLabel = "range = ";
    public const string FleePrompt = "flee ? ";
    public const string AttackAllyPrompt = "attack ally? ";
    public const string CantGoThere = "cant't go there";
    public const string NotWithWeapon = "not with that weapon";
    public const string HitPointsHeader = "hitpoints";
    public const string ArmorClassHeader = "AC";
    public const string HelplessText = "(helpless)";
    public const string CastingText = "(casting)";

    private static readonly string[] StatusNames = ["Okay", "Animated", "tempgone", "Running", "Unconscious", "Dying", "Dead", "Stoned", "Gone"];

    private const byte LightGreen = 10;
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

    private readonly MessagePause pause = new(text) { TextDelay = textDelay };
    private byte? answer;
    private bool answerExtended;

    /// <summary>A menu or a message is waiting for the player.</summary>
    public bool Waiting => menu.IsOpen || pause.IsWaiting;

    /// <summary>The message's clock.</summary>
    public void Advance(IndexedCanvas canvas, double milliseconds) => pause.Advance(canvas, milliseconds);

    /// <summary>A key for the open menu, or for the message that waits for one.</summary>
    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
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

    /// <summary>The player's turn is under way: the control draws the arena itself.</summary>
    public bool InTurn { get; private set; }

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
        PrintInfo(creature, actions);
        var done = false;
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
                    continue;
                }
                if (answer is { } value && value < 13)
                {
                    chosen = value;
                    break;
                }
            }
            CanvasText.ClearRect(canvas, 0, 23, 39, 24);
            switch (chosen)
            {
                case 0:
                    foreach (var wait in MoveMenu(creature, actions))
                    {
                        yield return wait;
                    }
                    break;
                case 1:
                    foreach (var wait in AimMenu(creature, actions))
                    {
                        yield return wait;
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
                case 12:
                    actions.End(creature);
                    break;
            }
            done = actions.TurnOver;
            if (!done)
            {
                view.ScrollTo(canvas, fight, creature);
                PrintInfo(creature, actions);
            }
        }
    }

    private IndexedCanvas canvas = null!;

    /// <summary>The canvas the control draws on.</summary>
    public void Attach(IndexedCanvas canvas) => canvas = canvas;

    // MenuCore.EnableChoices / AppendChoice, then MenuHorizontal: the words of the choices offered, until one is answered.
    private IEnumerable<bool> Ask(string label, string words, IReadOnlyList<int> choices, int selected = 1)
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
        menu.Open(canvas, label, words);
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
            view.ScrollTo(canvas, fight, creature);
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
            List<int> choices = [0, 1];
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
