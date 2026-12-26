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
    public const string LeadershipTitle = "  Using leadership ability ";

    private const byte LightGreen = 10;
    private const byte LightMagenta = 13;
    private const byte Yellow = 14;
    private const byte White = 15;
    private const byte Black = 0;

    private static readonly string[] StatusNames = ["Okay", "Animated", "tempgone", "Running", "Unconscious", "Dying", "Dead", "Stoned", "Gone"];

    private readonly CanvasText text = text;
    private readonly PartyPanel panel = panel;

    public IEnumerable<bool> Turn(RoundCreature creature, ManualActions actions) => base.Turn(creature, actions);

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
        AwaitAnnouncement();
    }

    /// <summary>combat.pas:AgingDeaths (148-178): each warning and death notice in the panel on the right, until a key.</summary>
    public IEnumerable<bool> ShowAging(IReadOnlyList<AgingPage<RoundCreature>> pages)
    {
        var window = new MessageWindow(text);
        foreach (var page in pages)
        {
            CanvasText.ClearRect(Canvas, 23, 10, 38, 21);
            CanvasText.ClearRect(Canvas, 0, 24, 39, 24);
            if (page.Kind == AgingPageKind.Creature)
            {
                // charhlp.pas:PrintCreatureMessage (1009-1027).
                panel.DisplayCreatureName(Canvas, page.Creature.Character, 23, 10, false, InterfaceState.InCombat);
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
