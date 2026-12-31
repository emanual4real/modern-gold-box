namespace ModernGoldBox.Core.Combat;

/// <summary>What <see cref="CombatMoveReactions{TCreature}"/> asks of the game; the source's call is named beside each.</summary>
public interface IMoveReactionServices<TCreature>
    where TCreature : CombatCreature
{
    /// <summary>CharHlp.IsHelpless.</summary>
    bool IsHelpless(TCreature creature);

    /// <summary>The creature holds its ground: entangled (DKK only; a game without the effect answers false).</summary>
    bool IsEntangled(TCreature creature);

    /// <summary>A panicked enemy still strikes one who walks away (PoR, OVL13.PAS:413-493); in the Krynn games it does not.</summary>
    bool PanickedStrikes => false;

    /// <summary>CharHlp.HasRangedWeapon.</summary>
    bool HasRangedWeapon(TCreature creature);

    /// <summary>CharHlp.HasThrowableWeapon.</summary>
    bool HasThrowableWeapon(TCreature creature);

    /// <summary>The character's first attack form has no attack rate, so a free attack uses the second.</summary>
    bool HasNoFirstAttack(TCreature creature);

    /// <summary>CbtActs.MakeAttack(attacker, defender, fromBehind, nil, done): a melee attack.</summary>
    void MeleeAttack(TCreature attacker, TCreature defender, bool fromBehind);

    /// <summary>
    /// A free attack or a guard's attack is about to be made. MakeAttack makes the turn shown and draws the attacker's panel (DKK
    /// cbtacts.pas:895-910).
    /// </summary>
    void ReactionAttack(TCreature attacker)
    {
    }

    /// <summary>The attack is over and the mover is still in the fight: its panel is drawn again (DKK cbtacts.pas:533-535).</summary>
    void ReactionDone(TCreature mover)
    {
    }

    /// <summary>CbtActs.HighestEnemyMovement's CharHlp.RecalcMovement, in half steps.</summary>
    byte RecalcMovement(TCreature creature);

    /// <summary>FxEngine.PutOutOfPlayWithStatus(creature, RUNNING, got away).</summary>
    void GetAway(TCreature creature);

    /// <summary>CbtActs.AttemptFlee's CharHlp.PrintBottomLine(escapeBlockedText).</summary>
    void EscapeBlocked();

    /// <summary>A step was made (GDVars.showTurn draws it, and SoundCommand the step).</summary>
    void Stepped(TCreature creature, int fromX, int fromY);
}

/// <summary>
/// What happens around a move, the same in both games: AttacksOfOpportunity (DKK cbtacts.pas:464-539, CoK 437-529), GuardersAttack
/// (DKK 403-423, CoK 370-389), CombatMoveCreature (DKK 425-462, CoK 391-435), AttemptFlee (DKK 541-559, CoK 531-556) and
/// HighestEnemyMovement (DKK 1363-1380, CoK 1436-1453).
/// </summary>
public sealed class CombatMoveReactions<TCreature>(
    IReadOnlyList<TCreature> creatures,
    TargetFinder<TCreature> targets,
    CombatMovement<TCreature> movement,
    IMoveReactionServices<TCreature> services,
    IRandom random)
    where TCreature : CombatCreature
{
    /// <summary>
    /// Each adjacent enemy that is neither helpless, panicked nor entangled and that the step takes the creature out of reach of gets a
    /// free attack from behind on it.
    /// </summary>
    public void AttacksOfOpportunity(TCreature creature, int direction)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var count = targets.CountTargets(creature, 1, false);
        var candidates = new List<TCreature?>();
        for (var scan = 0; scan < count; scan++)
        {
            if (targets.TargetIndices[scan] is { } foe && !services.IsHelpless(foe) &&
                (!foe.Panicked || services.PanickedStrikes) && !services.IsEntangled(foe))
            {
                candidates.Add(foe);
            }
        }

        // A foe still adjacent from the cell the step reaches is not being left, so it gets no free attack.
        var (dx, dy) = CombatMovement<TCreature>.Delta(direction);
        creature.X += dx;
        creature.Y += dy;
        targets.CountTargets(creature, 1, false);
        creature.X -= dx;
        creature.Y -= dy;
        for (var index = 0; index < candidates.Count; index++)
        {
            if (targets.TargetIndices.Any(still => ReferenceEquals(still, candidates[index])))
            {
                candidates[index] = null;
            }
        }

        foreach (var attacker in candidates)
        {
            if (attacker is null || !creature.Character.InPlay ||
                !targets.CanTarget(attacker, creature, false) ||
                (services.HasRangedWeapon(attacker) && !services.HasThrowableWeapon(attacker)))
            {
                continue;
            }

            for (var scan = (int)attacker.Facing + 6; scan <= (int)attacker.Facing + 10; scan++)
            {
                if (attacker.Initiative > 0 || attacker.AttacksTaken == 0 ||
                    GridDirectionPolicy.IsToward(
                        new GridPoint(attacker.X, attacker.Y),
                        new GridPoint(creature.X, creature.Y),
                        (GridDirection)(scan % 8)))
                {
                    FreeAttack(attacker, creature);
                    break;
                }
            }
        }
    }

    // The attacker uses the attack form that has attacks left (the second when it has no attack rate or both have), makes the attack
    // from behind and gets its target back.
    private void FreeAttack(TCreature attacker, TCreature creature)
    {
        var phase = services.HasNoFirstAttack(attacker) ? 2 : 1;
        if (attacker.AttacksLeft1 > 0)
        {
            phase = 1;
        }

        if (attacker.AttacksLeft2 > 0)
        {
            phase = 2;
        }

        if (phase == 1 && attacker.AttacksLeft1 == 0)
        {
            attacker.AttacksLeft1 = 1;
        }
        else if (phase == 2 && attacker.AttacksLeft2 == 0)
        {
            attacker.AttacksLeft2 = 1;
        }

        attacker.AttackForm = (byte)phase;
        var saved = attacker.Target;
        Strike(attacker, creature, true);
        attacker.Target = saved;
    }

    private void Strike(TCreature attacker, TCreature mover, bool fromBehind)
    {
        services.ReactionAttack(attacker);
        services.MeleeAttack(attacker, mover, fromBehind);
        if (mover.Character.InPlay)
        {
            services.ReactionDone(mover);
        }
    }

    /// <summary>The step in the creature's facing, then the guarders' attacks; a creature down or helpless after them moves no further.</summary>
    public void MoveCreature(TCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var (fromX, fromY) = (creature.X, creature.Y);
        movement.Step(creature, (int)creature.Facing);
        services.Stepped(creature, fromX, fromY);
        GuardersAttack(creature);
        if (!creature.Character.InPlay || services.IsHelpless(creature))
        {
            creature.Movement = 0;
        }
    }

    // Each adjacent enemy that is guarding and not helpless spends its guard on an attack on the mover, while the mover stays up.
    // Unimplemented: the scroll of the view to the mover.
    private void GuardersAttack(TCreature creature)
    {
        var count = targets.CountTargets(creature, 1, false);
        for (var index = 0; index < count; index++)
        {
            if (!creature.Character.InPlay ||
                targets.TargetIndices[index] is not { } guarder || !guarder.Guarding || services.IsHelpless(guarder))
            {
                continue;
            }

            guarder.Guarding = false;
            AttackFacing.Note(guarder, creature);
            // The source leaves the guard's panel up until something else is drawn over it; the port draws the mover's again.
            Strike(guarder, creature, false);
        }
    }

    /// <summary>The highest of the enabled enemies' movement, each in whole steps.</summary>
    public byte HighestEnemyMovement(TCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        byte highest = 0;
        foreach (var other in creatures)
        {
            if (other.Side != creature.Side && other.Character.InPlay)
            {
                highest = Math.Max(highest, (byte)(services.RecalcMovement(other) / 2));
            }
        }

        return highest;
    }

    /// <summary>
    /// With no enemy in reach the creature gets away; otherwise when the fastest enemy is slower than it, or as fast and a die of two
    /// comes up 1. Either way its actions end.
    /// </summary>
    public bool AttemptFlee(TCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var escaped = targets.CountTargets(creature, 255, false) == 0;
        if (!escaped)
        {
            var own = (byte)(services.RecalcMovement(creature) / 2);
            var enemy = HighestEnemyMovement(creature);
            escaped = enemy < own || (enemy == own && new DiceRoller(random).Roll(1, 2) == 1);
        }

        if (escaped)
        {
            services.GetAway(creature);
        }
        else
        {
            services.EscapeBlocked();
        }

        return CombatAi<TCreature>.EndActions(creature);
    }
}
