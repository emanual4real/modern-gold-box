namespace ModernGoldBox.Core.Combat;

/// <summary>What the start of a round needs from the game: the arena, the effects engine and the item tables.</summary>
public interface IRoundStartServices<in TCreature>
    where TCreature : CombatCreature
{
    /// <summary>CbtMap.ProbeDirection(creature, CENTER, ...): the creature stands in a stinking cloud.</summary>
    bool InStinkingCloud(TCreature creature);

    /// <summary>CbtActs.RecalcAttacksLeft: sets <see cref="CombatCreature.AttacksLeft1"/>.</summary>
    void RecalcAttacksLeft(TCreature creature);

    /// <summary>Runs the creature's MOVE_ATTACK_RATE effects (condition 18) on a rate and returns what they leave.</summary>
    byte AdjustMoveAttackRate(TCreature creature, byte rate);

    /// <summary>The creature's movement for the round, in half steps.</summary>
    byte RecalcMovement(TCreature creature);
}

/// <summary>cbtacts.pas BeginRound (CoK 206-240, DKK 269-300; the same but for how movement is worked out).</summary>
public static class CombatRoundStart
{
    /// <summary>A side that is surprised loses this much initiative.</summary>
    private const int SurprisePenalty = 6;

    private const int HighestInitiative = 20;

    /// <summary>
    /// Resets a creature's per-round state and rolls its initiative. Its guard, target and flanking counts stay: the guard and
    /// the counts end when its own turn begins (combat.pas CreatureAction: CoK 197-199, DKK 244-246).
    /// </summary>
    /// <param name="surpriseMask">zone1^.surprise: bit 0 the party's side, bit 1 the monsters.</param>
    /// <param name="roundNumber">GDVars.roundNumber: the rounds completed, so 0 in the first round.</param>
    public static void BeginRound<TCreature>(
        TCreature creature,
        byte surpriseMask,
        int roundNumber,
        DiceRoller dice,
        IRoundStartServices<TCreature> services)
        where TCreature : CombatCreature
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(dice);
        ArgumentNullException.ThrowIfNull(services);
        creature.SpellCast = 0;
        creature.CanCast = !services.InStinkingCloud(creature);
        creature.CanUseItem = true;
        creature.Attacked = false;
        creature.AttackForm = 2;
        services.RecalcAttacksLeft(creature);
        // DECIDED (user, 2026-12-23, Fix; CH-D2): CoK's rule (cbtacts.pas:227) for both games; DKK's source never sets the sweep budget.
        creature.SweepTargets = creature.Character.AttackLevel;
        creature.AttacksLeft2 = AttackRateRules.AttacksFromRate(
            services.AdjustMoveAttackRate(creature, creature.Character.SecondaryAttackRate),
            roundNumber);
        creature.Initiative = creature.Character.InPlay
            ? Initiative(dice.Roll(1, 6), creature.Character.Dexterity, creature.Side, surpriseMask)
            : (sbyte)0;
        creature.Movement = services.RecalcMovement(creature);
    }

    /// <summary>The die plus the dexterity adjustment, at least 1; less 6 when surprised, and a result outside 0 to 20 becomes 0.</summary>
    public static sbyte Initiative(int roll, byte dexterity, CombatSide side, byte surpriseMask)
    {
        var initiative = Math.Max(1, roll + DexterityRules.MissileAdjustment(dexterity));
        if ((surpriseMask & ((int)side + 1)) != 0)
        {
            initiative -= SurprisePenalty;
        }
        return initiative is < 0 or > HighestInitiative ? (sbyte)0 : (sbyte)initiative;
    }
}
