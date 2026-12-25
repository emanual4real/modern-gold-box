using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAiStepService
{
    private static readonly byte[,] DirectionOffsets =
    {
        { 0, 7, 6, 1, 2 },
        { 0, 1, 2, 7, 6 },
        { 7, 1, 0, 6, 2 },
        { 1, 7, 0, 2, 6 },
        { 0, 7, 6, 5, 4 },
        { 0, 1, 2, 3, 4 },
    };

    private static readonly (int X, int Y)[] DirectionSteps =
    [
        (0, -1),
        (1, -1),
        (1, 0),
        (1, 1),
        (0, 1),
        (-1, 1),
        (-1, 0),
        (-1, -1),
    ];

    private readonly IRandom random;

    public CombatAiStepService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public CombatAiStepResult Check(
        CombatSession session,
        CombatantState creature,
        int attempt,
        byte baseDirection)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(attempt, 5);
        var stance = creature.AiStance;
        if (stance is < 1 or > 6)
        {
            throw new ArgumentOutOfRangeException(
                nameof(creature),
                "The source AI stance must be between 1 and 6.");
        }

        var direction = unchecked((byte)(
            (baseDirection +
             DirectionOffsets[stance - 1, attempt - 1]) % 8));
        var delta = DirectionSteps[direction];
        var destinationX = creature.Position.X + delta.X;
        var destinationY = creature.Position.Y + delta.Y;
        CombatPosition? destination =
            CombatCreatureGrid.IsOnArena(destinationX, destinationY)
                ? new CombatPosition(destinationX, destinationY)
                : null;
        // combatai.pas:326-339: ProbeDirection over the shifted footprint;
        // terrain 0 (off the arena) is a flee chance, impassable terrain
        // and an occupied tile fail.
        var probe = session.ProbeDirection(creature, direction);
        if (probe.LeavesArena)
        {
            return new(null, direction, false, true);
        }
        if (probe.MovementCost is not { } terrainCost ||
            probe.Occupant is not null)
        {
            return new(destination, direction, false, false);
        }

        var stepCost = terrainCost *
            (((direction & 1) == 0) ? 2 : 3);
        if (stepCost >= creature.Movement)
        {
            return new(destination, direction, false, false);
        }

        // Lines 340-351: a stinking cloud on any shifted tile balks unless
        // a listed effect, turned state, or a saving throw lets it pass.
        if (probe.StinkingCloud &&
            !creature.Character.HasEffect(
                KnownEffectIds.Animated) &&
            !creature.Character.HasEffect(
                KnownEffectIds.Coughing) &&
            !creature.Character.HasEffect(
                KnownEffectIds.ImmuneParalysisPoison) &&
            !creature.Character.HasEffect(
                KnownEffectIds.MinorGlobe) &&
            !creature.Panicked &&
            // combatai.pas:350: curChar is this creature (combat.pas:204),
            // so effects 8/9/45/46 compare its own alignment.
            !session.EffectsFor(random).RollSave(creature, 0, 0, creature).Saved)
        {
            return new(destination, direction, false, false);
        }
        // Lines 352-356: an acid pool on any shifted tile balks below
        // level 7.
        if (probe.AcidPool &&
            creature.Character.Progression.HighestLevel < 7 &&
            !creature.Character.HasEffect(
                KnownEffectIds.ImmuneParalysisPoison) &&
            !creature.Panicked)
        {
            return new(destination, direction, false, false);
        }

        // DECIDED (user, 2026-12-24, MG-1): combatai.pas (DKK) ProbeStep also balks at a Cloud Kill below level 7,
        // with no saving throw.
        if (probe.Cloudkill &&
            creature.Character.Progression.HighestLevel < 7 &&
            !creature.Character.HasEffect(
                KnownEffectIds.ImmuneParalysisPoison) &&
            !creature.Panicked)
        {
            return new(destination, direction, false, false);
        }

        return new(destination, direction, true, false);
    }
}
