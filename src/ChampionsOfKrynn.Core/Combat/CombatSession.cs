using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatSession
{
    public const int TurnFinishedInitiative = 20;

    private readonly List<CombatantState> combatants;
    private readonly List<CombatantState> order = [];
    private readonly ICombatArenaMap? arenaMap;
    private readonly IRandom random;
    private int currentIndex;

    public CombatSession(
        IEnumerable<CombatantState> combatants,
        IRandom random,
        byte roundLimit = 15,
        ICombatArenaMap? arenaMap = null)
    {
        ArgumentNullException.ThrowIfNull(combatants);
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        this.arenaMap = arenaMap;
        ArgumentOutOfRangeException.ThrowIfZero(roundLimit);
        this.combatants = combatants.ToList();
        if (this.combatants.Count == 0)
        {
            throw new ArgumentException("Combat requires at least one combatant.", nameof(combatants));
        }

        if (this.combatants
            .Select(combatant => combatant.Character.Identity.Id)
            .Distinct()
            .Count() != this.combatants.Count)
        {
            throw new ArgumentException("Combatant identities must be unique.", nameof(combatants));
        }

        if (this.combatants.Select(combatant => combatant.Position).Distinct().Count() !=
            this.combatants.Count)
        {
            throw new ArgumentException("Combatants must occupy distinct cells.", nameof(combatants));
        }

        RoundLimit = roundLimit;
    }

    public IReadOnlyList<CombatantState> Combatants => combatants;
    public IReadOnlyList<CombatantState> Order => order;
    public byte RoundLimit { get; }
    public int Round { get; private set; }
    public bool IsActive { get; private set; }
    public CombatantState? Current =>
        currentIndex < 0 || currentIndex >= order.Count ? null : order[currentIndex];

    public void Start()
    {
        if (IsActive)
        {
            throw new InvalidOperationException("Combat is already active.");
        }

        IsActive = true;
        Round = 0;
    }

    public IReadOnlyList<CombatantState> BeginRound(byte surpriseMask = 0)
    {
        EnsureActive();
        if (Round >= RoundLimit)
        {
            throw new InvalidOperationException("The combat round limit has been reached.");
        }

        Round++;
        order.Clear();
        foreach (var combatant in combatants)
        {
            ResetForRound(combatant, surpriseMask);
            InsertInInitiativeOrder(combatant);
        }

        currentIndex = 0;
        return order;
    }

    public bool AdvanceTurn()
    {
        EnsureActive();
        currentIndex++;
        return currentIndex < order.Count;
    }

    public void EndCurrentTurn()
    {
        var current = Current ??
            throw new InvalidOperationException("There is no current combat turn.");
        current.Initiative = TurnFinishedInitiative;
    }

    public bool CanTarget(
        CharacterId actor,
        CharacterId target,
        bool allowSameSide = false)
    {
        var actorState = Find(actor);
        var targetState = Find(target);
        return actorState.IsInPlay &&
            targetState.IsInPlay &&
            actorState.Character.Identity.Id != targetState.Character.Identity.Id &&
            (allowSameSide || actorState.Side != targetState.Side);
    }

    public bool SetTarget(
        CharacterId actor,
        CharacterId target,
        bool allowSameSide = false)
    {
        if (!CanTarget(actor, target, allowSameSide))
        {
            return false;
        }

        Find(actor).Target = Find(target).Character.Identity.Id;
        return true;
    }

    public bool TryMove(CharacterId id, CombatPosition destination)
    {
        var combatant = Find(id);
        var terrainCost = arenaMap is null ? 1 : arenaMap.GetMovementCost(destination);
        var movementCost = StepCost(combatant.Position, destination, terrainCost);
        var adjacent = Math.Abs(destination.X - combatant.Position.X) <= 1 &&
            Math.Abs(destination.Y - combatant.Position.Y) <= 1 &&
            destination != combatant.Position;
        if (!adjacent ||
            !combatant.IsInPlay ||
            movementCost is null or <= 0 ||
            combatants.Any(other =>
                other != combatant && other.Position == destination))
        {
            return false;
        }

        combatant.Movement = movementCost > combatant.Movement
            ? (byte)0
            : checked((byte)(combatant.Movement - movementCost.Value));
        combatant.MoveTo(destination);
        return true;
    }

    public IReadOnlyList<CombatPosition> ReachableCells(
        CharacterId id,
        Func<CombatPosition, int?> movementCost)
    {
        ArgumentNullException.ThrowIfNull(movementCost);
        var combatant = Find(id);
        if (!combatant.IsInPlay)
        {
            return [];
        }

        var reachable = new List<CombatPosition>();
        for (var y = 0; y <= CombatPosition.MaximumY; y++)
        {
            for (var x = 0; x <= CombatPosition.MaximumX; x++)
            {
                var destination = new CombatPosition(x, y);
                if (destination == combatant.Position ||
                    combatants.Any(other =>
                        other != combatant && other.Position == destination))
                {
                    continue;
                }

                var path = GridPathfinder.Find(
                    new(combatant.Position.X, combatant.Position.Y),
                    new(x, y),
                    (from, to) =>
                        to.X is < 0 or > CombatPosition.MaximumX ||
                        to.Y is < 0 or > CombatPosition.MaximumY
                            ? null
                            : StepCost(
                                new(from.X, from.Y),
                                new(to.X, to.Y),
                                movementCost(new(to.X, to.Y))),
                    point => combatants.Any(other =>
                        other != combatant &&
                        other.Position == new CombatPosition(point.X, point.Y)));
                if (path.Cost > 0 && path.Cost <= combatant.Movement)
                {
                    reachable.Add(destination);
                }
            }
        }

        return reachable;
    }

    public int CountInPlay(CombatSide side) =>
        combatants.Count(combatant =>
            combatant.Side == side && combatant.IsInPlay);

    public void End()
    {
        EnsureActive();
        IsActive = false;
        order.Clear();
        currentIndex = -1;
    }

    private void ResetForRound(CombatantState combatant, byte surpriseMask)
    {
        combatant.QueuedSpell = null;
        combatant.CanCast = true;
        combatant.ItemUseAllowed = true;
        combatant.MadeAttack = false;
        combatant.AttackPhase = 2;
        combatant.Guarding = false;
        combatant.Movement =
            CombatantState.CalculateRoundMovement(combatant.Character.Progression.MovementBase);
        combatant.Target = null;
        combatant.FlankCount = 0;
        combatant.FlankSpread = 0;
        if (!combatant.IsInPlay)
        {
            combatant.Initiative = 0;
            return;
        }

        var initiative = Math.Max(
            1,
            random.Next(1, 6) + combatant.InitiativeModifier);
        var surpriseBit = combatant.Side == CombatSide.Player ? 1 : 0;
        if ((surpriseMask & surpriseBit) != 0)
        {
            initiative -= 6;
        }

        combatant.Initiative = initiative is < 0 or > TurnFinishedInitiative
            ? 0
            : initiative;
    }

    private void InsertInInitiativeOrder(CombatantState combatant)
    {
        var index = 0;
        while (index < order.Count)
        {
            var existing = order[index];
            if (combatant.Initiative > existing.Initiative ||
                (combatant.Initiative == existing.Initiative && random.Next(1, 2) == 1))
            {
                break;
            }

            index++;
        }

        order.Insert(index, combatant);
    }

    private void EnsureActive()
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Combat has not started.");
        }
    }

    private CombatantState Find(CharacterId id) =>
        combatants.SingleOrDefault(combatant =>
            combatant.Character.Identity.Id == id) ??
        throw new InvalidOperationException($"Combatant {id.Value} is not in this combat.");

    private static int? StepCost(
        CombatPosition from,
        CombatPosition to,
        int? terrainCost)
    {
        if (terrainCost is null or <= 0)
        {
            return null;
        }

        var diagonal = from.X != to.X && from.Y != to.Y;
        return checked(terrainCost.Value * (diagonal ? 3 : 2));
    }
}
