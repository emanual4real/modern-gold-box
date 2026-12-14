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
        byte gameDelay,
        Func<CharacterId, bool>? isEnemy = null,
        Func<CharacterId, CombatPosition?>? positionOf = null,
        CombatMissilePresentation? weaponMissile = null)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(nameOf);
        // The weapon attacks' lines, "lost a spell", "goes down" and
        // CreatureDowned come from the recorded events.
        var steps = new List<CombatMessageStep>(
            CombatAttackMessageBuilder.Build(
                action.Events,
                nameOf,
                isEnemy ?? (_ => false),
                gameDelay,
                positionOf,
                weaponMissile));
        if (action.Flee is { Escaped: false })
        {
            // cbtacts.pas:552: a failed escape prints on the bottom line.
            steps.Add(BottomLine(action.Actor, "Escape is blocked", gameDelay));
        }
        if (action.TurnUndead is { AnyTurned: false })
        {
            // cbtacts.pas:729-730.
            steps.Add(BottomLine(action.Actor, "Nothing Happens...", gameDelay));
        }
        if (action.Decision.Intent == CombatAiIntent.Yell)
        {
            // fxengine.pas:230-243 YellTaunt prints nothing for the
            // kender; each creature taunted gets AddEffectWithMessage's
            // PrintNameStringAnim with the effect flash and
            // "wants to kill <name>".
            var yeller = nameOf(action.Actor);
            foreach (var taunted in action.Taunted ?? [])
            {
                steps.Add(new(
                    taunted,
                    $"wants to kill {yeller}",
                    EffectSeconds(gameDelay),
                    EffectAnimation: true));
            }
            return steps;
        }
        if (action.Decision.Intent is not (
                CombatAiIntent.UseItem or CombatAiIntent.CastSpell))
        {
            return steps;
        }
        if (action.CastDelayed)
        {
            // cbtacts.pas:1288-1291 CastSpellCombat: a spell with a
            // casting delay prints "Begins Casting" and pauses.
            steps.Add(new(
                action.Actor,
                "Begins Casting",
                PauseSeconds(gameDelay)));
            return steps;
        }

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

        foreach (var presentation in SpellSteps(spell))
        {
            if (presentation.Kind ==
                    SpellPresentationEventKind.ProjectileAnimation)
            {
                // magic.pas:964 (and 1147-1153 for each further target):
                // CombatAnimateMovingIcon(..., 4, 30) with picture 18.
                if (presentation.Origin is { } from &&
                    presentation.Destination is { } to)
                {
                    steps.Add(new(
                        action.Actor,
                        string.Empty,
                        0,
                        itemLine,
                        Missile: new(
                            from,
                            to,
                            CombatPresentationCueService.SpellMissilePicture,
                            CombatPresentationCueService.SpellMissileFrameCount,
                            CombatPresentationCueService.SpellMissilePace)));
                }
                continue;
            }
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

    /// <summary>
    /// charhlp.pas:965-971 PrintBottomLine: row 24 in LightGreen for
    /// PauseOnly, the side panel left as it is.
    /// </summary>
    public static CombatMessageStep BottomLine(
        CharacterId creature,
        string text,
        byte gameDelay) =>
        new(
            creature,
            string.Empty,
            PauseSeconds(gameDelay),
            Lines: [],
            BottomLine: text);

    // PORT DEFECT: CastMessage events are filtered out, so an effect-74
    // miscast (magic.pas:935-941) shows nothing in combat. The original's
    // PrintCastSpellMsg (magic.pas:2606-2612) prints "Casts a Spell" on
    // the panel and "Spell:" plus the name on row 23, ignoring the
    // 'miscasts' text; CombatSpellCommand's "<name> miscasts <spell>" text
    // does not match it either.
    private static IEnumerable<SpellPresentationEvent> SpellSteps(
        CombatSpellEffectResult spell) =>
        (spell.PresentationEvents ?? [])
            .Concat(
                (spell.SideApplications ?? [])
                    .SelectMany(application =>
                        application.PresentationEvents))
            .Where(presentation =>
                presentation.Kind is
                    SpellPresentationEventKind.TargetMessage or
                    SpellPresentationEventKind.ProjectileAnimation);
}
