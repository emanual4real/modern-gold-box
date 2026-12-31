using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Items;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Presentation;

/// <summary>Pool of Radiance's combat menus (OVL08.PAS), which are the shared ones.</summary>
// DECIDED (user, 2026-12-29): the move and aim menus and the speed menu are the shared ones: the move menu shows a Done word
// (OVL08.PAS:376-377 has none), and the speed menu's words are 'Faster Slower' (OVL08.PAS:510-530, 'Slower Faster').
// DECIDED (user, 2026-12-29): the player's turning shows the shared words, "is destroyed" and "nothing happens" (OVL13.PAS:731, 751,
// 'Is destroyed' and 'Nothing Happens...'), and one after another once all are decided.
public sealed class PoolCombatControl(
    CanvasText text, PartyRosterPanel panel, HorizontalMenuView menu, PoolCombatView view, PoolFight fight, byte textDelay)
    : CombatControl<PoolCreature>(text, panel, menu, view, fight, textDelay), IPoolManualControl
{
    // OVL08.PAS:398, 402, and OVL13.PAS:1095 and OVL08.PAS:339.
    protected override string FleeQuestion => "Flee:";

    protected override string BlockedText => "Blocked";

    protected override string AllyQuestion => "Attack Ally: ";

    protected override string ContinueQuestion => "Continue Battle:";

    public new IEnumerable<bool> Turn(PoolCreature creature, ICombatCommands<PoolCreature> actions) =>
        base.Turn(creature, actions);

    protected override IPartyMember Member(PoolCreature creature) => (PoolCharacter)creature.Character;

    protected override string? CreatureState(PoolCreature creature) => PanelState(creature);

    // PORT DEFECT: RES12.PAS:579-581 and 594-596 (DrawCharacterPanel) print 'Hitpoints' and wrap a long weapon line onto
    // the next rows; the shared panel prints "hitpoints" and cuts the weapon to 16 characters.
    /// <summary>RES12.PAS:598-603, the panel's last line: the status of a creature out of the fight, else whether it is
    /// helpless; null for neither.</summary>
    public static string? PanelState(PoolCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        return !creature.Character.InPlay ? CharacterWords.Statuses[(int)creature.Character.Status]
            : creature.IsHeld ? "(Helpless)"
            : null;
    }

    protected override string SpellName(byte spell) =>
        SpellNames.All.ElementAtOrDefault(PoolSpellCaster.Number(spell)) ?? string.Empty;

    protected override IReadOnlyList<string> CarriedItemNames(PoolCreature creature) =>
        [.. creature.Member.Items.Select(item => PoolItemNames.Build(item, readiedColumn: false, DetectsMagic))];

    protected override bool ItemReadable(PoolCreature creature, int itemIndex) =>
        creature.Member.Items[itemIndex].ScrollSpells is not null;

    protected override string UsedItemName(PoolCreature creature, int itemIndex) =>
        PoolItemNames.Build(creature.Member.Items[itemIndex], readiedColumn: false, DetectsMagic);

    private bool DetectsMagic =>
        PoolItemNames.DetectsMagic(fight.Creatures.Select(creature => (PoolCharacter)creature.Character));
}
