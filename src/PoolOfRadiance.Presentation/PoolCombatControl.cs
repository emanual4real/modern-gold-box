using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;

namespace PoolOfRadiance.Presentation;

/// <summary>Pool of Radiance's combat menus (OVL08.PAS, CombatMenu and EndTurnMenu) on the shared ones.</summary>
// PORT DEFECT: the move and aim menus and the speed menu are the shared ones: the move menu shows a Done word
// (OVL08.PAS:376-377 has none), and the speed menu's words are 'Faster Slower' (OVL08.PAS:510-530, 'Slower Faster').
// PORT DEFECT: the player's turning shows the shared words, "is destroyed" and "nothing happens" (OVL13.PAS:731, 751,
// 'Is destroyed' and 'Nothing Happens...'), and one after another once all are decided.
// Unimplemented: View (the sheet of the creature acting), Use and Cast.
public sealed class PoolCombatControl(
    CanvasText text, PartyRosterPanel panel, HorizontalMenuView menu, PoolCombatView view, PoolFight fight, byte textDelay)
    : CombatControl<CombatCreature>(text, panel, menu, view, fight, textDelay), IPoolManualControl
{
    private const string Words = "Move View Aim Use Cast Turn Quick Done";
    private const string DoneWords = "Guard Delay Quit Bandage Speed Exit";

    // The command of each word, as the places of the shared CommandWords; Done asks its own menu.
    private static readonly int[] Commands = [0, 10, 1, 2, 3, 4, 6];
    private static readonly int?[] DoneCommands = [5, 7, 12, 8, 11, null];

    protected override string MenuWords => Words;

    protected override int MenuWordCount => 8;

    // OVL08.PAS:398, 402, and OVL13.PAS:1095 and OVL08.PAS:339.
    protected override string FleeQuestion => "Flee:";

    protected override string BlockedText => "Blocked";

    protected override string AllyQuestion => "Attack Ally: ";

    protected override string ContinueQuestion => "Continue Battle:";

    public new IEnumerable<bool> Turn(CombatCreature creature, ICombatCommands<CombatCreature> actions) =>
        base.Turn(creature, actions);

    // OVL08.PAS:449-482, EndTurnMenu.
    protected override IEnumerable<bool> ResolveCommand(
        int word, CombatCreature creature, ICombatCommands<CombatCreature> actions, Action<int?> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (word < Commands.Length)
        {
            result(Commands[word]);
            yield break;
        }

        List<int> choices = [1, 2];
        if (actions is not PoolManualActions manual || manual.CanGuard(creature))
        {
            choices.Insert(0, 0);
        }

        if (actions is PoolManualActions { CanBandage: true })
        {
            choices.Add(3);
        }

        choices.AddRange([4, 5]);
        foreach (var wait in Ask(string.Empty, DoneWords, choices, allowExit: true))
        {
            yield return wait;
        }

        CanvasText.ClearRect(Canvas, 0, 23, 39, 24);
        result(!AnswerExtended && Answer is { } chosen && chosen < DoneCommands.Length ? DoneCommands[chosen] : null);
    }

    protected override IPartyMember Member(CombatCreature creature) => (PoolCharacter)creature.Character;

    protected override string? CreatureState(CombatCreature creature) =>
        creature.Character.InPlay ? null : CharacterWords.Statuses[(int)creature.Character.Status];

    protected override string SpellName(byte spell) => string.Empty;

    protected override IReadOnlyList<string> CarriedItemNames(CombatCreature creature) => [];

    protected override bool ItemReadable(CombatCreature creature, int itemIndex) => false;

    protected override string UsedItemName(CombatCreature creature, int itemIndex) => string.Empty;
}
