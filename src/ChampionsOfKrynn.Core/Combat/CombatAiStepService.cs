using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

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
        var stance = creature.ArtificialIntelligenceStance;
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
        if (destinationX is < 0 or > CombatPosition.MaximumX ||
            destinationY is < 0 or > CombatPosition.MaximumY)
        {
            return new(null, direction, false, true);
        }
        var destination = new CombatPosition(
            destinationX,
            destinationY);

        var terrainCost =
            session.GetMovementCost(destination);
        if (terrainCost is null ||
            session.IsOccupied(destination, creature))
        {
            return new(destination, direction, false, false);
        }

        var stepCost = terrainCost.Value *
            (((direction & 1) == 0) ? 2 : 3);
        if (stepCost >= creature.Movement)
        {
            return new(destination, direction, false, false);
        }

        var terrain = session.Terrain.GetTerrain(destination);
        if (terrain == CombatTerrainKind.StinkingCloud &&
            !creature.Character.HasEffect(
                KnownEffectIds.Animated) &&
            !creature.Character.HasEffect(
                KnownEffectIds.Coughing) &&
            !creature.Character.HasEffect(
                KnownEffectIds.ImmuneParalysisPoison) &&
            !creature.Character.HasEffect(
                KnownEffectIds.MinorGlobe) &&
            !creature.Turned &&
            !new SavingThrowService(random).Roll(
                creature.Character,
                0).Saved)
        {
            return new(destination, direction, false, false);
        }
        if (terrain == CombatTerrainKind.AcidPool &&
            creature.Character.Progression.HighestLevel < 7 &&
            !creature.Character.HasEffect(
                KnownEffectIds.ImmuneParalysisPoison) &&
            !creature.Turned)
        {
            return new(destination, direction, false, false);
        }

        return new(destination, direction, true, false);
    }
}
