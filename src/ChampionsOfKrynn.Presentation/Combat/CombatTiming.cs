namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// The fixed Delay calls of combat presentation. PauseOnly (gameDelay x
/// 100 ms) is <see cref="CombatActionMessageBuilder.PauseSeconds"/>, the
/// skull flash <see cref="CombatDownedAnimation"/>, the effect flash
/// <see cref="CombatActionMessageBuilder.EffectSeconds"/> and missile
/// flights <see cref="CombatMovingIconAnimation"/>.
/// </summary>
public static class CombatTiming
{
    /// <summary>
    /// cbtacts.pas:914 MakeAttack: Delay(100) with the attacker in its
    /// attack frame, before any missile and the swings.
    /// </summary>
    public const double AttackFrameSeconds = 0.1;

    /// <summary>
    /// combat.pas:296-297 (quick fight for the whole party) and 569-571
    /// (Auto): ClearBottomLine, then Delay(200) before the computer takes
    /// over.
    /// </summary>
    public const double AutoControlSeconds = 0.2;

    /// <summary>
    /// The pause for each drawn computer step at one game-speed step.
    /// PORT DEFECT: the source has no Delay here (combatai.pas:443-455,
    /// cbtacts.pas:391-435); this stands in for the time the original
    /// machines took to redraw the view. The pause scales with the game
    /// speed setting on the user's instruction (2026-12-20), at a quarter
    /// of PauseOnly's gameDelay x 100 ms, so the default speed 4 keeps the
    /// earlier 100 ms.
    /// </summary>
    public const double ComputerStepSecondsPerSpeed = 0.025;

    /// <summary>
    /// How long a drawn computer step stays up: 0 at game speed 0 (the
    /// fastest), up to 225 ms at 9 (the slowest).
    /// </summary>
    public static double ComputerStepSeconds(byte gameDelay) =>
        Math.Min(gameDelay, (byte)9) * ComputerStepSecondsPerSpeed;
}
