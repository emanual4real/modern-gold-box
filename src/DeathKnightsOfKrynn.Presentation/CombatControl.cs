using Krynn.Core.Combat;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Core.Magic;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>DKK's combat menus: the shared ones, with DKK's names, its leadership window and the aging deaths.</summary>
public sealed class CombatControl(CanvasText text, PartyPanel panel, HorizontalMenuView menu, CombatView view, FightSession fight, byte textDelay = 4)
    : CombatControl<RoundCreature>(text, panel, menu, view, fight, textDelay), IManualControl
{
    private const byte LightGreen = 10;
    private const byte LightMagenta = 13;
    private const byte Yellow = 14;
    private const byte White = 15;
    private const byte Black = 0;

    private static readonly string[] StatusNames = ["Okay", "Animated", "tempgone", "Running", "Unconscious", "Dying", "Dead", "Stoned", "Gone"];

    private readonly CanvasText text = text;
    private readonly PartyPanel panel = panel;

    public IEnumerable<bool> Turn(RoundCreature creature, ManualActions actions) => base.Turn(creature, actions);

    /// <summary>The leadership window of cbtacts.pas:UseLeadership, in DKK's window frame.</summary>
    public void Announce(IndexedCanvas canvas, (RoundCreature Leader, RoundCreature Led) first, DkkFrames frames, IReadOnlyList<int> moonPhases) =>
        Announce(
            canvas, first.Leader.Character.Identity.Name, first.Led.Character.Identity.Name,
            surface => frames.DrawWindowFrame(surface, DkkFrames.WindowLayout.Full, moonPhases));

    protected override IPartyMember Member(RoundCreature creature) => creature.Character;

    protected override string? CreatureState(RoundCreature creature) =>
        !creature.Character.Enabled ? StatusNames[(int)creature.Character.Status]
        : AttackResolver.IsHelpless(creature.Character) ? HelplessText
        : creature.SpellCast > 0 ? CastingText
        : null;

    protected override string SpellName(byte spell) => SpellNames.Get(spell);

    protected override IReadOnlyList<string> CarriedItemNames(RoundCreature creature) =>
        [.. creature.Character.Items.Select(item => ItemNames.Build(item, true, false))];

    protected override bool ItemReadable(RoundCreature creature, int itemIndex) => ItemRules.ItemReadable(creature.Character.Items[itemIndex]);

    protected override string UsedItemName(RoundCreature creature, int itemIndex) =>
        ItemNames.Build(creature.Character.Items[itemIndex], false, false);
}
