namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// The per-turn navigation memory of a computer creature's movement steps:
/// GDVars.lastMoveDir and GDVars.stuckCount, reset when an AiMoveAttack
/// turn begins (combatai.pas:485-486), and AiMoveStep's stuck handling
/// (combatai.pas:422-440).
/// </summary>
public sealed class CombatAiNavigation
{
    /// <summary>The reset value of lastMoveDir (combatai.pas:485): no
    /// earlier step, so no step reverses it.</summary>
    public const byte NoDirection = 8;

    private readonly CombatTargetAcquisitionService targetAcquisition;
    private readonly Action<CombatantState> finishRound;

    /// <param name="targetAcquisition">CbtActs.AcquireTarget.</param>
    /// <param name="finishRound">CombatAi.FinishRound (combatai.pas:590-598),
    /// which always returns True.</param>
    public CombatAiNavigation(
        CombatTargetAcquisitionService targetAcquisition,
        Action<CombatantState> finishRound)
    {
        this.targetAcquisition = targetAcquisition ??
            throw new ArgumentNullException(nameof(targetAcquisition));
        this.finishRound = finishRound ??
            throw new ArgumentNullException(nameof(finishRound));
    }

    public byte LastMoveDirection { get; private set; } = NoDirection;

    public byte StuckCount { get; private set; }

    /// <summary>
    /// combatai.pas:421-440: settles the step AiCanStep found (null or not
    /// walkable when all five attempts failed, attempt = 6). Having no step,
    /// or a step back along lastMoveDir, counts as stuck; a walkable step
    /// then becomes lastMoveDir whether or not it is taken. Returns true
    /// when the creature takes the step: it is walkable and the stuck
    /// handling did not complete the action.
    /// </summary>
    public bool Resolve(
        CombatSession session,
        CombatantState actor,
        CombatAiStepResult? step)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(actor);
        if (step is not { CanStep: true, Destination: not null })
        {
            // Lines 424 and 441-442: attempt = 6 is stuck, and the step
            // is not taken.
            RegisterStuck(session, actor);
            return false;
        }
        // Line 426: reversing the last step. Directions are 0-7, so
        // (direction + 4) mod 8 never equals the reset value 8.
        var complete =
            LastMoveDirection == (step.Direction + 4) % 8 &&
            RegisterStuck(session, actor);
        // Line 439: attempt < 6 records the direction even when the stuck
        // handling completed the action.
        LastMoveDirection = step.Direction;
        return !complete;
    }

    /// <summary>
    /// combatai.pas:427-437. Returns the local actionComplete: true when the
    /// creature stops moving (third stuck) or finishes its round after
    /// failing to find a new target (second stuck).
    /// </summary>
    private bool RegisterStuck(
        CombatSession session,
        CombatantState actor)
    {
        // Line 427: Inc on a byte.
        StuckCount = unchecked((byte)(StuckCount + 1));
        // Line 428.
        actor.ArtificialIntelligenceStance =
            (byte)(actor.ArtificialIntelligenceStance % 6 + 1);
        if (StuckCount <= 1)
        {
            return false;
        }
        // Line 430.
        actor.Target = null;
        if (StuckCount > 2)
        {
            // Lines 431-433: movement only; initiative is kept, so the
            // creature may still attack later in its turn.
            actor.Movement = 0;
            return true;
        }
        // Lines 434-435: AcquireTarget(character, 255, 1, 0).
        if (targetAcquisition.Acquire(
                session,
                actor,
                range: 255,
                relaxed: true,
                forceNew: false))
        {
            return false;
        }
        finishRound(actor);
        return true;
    }
}
