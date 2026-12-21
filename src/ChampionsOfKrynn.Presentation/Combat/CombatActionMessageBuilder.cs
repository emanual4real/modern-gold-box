using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// Builds the side-panel messages of a combat spell or item action, in the
/// order the original prints them.
/// </summary>
public static class CombatActionMessageBuilder
{
    /// <summary>
    /// How long one spell or damage flash frame is shown.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT: user override (2026-12-21): the source shows a frame for
    /// 70 ms (charhlp.pas:1279-1281); the port plays the flashes 25% faster.
    /// </remarks>
    public const double EffectFrameSeconds = 0.056;

    /// <summary>
    /// Every line of the action comes from its ordered events
    /// (<see cref="CombatEncounterAction.Events"/>): weapon attacks,
    /// "uses an item" and the item line, the spell's steps, "lost a spell",
    /// "goes down", CreatureDowned, a yell's taunts, "Begins Casting",
    /// "Escape is blocked" and "Nothing Happens...".
    /// </summary>
    public static IReadOnlyList<CombatMessageStep> Build(
        CombatEncounterAction action,
        Func<CharacterId, string?> nameOf,
        byte gameDelay,
        Func<CharacterId, bool>? isEnemy = null,
        Func<CharacterId, CombatPosition?>? positionOf = null,
        Func<CharacterId, bool>? isReadyToTrain = null)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(nameOf);
        return CombatAttackMessageBuilder.Build(
            action.Events,
            nameOf,
            isEnemy ?? (_ => false),
            gameDelay,
            positionOf,
            isReadyToTrain);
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
