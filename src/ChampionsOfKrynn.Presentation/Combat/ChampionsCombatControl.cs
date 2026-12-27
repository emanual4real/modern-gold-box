using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>CoK's combat menus: the shared ones, with CoK's names and what the panel says of a creature.</summary>
// Unimplemented: the announcement of the knights' leadership, and detect magic's mark on the item names.
public sealed class ChampionsCombatControl(
    CanvasText text, PartyRosterPanel panel, HorizontalMenuView menu, ChampionsCombatView view, ICombatScene<CombatantState> fight,
    byte textDelay = 4)
    : ModernGoldBox.Presentation.CombatControl<CombatantState>(text, panel, menu, view, fight, textDelay)
{
    // gdconsts.pas:400-401 statusNames.
    private static readonly string[] StatusNames =
        ["Okay", "Animated", "tempgone", "Running", "Unconscious", "Dying", "Dead", "Stoned", "Gone"];

    protected override IPartyMember Member(CombatantState creature) => new PartyMemberView(creature.Character);

    protected override string? CreatureState(CombatantState creature) =>
        !creature.Character.InPlay ? StatusNames[(int)creature.Character.Status]
        : CombatActionPolicy.IsHelpless(creature) ? HelplessText
        : creature.SpellCast > 0 ? CastingText
        : null;

    protected override string SpellName(byte spell) =>
        KnownSpellDefinitions.Find(new SpellId((SpellKind)spell))?.Name ?? string.Empty;

    protected override IReadOnlyList<string> CarriedItemNames(CombatantState creature) =>
        [.. creature.Character.Inventory.Select(item => ItemDisplayNameService.Format(item, inventoryView: true))];

    protected override bool ItemReadable(CombatantState creature, int itemIndex) =>
        ScrollCastingRules.IsReadable(creature.Character.Inventory[itemIndex]);

    protected override string UsedItemName(CombatantState creature, int itemIndex) =>
        ItemDisplayNameService.Format(creature.Character.Inventory[itemIndex]);
}
