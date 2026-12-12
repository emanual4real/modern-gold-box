using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Items;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// Builds the side-panel messages of a combat spell or item action, in the
/// order the original prints them.
/// </summary>
public static class CombatActionMessageBuilder
{
    /// <summary>
    /// charhlp.pas:1279-1281: one flash frame is shown for 70 ms.
    /// </summary>
    public const double EffectFrameSeconds = 0.07;

    public static IReadOnlyList<CombatMessageStep> Build(
        CombatEncounterAction action,
        Func<CharacterId, string?> nameOf,
        byte gameDelay)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(nameOf);
        if (action.Decision.Intent is not (
                CombatAiIntent.UseItem or CombatAiIntent.CastSpell))
        {
            return [];
        }

        var steps = new List<CombatMessageStep>();
        string? itemLine = null;
        if (action.Decision.Intent == CombatAiIntent.UseItem &&
            action.Decision.Item is { } item &&
            !ScrollCastingRules.IsReadable(item))
        {
            // viewchar.pas:783-790 UseItem: an item that is not a scroll
            // prints "uses an item" and, in combat, "Item:" with its name
            // on row 23, then pauses and clears the panel. Row 23 stays
            // until CastSpell clears it (magic.pas:984).
            // SOURCE DEFECT: line 783 passes LightGreen (10) as the panel
            // row; it lands on row 10, where the messages start anyway.
            itemLine = ItemDisplayNameService.Format(item);
            steps.Add(new(
                action.Actor,
                "uses an item",
                PauseSeconds(gameDelay),
                itemLine));
        }

        if (action.Spell is not { } spell)
        {
            return steps;
        }

        foreach (var presentation in TargetMessages(spell))
        {
            if (presentation.Target is not { } target ||
                presentation.Text is not { } text)
            {
                continue;
            }
            var name = nameOf(target);
            var message = name is not null &&
                text.StartsWith(name + " ", StringComparison.Ordinal)
                    ? text[(name.Length + 1)..]
                    : text;
            steps.Add(new(
                target,
                message,
                presentation.EffectAnimation
                    ? EffectSeconds(gameDelay)
                    : PauseSeconds(gameDelay),
                itemLine,
                presentation.EffectAnimation));
        }

        return steps;
    }

    /// <summary>
    /// textrend.pas:514-517 PauseOnly: Delay(gameDelay * 100).
    /// </summary>
    public static double PauseSeconds(byte gameDelay) =>
        gameDelay * 0.1;

    /// <summary>
    /// charhlp.pas:1270-1287: four 70 ms frames, repeated gameDelay + 1
    /// times; with a game delay of 0, one pass and a PauseOnly of 0.
    /// </summary>
    public static double EffectSeconds(byte gameDelay) =>
        (gameDelay + 1) * 4 * EffectFrameSeconds;

    private static IEnumerable<SpellPresentationEvent> TargetMessages(
        CombatSpellEffectResult spell) =>
        (spell.PresentationEvents ?? [])
            .Concat(
                (spell.SideApplications ?? [])
                    .SelectMany(application =>
                        application.PresentationEvents))
            .Where(presentation =>
                presentation.Kind ==
                SpellPresentationEventKind.TargetMessage);
}
