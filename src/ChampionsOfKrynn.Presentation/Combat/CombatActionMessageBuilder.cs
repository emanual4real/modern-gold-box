using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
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
        IReadOnlyList<CombatMessageStep> Events(
            IReadOnlyList<CombatEvent> events,
            string? itemLine = null) =>
            CombatAttackMessageBuilder.Build(
                events,
                nameOf,
                isEnemy ?? (_ => false),
                gameDelay,
                positionOf,
                weaponMissile,
                itemLine);
        var itemLine = UsedItemLine(action);
        if (itemLine is null)
        {
            // The weapon attacks' lines, the spell's steps, "lost a
            // spell", "goes down" and CreatureDowned come from the
            // recorded events.
            var all = new List<CombatMessageStep>(Events(action.Events));
            AddFollowUps(action, nameOf, gameDelay, all);
            return all;
        }

        // viewchar.pas:783-790 UseItem: an item that is not a scroll
        // prints "uses an item" and, in combat, "Item:" with its name on
        // row 23, then pauses and clears the panel. Row 23 stays through
        // the spell until CastSpell clears it (magic.pas:984).
        // SOURCE DEFECT: line 783 passes LightGreen (10) as the panel row;
        // it lands on row 10, where the messages start anyway.
        var spellEvents = action.SpellEvents;
        var before = action.Events.Count -
            spellEvents.Count -
            action.TrailingEvents.Count;
        var steps = new List<CombatMessageStep>(
            Events([.. action.Events.Take(before)]));
        steps.Add(new(
            action.Actor,
            "uses an item",
            PauseSeconds(gameDelay),
            itemLine));
        steps.AddRange(Events(spellEvents, itemLine));
        steps.AddRange(Events(action.TrailingEvents));
        AddFollowUps(action, nameOf, gameDelay, steps);
        return steps;
    }

    /// <summary>
    /// The item named on row 23 while a non-scroll item is used, or null.
    /// </summary>
    private static string? UsedItemLine(CombatEncounterAction action) =>
        action.Decision.Intent == CombatAiIntent.UseItem &&
        !action.CastDelayed &&
        action.Decision.Item is { } item &&
        !ScrollCastingRules.IsReadable(item)
            ? ItemDisplayNameService.Format(item)
            : null;

    /// <summary>
    /// The steps that are not events yet: a failed escape, turn undead
    /// that turned nothing, a yell's taunts and "Begins Casting".
    /// </summary>
    private static void AddFollowUps(
        CombatEncounterAction action,
        Func<CharacterId, string?> nameOf,
        byte gameDelay,
        List<CombatMessageStep> steps)
    {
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
            return;
        }
        if (action.Decision.Intent is (
                CombatAiIntent.UseItem or CombatAiIntent.CastSpell) &&
            action.CastDelayed)
        {
            // cbtacts.pas:1288-1291 CastSpellCombat: a spell with a
            // casting delay prints "Begins Casting" and pauses.
            steps.Add(new(
                action.Actor,
                "Begins Casting",
                PauseSeconds(gameDelay)));
        }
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
    /// charhlp.pas:1270-1287 with effect 0: one pass of four 70 ms frames
    /// of the damage flash, then PauseOnly.
    /// </summary>
    public static double DamageSeconds(byte gameDelay) =>
        4 * EffectFrameSeconds + PauseSeconds(gameDelay);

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
}
