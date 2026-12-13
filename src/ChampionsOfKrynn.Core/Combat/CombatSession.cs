using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatSession
{
    public const int TurnFinishedInitiative = 20;

    private static readonly (int X, int Y)[][] IconFootprintOffsets =
    [
        [],
        [(0, 0)],
        [(0, 0), (0, 1)],
        [(0, 0), (1, 0)],
        [(0, 0), (1, 0), (0, 1), (1, 1)],
    ];

    private readonly List<CombatantState> combatants;
    private readonly List<CombatantState> order = [];
    private readonly ICombatArenaMap? arenaMap;
    private readonly CombatTerrainState terrain;
    private readonly ReadiedItemQuery? readiedItemQuery;
    private readonly IRandom random;
    private readonly DiceRoller damageDice;
    private readonly EffectModifierService effectModifiers = new();
    private readonly List<CharacterId> explosionQueue = [];
    private readonly List<CombatDownedBody> downedBodies = [];
    private readonly Dictionary<CharacterId, List<Item>> disarmedWeapons = [];
    private int currentIndex;

    public CombatSession(
        IEnumerable<CombatantState> combatants,
        IRandom random,
        byte roundLimit = 15,
        ICombatArenaMap? arenaMap = null,
        ushort partyMovementModifier = 0,
        ReadiedItemQuery? readiedItemQuery = null,
        CombatTerrainState? terrain = null)
    {
        ArgumentNullException.ThrowIfNull(combatants);
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        damageDice = new(this.random);
        this.arenaMap = arenaMap;
        this.terrain = terrain ?? new(arenaMap);
        this.readiedItemQuery = readiedItemQuery;
        PartyMovementModifier = partyMovementModifier;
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
    public IReadOnlyList<CharacterId> ExplosionQueue => explosionQueue;
    public CombatTerrainState Terrain => terrain;
    public bool IsExplosionBusy { get; private set; }
    public byte ExplosionCount => checked((byte)explosionQueue.Count);
    public IReadOnlyList<CombatDownedBody> DownedBodies => downedBodies;
    public byte RoundLimit { get; }
    public ushort PartyMovementModifier { get; }
    public int Round { get; private set; }
    public bool IsActive { get; private set; }
    public bool HasArenaMap => arenaMap is not null;
    public CombatantState? Current =>
        currentIndex < 0 || currentIndex >= order.Count ? null : order[currentIndex];
    public CombatTeamCounts TeamCounts =>
        CombatTeamRules.Count(combatants);

    public IReadOnlyList<GridTargetEntry<CombatantState>> GetAdjacentEnemyTargets(
        CharacterId attackerId)
    {
        var attacker = Find(attackerId);
        var targets = GridTargetListBuilder.Build(
            new(attacker.Position.X, attacker.Position.Y),
            GetIconSize(attacker),
            range: 1,
            GridDirection.Any,
            combatants
                .Where(combatant => combatant.IsInPlay)
                .Select(combatant =>
                    new GridTargetCandidate<CombatantState>(
                        combatant,
                        new(combatant.Position.X, combatant.Position.Y),
                        GetIconSize(combatant))),
            point => arenaMap?.GetBlockingLevel(
                new(point.X, point.Y)) ?? 0,
            arenaMap?.GetClearance(attacker.Position) ?? int.MaxValue,
            ignoreTerrain: arenaMap is null);
        return CombatTargetListRules.CountTargets(attacker, targets);
    }

    /// <summary>
    /// cbtacts.pas:1752-1765 BuildAimTargets: BuildTargetList from the
    /// aimer's icon at radius 127 in any direction (terrain line of sight
    /// from any of its tiles to any of the target's), sorted nearest first
    /// (pathing.pas SortTargets), keeping those CanTarget allows. The
    /// aimer itself, at distance 0, is first. Range and weapon limits are
    /// applied by the Aim menu, not here.
    /// </summary>
    public IReadOnlyList<CombatantState> GetAimTargets(
        CharacterId attackerId)
    {
        var attacker = Find(attackerId);
        return CollectSpellTargets(
                attacker.Position,
                GetIconSize(attacker),
                range: 127)
            .Select(entry => entry.Target)
            .Where(candidate =>
                CanTarget(
                    attackerId,
                    candidate.Character.Identity.Id,
                    allowSameSide: true))
            .ToArray();
    }

    public int? GetMovementCost(CombatPosition position) =>
        arenaMap?.GetMovementCost(position) ?? 1;

    /// <summary>
    /// cbtmap.pas:230-247 BuildArenaArrays: a snapshot of the creature grid
    /// for the current combatant states.
    /// </summary>
    public CombatCreatureGrid BuildCreatureGrid() =>
        CombatCreatureGrid.Build(combatants);

    /// <summary>
    /// cbtmap.pas:249-258 GetArenaContents (creature half): the creature
    /// whose icon covers the cell, ignoring <paramref name="except"/>.
    /// </summary>
    public bool IsOccupied(
        CombatPosition position,
        CombatantState? except = null) =>
        GetArenaOccupant(position) is { } occupant &&
        !ReferenceEquals(occupant, except);

    /// <summary>
    /// cbtmap.pas:249-258 GetArenaContents (creature half).
    /// </summary>
    public CombatantState? GetArenaOccupant(CombatPosition position) =>
        BuildCreatureGrid().GetOccupant(position);

    /// <summary>
    /// cbtmap.pas:468-514 ProbeDirection: each tile of the creature's icon
    /// footprint shifted one step in <paramref name="direction"/> (0-7, or
    /// 8 for its own cells, gdconsts.pas:482-486).
    /// </summary>
    public CombatProbeResult ProbeDirection(
        CombatantState creature,
        int direction) =>
        ProbeDirection(
            BuildCreatureGrid(),
            creature,
            creature.Position,
            direction);

    internal CombatProbeResult ProbeDirection(
        CombatCreatureGrid grid,
        CombatantState creature,
        CombatPosition origin,
        int direction)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentOutOfRangeException.ThrowIfNegative(direction);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(direction, 8);
        CombatantState? occupant = null;
        var leavesArena = false;
        // Lines 483-485: terrain 23 and a highest cost of 1 to start.
        int highestCost = 1;
        int terrainCost = SourceCombatTerrainCatalog
            .Get(DefaultTerrainId)
            .MovementCost;
        var stinkingCloud = false;
        var acidPool = false;
        foreach (var tile in CombatCreatureGrid.GetFootprint(
                     creature,
                     origin))
        {
            var x = tile.X + DirectionDeltaX[direction];
            var y = tile.Y + DirectionDeltaY[direction];
            var found = grid.GetOccupant(x, y);
            if (found is not null && !ReferenceEquals(found, creature))
            {
                occupant = found;
            }
            // Lines 499-500: off the arena (terrain 0) sticks once seen,
            // and later tiles report no cloud or pool.
            if (leavesArena || !CombatCreatureGrid.IsOnArena(x, y))
            {
                leavesArena = true;
                continue;
            }
            var position = new CombatPosition(x, y);
            switch (terrain.GetTerrain(position))
            {
                case CombatTerrainKind.StinkingCloud:
                    stinkingCloud = true;
                    break;
                case CombatTerrainKind.AcidPool:
                    acidPool = true;
                    break;
                default:
                    var cost = GetTerrainMovementCost(position);
                    if (cost >= highestCost)
                    {
                        highestCost = cost;
                        terrainCost = cost;
                    }
                    break;
            }
        }
        return new(
            occupant,
            leavesArena,
            leavesArena || terrainCost == ImpassableMovementCost
                ? null
                : terrainCost,
            stinkingCloud,
            acidPool);
    }

    private const byte DefaultTerrainId = 23;
    private const byte CorpseTerrainId = 31;
    private const int ImpassableMovementCost = byte.MaxValue;

    private static readonly int[] DirectionDeltaX =
        [0, 1, 1, 1, 0, -1, -1, -1, 0];

    private static readonly int[] DirectionDeltaY =
        [-1, -1, 0, 1, 1, 1, 0, -1, 0];

    /// <summary>
    /// The source terrainInfo movement cost of the cell's terrain, 255 for
    /// impassable. A corpse cell holds terrain 31 (cbtmap.pas:559).
    /// </summary>
    private int GetTerrainMovementCost(CombatPosition position)
    {
        if (terrain.GetTerrain(position) == CombatTerrainKind.Corpse)
        {
            return SourceCombatTerrainCatalog
                .Get(CorpseTerrainId)
                .MovementCost;
        }
        if (arenaMap is null)
        {
            return 1;
        }
        return arenaMap.GetMovementCost(position) ??
            ImpassableMovementCost;
    }

    /// <summary>
    /// The direction 0-7 of a one-cell step, or null when
    /// <paramref name="to"/> is not adjacent to <paramref name="from"/>.
    /// </summary>
    public static int? StepDirection(
        CombatPosition from,
        CombatPosition to)
    {
        var deltaX = to.X - from.X;
        var deltaY = to.Y - from.Y;
        for (var direction = 0; direction < 8; direction++)
        {
            if (DirectionDeltaX[direction] == deltaX &&
                DirectionDeltaY[direction] == deltaY)
            {
                return direction;
            }
        }
        return null;
    }

    public CombatAcidPoolNode? CreateAcidPool(
        CombatantState creature,
        byte? instanceId = null)
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (creature.Character.CurrentHitPoints > 0 || creature.IsInPlay)
        {
            return null;
        }

        instanceId ??= (byte)creature.Character.Effects.Count(effect =>
            effect.Id == KnownEffectIds.RemoveAcidPool);
        return terrain.CreateAcidPool(
            creature.Character.Identity.Id,
            instanceId.Value,
            creature.Position,
            GetDownedPositions());
    }

    public bool ClearStinkingCloud(CharacterId owner, byte strength)
    {
        return terrain.ClearStinkingCloud(
            owner,
            (byte)(strength / 16),
            GetDownedPositions());
    }

    public bool DrainAcidPool(CharacterId owner, byte instanceId)
    {
        return terrain.DrainAcidPool(owner, instanceId, GetDownedPositions());
    }

    /// <summary>
    /// combatst.pas:776-787 PlaceAllCreatures: a party member placed while
    /// out of play becomes a body on its cell (corpse terrain, a downed
    /// entry), except in a duel.
    /// </summary>
    public void RecordStartingBodies(bool duel = false)
    {
        if (duel)
        {
            return;
        }
        foreach (var combatant in combatants.Where(
                     candidate => !candidate.IsInPlay))
        {
            RecordDownedCreature(combatant);
        }
    }

    public void Start()
    {
        if (IsActive)
        {
            throw new InvalidOperationException("Combat is already active.");
        }

        foreach (var combatant in combatants)
        {
            combatant.ClearTransientState();
        }

        var conditionService =
            new CombatEffectConditionService(random);
        foreach (var combatant in combatants)
        {
            conditionService.Dispatch(this, combatant, 8);
        }
        foreach (var combatant in combatants)
        {
            conditionService.Dispatch(this, combatant, 24);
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

    public CombatTurnPreparationResult PrepareTurn(
        CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        if (!ReferenceEquals(Current, combatant))
        {
            throw new InvalidOperationException(
                "Only the current combatant can prepare its turn.");
        }

        combatant.FlankCount = 0;
        combatant.FlankSpread = 0;
        combatant.Guarding = false;
        var conditions = new List<CombatEffectConditionResult>();
        var conditionService =
            new CombatEffectConditionService(random);
        conditions.Add(conditionService.Dispatch(
            this,
            combatant,
            7));
        if (combatant.Initiative == 0)
        {
            return new(conditions, false);
        }

        if (combatant.Initiative ==
            TurnFinishedInitiative)
        {
            combatant.Initiative = 19;
        }
        conditions.Add(conditionService.Dispatch(
            this,
            combatant,
            15));
        if (combatant.QueuedSpell is null)
        {
            conditions.Add(conditionService.Dispatch(
                this,
                combatant,
                21));
        }
        return new(
            conditions,
            combatant.Initiative > 0);
    }

    public void ReorderCurrentAfterCastDelay()
    {
        var current = Current ??
            throw new InvalidOperationException("There is no current combat turn.");
        var insertion = currentIndex;
        while (insertion + 1 < order.Count)
        {
            var next = order[insertion + 1];
            if (next.Initiative < current.Initiative ||
                next.Initiative == current.Initiative && random.Next(1, 2) != 1)
            {
                break;
            }

            order[insertion] = next;
            insertion++;
        }

        order[insertion] = current;
        currentIndex--;
    }

    public void DelayCurrentTurn()
    {
        var current = Current ??
            throw new InvalidOperationException(
                "There is no current combat turn.");
        current.Initiative = 1;
        order.RemoveAt(currentIndex);
        order.Add(current);
        currentIndex--;
    }

    public void EndCurrentTurn()
    {
        var current = Current ??
            throw new InvalidOperationException("There is no current combat turn.");
        current.Initiative = TurnFinishedInitiative;
    }

    public CombatRoundResult EndRound()
    {
        EnsureActive();
        if (currentIndex < order.Count)
        {
            throw new InvalidOperationException(
                "The round cannot end before all combatants have acted.");
        }

        var expiredEffects = new List<AgedEffect>();
        var terrainEffects = new List<CombatTerrainEffectResult>();
        var conditionEffects = new List<CombatEffectConditionResult>();
        var terrainEffectService =
            new CombatTerrainEffectService(random);
        var conditionService =
            new CombatEffectConditionService(random);
        foreach (var combatant in combatants)
        {
            combatant.EndRound();
            var expired = combatant.Character.AdvanceEffects(1, effect =>
            {
                var outerLayerHandled =
                    ProcessExpiredTerrainEffect(effect);
                outerLayerHandled |=
                    ProcessExpiredRegeneration(combatant, effect);
                return CombatEffectLifecycleService.ApplyExpired(
                    combatant,
                    effect,
                    outerLayerHandled);
            });
            expiredEffects.AddRange(expired);
            terrainEffects.Add(
                terrainEffectService.Resolve(
                    this,
                    combatant,
                    allowCloudEffect: false));
            conditionEffects.Add(
                conditionService.Dispatch(
                    this,
                    combatant,
                    19));
            QueueFeeblemindedExplosion(combatant);
        }
        ProcessExplosionQueue();

        var players = CountInPlay(CombatSide.Player);
        var enemies = CountInPlay(CombatSide.Enemy);
        var outcome = players == 0 && enemies == 0
            ? CombatOutcome.Draw
            : players == 0
                ? CombatOutcome.PlayerDefeat
                : enemies == 0
                    ? CombatOutcome.PlayerVictory
                    : Round >= RoundLimit
                        ? CombatOutcome.RoundLimit
                        : CombatOutcome.Continuing;
        return new(
            outcome,
            Round,
            players,
            enemies,
            expiredEffects,
            terrainEffects,
            conditionEffects,
            BandageDyingService.Process(
                combatants,
                applyBandage: false));
    }

    /// <summary>
    /// cbtacts.pas:1646-1653 (ManualAimCursor): a cell holding no creature
    /// but corpse terrain names the downed party body recorded there; the
    /// loop has no break, so the last matching body wins.
    /// </summary>
    public CombatantState? FindDownedBodyAt(CombatPosition position)
    {
        if (terrain.GetTerrain(position) != CombatTerrainKind.Corpse ||
            IsOccupied(position))
        {
            return null;
        }
        var body = downedBodies.LastOrDefault(
            candidate => candidate.Position == position);
        return body is null ? null : Find(body.Creature);
    }

    /// <summary>
    /// cbtmap.pas GetArenaContents: the in-play creature whose icon covers
    /// the cell, or null.
    /// </summary>
    public CombatantState? GetInPlayAt(CombatPosition position) =>
        GetArenaOccupant(position) is { IsInPlay: true } occupant
            ? occupant
            : null;

    public bool IsDownedBody(CharacterId id) =>
        downedBodies.Any(body => body.Creature == id);

    /// <summary>
    /// cbtacts.pas:654-674 CanTarget. The source has no in-play test: its
    /// callers only offer creatures on the arena, or a downed body under
    /// the manual cursor. allowDownedBody admits such a body.
    /// </summary>
    public bool CanTarget(
        CharacterId actor,
        CharacterId target,
        bool allowSameSide = false,
        bool allowDownedBody = false)
    {
        var actorState = Find(actor);
        var targetState = Find(target);
        if (ReferenceEquals(actorState, targetState))
        {
            return true;
        }

        if (!actorState.IsInPlay ||
            !targetState.IsInPlay &&
                !(allowDownedBody && IsDownedBody(target)) ||
            !allowSameSide && actorState.Side == targetState.Side)
        {
            return false;
        }

        return !CombatEffectConditionService.IsTargetVetoed(
            targetState,
            actorState.Character);
    }

    public CombatEffectConditionResult? ResolveHitPointZeroEffects(
        CombatantState combatant,
        CombatantState? attacker = null)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        if (combatant.IsInPlay)
        {
            return null;
        }

        combatant.Character.RemoveHitPointZeroEffects(effect =>
            CombatEffectLifecycleService.ApplyRemoval(
                combatant,
                effect));
        var result = new CombatEffectConditionService(random).Dispatch(
            this,
            combatant,
            13,
            attacker);
        if (!combatant.IsInPlay &&
            combatant.Character.Status != CreatureStatus.Exploded)
        {
            RecordDownedCreature(combatant);
        }
        return result;
    }

    public bool PutOutOfPlayWithStatus(
        CombatantState combatant,
        CreatureStatus status)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        if (!ReferenceEquals(Find(combatant.Character.Identity.Id), combatant) ||
            !combatant.IsInPlay)
        {
            return false;
        }

        combatant.Character.InPlay = false;
        combatant.Character.Status = status;
        if (status != CreatureStatus.Running)
        {
            combatant.Character.CurrentHitPoints = 0;
        }
        if (combatant.EndActions())
        {
            combatant.Character.RemoveHitPointZeroEffects(effect =>
                CombatEffectLifecycleService.ApplyRemoval(
                    combatant,
                    effect));
        }
        return true;
    }

    public int CalculateHostileHitPointPercent(int unchangedValue)
    {
        ushort maximumTotal = 0;
        ushort hitPointTotal = 0;
        foreach (var hostile in combatants.Where(
            combatant => combatant.Side == CombatSide.Enemy))
        {
            maximumTotal = unchecked((ushort)(
                maximumTotal + hostile.Character.MaximumHitPoints));
            if (hostile.IsInPlay)
            {
                hitPointTotal = unchecked((ushort)(
                    hitPointTotal + hostile.Character.CurrentHitPoints));
            }
        }

        return maximumTotal == 0
            ? unchangedValue
            : unchecked((ushort)(hitPointTotal * 20)) / maximumTotal * 5;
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

    public void TurnOnAuto(CharacterId actor)
    {
        var combatant = Find(actor);
        combatant.Character.Runtime.QuickFight = 1;
        if (combatant.Target is { } targetId)
        {
            var target = combatants.FirstOrDefault(candidate =>
                candidate.Character.Identity.Id == targetId);
            if (target?.Side == combatant.Side)
            {
                combatant.Target = null;
            }
        }
    }

    public void RecordAttackDirection(
        CharacterId attacker,
        CharacterId defender)
    {
        var attackerState = Find(attacker);
        var defenderState = Find(defender);
        var attackDirection = CombatGeometry.DirectionToward(
            defenderState.Position,
            attackerState.Position);
        defenderState.FlankCount = checked((byte)(defenderState.FlankCount + 1));
        defenderState.FlankSpread = checked((byte)(
            (defenderState.FlankSpread +
                CombatGeometry.FacingAngle(defenderState.Facing, attackDirection)) & 7));
        attackerState.Facing = CombatGeometry.DirectionToward(
            attackerState.Position,
            defenderState.Position);
    }

    /// <summary>
    /// The movement a one-cell step to <paramref name="destination"/> costs
    /// (combat.pas:467-482): ProbeDirection's terrain cost times 3
    /// diagonally or 2 otherwise; null for impassable terrain, a step off
    /// the arena, or a destination that is not adjacent.
    /// </summary>
    public int? GetStepCost(CharacterId id, CombatPosition destination)
    {
        var combatant = Find(id);
        if (StepDirection(combatant.Position, destination) is not { } direction)
        {
            return null;
        }
        var probe = ProbeDirection(combatant, direction);
        return probe.MovementCost is { } cost
            ? checked(cost * ((direction & 1) == 0 ? 2 : 3))
            : null;
    }

    /// <summary>
    /// combat.pas:467-488 MoveMenu with cbtmap.pas:468-514 ProbeDirection:
    /// the step is refused when any shifted footprint tile holds another
    /// creature on the creature grid, leaves the arena, or is impassable.
    /// A downed creature's icon is removed from the grid
    /// (cbtmap.pas:566-567 CreatureDowned), so its body does not block.
    /// </summary>
    public bool TryMove(CharacterId id, CombatPosition destination)
    {
        var combatant = Find(id);
        if (!combatant.IsInPlay || CombatActionPolicy.IsHelpless(combatant))
        {
            return false;
        }

        if (StepDirection(combatant.Position, destination) is not { } direction)
        {
            return false;
        }
        var probe = ProbeDirection(combatant, direction);
        if (probe.Occupant is not null ||
            probe.MovementCost is not { } terrainCost)
        {
            return false;
        }
        var movementCost = (int?)checked(
            terrainCost * ((direction & 1) == 0 ? 2 : 3));

        combatant.Movement = movementCost > combatant.Movement
            ? (byte)0
            : checked((byte)(combatant.Movement - movementCost.Value));
        combatant.MoveTo(destination);
        combatant.FlankCount = 0;
        combatant.FlankSpread = 0;
        return true;
    }

    /// <summary>
    /// cbtmap.pas:576-617 IsValidCreatureLoc with moving False: the
    /// creature fits at its current cell when ProbeDirection over its own
    /// footprint (direction 8, line 592) finds no other creature, no tile
    /// off the arena, and no impassable terrain (line 593).
    /// </summary>
    /// <remarks>
    /// The moving branch (lines 597-611), which clears a revived party
    /// member's body entries and restores the cell's terrain, is not ported
    /// here.
    /// </remarks>
    public bool CanOccupyCurrentPosition(CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        var probe = ProbeDirection(combatant, 8);
        return probe.Occupant is null &&
            probe.MovementCost is not null;
    }

    public IReadOnlyList<CombatantState> OpportunityAttackers(
        CharacterId moverId,
        CombatPosition destination)
    {
        var mover = Find(moverId);
        return combatants
            .Where(attacker =>
                attacker != mover &&
                attacker.IsInPlay &&
                !attacker.Turned &&
                !attacker.Character.HasEffect(KnownEffectIds.Helpless) &&
                (attacker.PrimaryWeapon is not { Range: > 1, Throwable: false }) &&
                attacker.Side != mover.Side &&
                IsAdjacent(attacker.Position, mover.Position) &&
                !IsAdjacent(attacker.Position, destination) &&
                (attacker.Initiative > 0 ||
                 attacker.FlankCount == 0 ||
                 IsWithinFrontArc(attacker.Facing, attacker.Position, mover.Position)))
            .ToArray();
    }

    public IReadOnlyList<CombatantState> GuardAttackers(CharacterId moverId) =>
        [.. combatants
            .Where(attacker =>
                attacker.Character.Identity.Id != moverId &&
                attacker.IsInPlay &&
                attacker.Guarding &&
                !attacker.Character.HasEffect(KnownEffectIds.Helpless) &&
                attacker.Side != Find(moverId).Side &&
                IsAdjacent(attacker.Position, Find(moverId).Position))];

    public CombatantState GetCombatant(CharacterId id) => Find(id);

    public void BankDisarmedWeapon(CharacterId ownerId, Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        Find(ownerId);
        if (!disarmedWeapons.TryGetValue(ownerId, out var bank))
        {
            bank = [];
            disarmedWeapons[ownerId] = bank;
        }

        bank.Add(item);
    }

    public void ConfigurePrimaryWeapon(
        CharacterId id,
        CombatWeaponCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var combatant = Find(id);
        combatant.SetPrimaryWeapon(catalog.Resolve(combatant.Character));
    }

    public void RefreshPrimaryAttackBudget(CharacterId id)
    {
        EnsureActive();
        if (Round == 0)
        {
            throw new InvalidOperationException(
                "Primary attack budgets can only be refreshed during a round.");
        }

        var combatant = Find(id);
        if (!ReferenceEquals(Current, combatant))
        {
            throw new InvalidOperationException(
                "Only the current combatant's attack budget can be refreshed.");
        }

        var (primaryRate, ammunitionLimit) =
            GetPrimaryAttackRate(combatant);
        combatant.RecalculatePrimaryAttacks(
            Round,
            primaryRate,
            ammunitionLimit);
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

        var grid = BuildCreatureGrid();
        bool Blocked(int x, int y) =>
            grid.GetOccupant(x, y) is { } occupant &&
            !ReferenceEquals(occupant, combatant);
        var reachable = new List<CombatPosition>();
        for (var y = 0; y <= CombatPosition.MaximumY; y++)
        {
            for (var x = 0; x <= CombatPosition.MaximumX; x++)
            {
                var destination = new CombatPosition(x, y);
                if (destination == combatant.Position ||
                    Blocked(x, y))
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
                    point => Blocked(point.X, point.Y));
                if (path.Cost > 0 && path.Cost <= combatant.Movement)
                {
                    reachable.Add(destination);
                }
            }
        }

        return reachable;
    }

    public GridLineResult WalkLine(
        CharacterId actor,
        CombatPosition destination,
        int range,
        bool ignoreTerrain = false)
        => WalkLine(
            Find(actor).Position,
            destination,
            range,
            ignoreTerrain);

    public GridLineResult WalkLine(
        CombatPosition origin,
        CombatPosition destination,
        int range,
        bool ignoreTerrain = false)
    {
        if (arenaMap is null && !ignoreTerrain)
        {
            throw new InvalidOperationException("Line-of-sight requires an arena map.");
        }

        var clearance = ignoreTerrain
            ? int.MaxValue
            : arenaMap!.GetClearance(origin);
        return GridLineWalker.Walk(
            new(origin.X, origin.Y),
            new(destination.X, destination.Y),
            range,
            clearance,
            point =>
                point.X is < 0 or > CombatPosition.MaximumX ||
                point.Y is < 0 or > CombatPosition.MaximumY
                    ? null
                    : ignoreTerrain
                        ? 0
                        : arenaMap!.GetBlockingLevel(new(point.X, point.Y)));
    }

    public IReadOnlyList<GridTargetEntry<CombatantState>> CollectSpellTargets(
        CombatPosition origin,
        byte iconSize,
        int range,
        GridDirection filter = GridDirection.Any,
        bool includeOutOfPlay = false,
        bool ignoreTerrain = false)
    {
        return GridTargetListBuilder.Build(
            new(origin.X, origin.Y),
            iconSize,
            range,
            filter,
            combatants
                .Where(combatant =>
                    combatant.IsInPlay || includeOutOfPlay)
                .Select(combatant =>
                    new GridTargetCandidate<CombatantState>(
                        combatant,
                        new(combatant.Position.X, combatant.Position.Y),
                        GetIconSize(combatant))),
            point => arenaMap?.GetBlockingLevel(
                new(point.X, point.Y)) ?? 0,
            arenaMap?.GetClearance(origin) ?? int.MaxValue,
            ignoreTerrain: ignoreTerrain || arenaMap is null);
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

    public CombatEndResult EndAndCleanup(CombatOutcome outcome)
    {
        EnsureActive();
        if (outcome == CombatOutcome.Continuing)
        {
            throw new ArgumentException(
                "Cleanup requires a completed combat outcome.",
                nameof(outcome));
        }

        var effectsRemoved = new Dictionary<CharacterId, IReadOnlyList<EffectId>>();
        terrain.ClearTransient();
        var enemyCount = CountInPlay(CombatSide.Enemy);
        foreach (var combatant in combatants)
        {
            if (combatant.Character.HasEffect(KnownEffectIds.Charm) &&
                combatant.Character.Status == CreatureStatus.Okay &&
                enemyCount > 1)
            {
                combatant.Character.Status = CreatureStatus.Running;
            }

            combatant.Character.RemoveHitPointZeroEffects();
            if (combatant.IsPartyMember)
            {
                effectsRemoved[combatant.Character.Identity.Id] = [];
            }

            if (disarmedWeapons.Remove(
                combatant.Character.Identity.Id,
                out var weapons))
            {
                foreach (var weapon in weapons)
                {
                    combatant.Character.AddItem(weapon);
                }
            }

            combatant.ClearTransientState();
        }

        var result = new CombatEndResult(
            outcome,
            Round,
            CountInPlay(CombatSide.Player),
            CountInPlay(CombatSide.Enemy),
            effectsRemoved);
        End();
        return result;
    }

    private void ResetForRound(CombatantState combatant, byte surpriseMask)
    {
        combatant.QueuedSpell = null;
        combatant.QueuedSpellSource = null;
        combatant.CanCast = !IsInStinkingCloud(combatant);
        combatant.ItemUseAllowed = true;
        combatant.MadeAttack = false;
        combatant.AttackPhase = 2;
        combatant.SweepBudget = combatant.Character.Runtime.AttackLevel;
        combatant.Guarding = false;
        combatant.Movement =
            combatant.CalculateMovementRate(PartyMovementModifier);
        var (primaryRate, ammunitionLimit) =
            GetPrimaryAttackRate(combatant);
        var secondaryRate = checked((byte)Math.Min(
            byte.MaxValue,
            CombatEffectConditionService.ApplyRateCondition(
                combatant.Character,
                combatant.SecondaryHalfAttackRate,
                EffectModifierKind.AttackRate)));
        combatant.ResetAttacks(Round, primaryRate, secondaryRate);
        if (ammunitionLimit is { } limit)
        {
            combatant.RecalculatePrimaryAttacks(
                Round,
                primaryRate,
                limit);
        }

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
        var surpriseBit = combatant.Side == CombatSide.Player ? 2 : 1;
        if ((surpriseMask & surpriseBit) != 0)
        {
            initiative -= 6;
        }

        combatant.Initiative = initiative is < 0 or > TurnFinishedInitiative
            ? 0
            : initiative;
        ApplySticksToSnakes(combatant);
    }

    public void ProcessExplosionQueue()
    {
        if (explosionQueue.Count == 0)
        {
            return;
        }

        IsExplosionBusy = true;
        var queued = explosionQueue.ToArray();
        foreach (var explosionId in queued)
        {
            var exploded = combatants.FirstOrDefault(
                combatant => combatant.Character.Identity.Id == explosionId);
            if (exploded is null)
            {
                continue;
            }

            foreach (var nearby in combatants.Where(candidate =>
                candidate.IsInPlay &&
                !ReferenceEquals(candidate, exploded) &&
                candidate.Character.Status != CreatureStatus.Exploded &&
                CombatGeometry.ChebyshevDistance(
                    exploded.Position,
                    candidate.Position) <= 1))
            {
                var damage = RollDamage(1, 6);
                CombatDamageService.Apply(nearby, damage);
                ResolveHitPointZeroEffects(nearby);
            }

            exploded.Character.Status = CreatureStatus.Dead;
            exploded.Character.InPlay = false;
            exploded.Character.CurrentHitPoints = 0;
            exploded.Target = null;
            exploded.MadeAttack = false;
            exploded.EndActions();
            RecordDownedCreature(exploded);
        }
        explosionQueue.Clear();
        IsExplosionBusy = false;
    }

    private int RollDamage(byte count, byte sides)
        => damageDice.RollDamage(count, sides);

    internal void QueueFeeblemindedExplosion(CombatantState combatant)
    {
        if (combatant.IsInPlay ||
            !combatant.Character.HasEffect(KnownEffectIds.Feebleminded))
        {
            return;
        }

        // effhndlr.pas:1508-1515 marks out-of-play Feebleminded creatures
        // Exploded, appends at most 20 queue entries, and removes effect 68.
        combatant.Character.Status = CreatureStatus.Exploded;
        if (explosionQueue.Count < 20)
        {
            explosionQueue.Add(combatant.Character.Identity.Id);
        }
        combatant.Character.RemoveEffect(KnownEffectIds.Feebleminded);
    }

    private static void ApplySticksToSnakes(CombatantState combatant)
    {
        if (!combatant.Character.HasEffect(KnownEffectIds.SticksToSnakes))
        {
            return;
        }

        // effhndlr.pas:767-781 consumes phase-one plus phase-two attacks,
        // removes the effect when strength is exhausted, and ends actions.
        var penalty = unchecked((byte)(
            combatant.GetAttacksRemaining(1) +
            combatant.GetAttacksRemaining(2)));
        combatant.Character.TryConsumeEffectStrength(
            KnownEffectIds.SticksToSnakes,
            penalty);
        combatant.EndActions();
    }

    private (byte Rate, byte? AmmunitionLimit) GetPrimaryAttackRate(
        CombatantState combatant)
    {
        var primaryHalfAttackRate = combatant.PrimaryHalfAttackRate;
        byte? ammunitionLimit = null;
        if (readiedItemQuery is not null &&
            readiedItemQuery.HasRangedWeapon(combatant.Character))
        {
            var damagingItem = readiedItemQuery.FindDamagingRangedWeapon(
                combatant.Character);
            primaryHalfAttackRate = combatant.GetPrimaryHalfAttackRate(
                useRangedWeaponRate:
                    readiedItemQuery.CanDamageAtRange(combatant.Character));
            ammunitionLimit = damagingItem?.Quantity;
        }

        var rate = checked((byte)Math.Min(
            byte.MaxValue,
            CombatEffectConditionService.ApplyRateCondition(
                combatant.Character,
                primaryHalfAttackRate,
                EffectModifierKind.AttackRate)));
        return (rate, ammunitionLimit);
    }

    private bool IsInStinkingCloud(CombatantState combatant)
    {
        if (!combatant.IsInPlay)
        {
            return false;
        }

        var iconSize = (byte)(
            combatant.Character.Appearance.IconDimensions & 0x07);
        if (iconSize >= IconFootprintOffsets.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(iconSize),
                iconSize,
                "The character icon size must be between 0 and 4.");
        }

        foreach (var (xOffset, yOffset) in IconFootprintOffsets[iconSize])
        {
            var x = combatant.Position.X + xOffset;
            var y = combatant.Position.Y + yOffset;
            if (x is >= 0 and <= CombatPosition.MaximumX &&
                y is >= 0 and <= CombatPosition.MaximumY &&
                terrain.IsStinkingCloud(new(x, y)))
            {
                return true;
            }
        }

        return false;
    }

    private void InsertInInitiativeOrder(CombatantState combatant)
    {
        var index = 0;
        // SOURCE DEFECT: OrderCreatures searches insertion slots 1..64 only,
        // even though the following shift runs across all 72 slots.
        var searchLimit = Math.Min(order.Count, 64);
        while (index < searchLimit)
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

    private bool ProcessExpiredTerrainEffect(AgedEffect effect)
    {
        if (effect.Id == KnownEffectIds.ClearStinkingCloud)
        {
            ClearStinkingCloud(effect.Character, effect.Strength);
            return true;
        }
        else if (effect.Id == KnownEffectIds.RemoveAcidPool)
        {
            DrainAcidPool(effect.Character, effect.Strength);
            return true;
        }
        else if (effect.Id == KnownEffectIds.ExplodeOnRemoval)
        {
            ProcessRemovalExplosion(effect.Character);
            return true;
        }
        else if (effect.Id == KnownEffectIds.RecalcLevelBucket)
        {
            var combatant = Find(effect.Character);
            CharacterDerivedStatCalculator.RecalculateLevelBucket(
                combatant.Character);
            return true;
        }
        return false;
    }

    private static bool ProcessExpiredRegeneration(
        CombatantState combatant,
        AgedEffect effect)
    {
        if (effect.Id != KnownEffectIds.Regeneration)
        {
            return false;
        }
        if (
            combatant.Character.Abilities[Ability.Constitution].Current < 20 ||
            combatant.Character.Status is not (
                CreatureStatus.Okay or
                CreatureStatus.Animated or
                CreatureStatus.Unconscious or
                CreatureStatus.Dying) ||
            combatant.Character.CurrentHitPoints >=
                combatant.Character.MaximumHitPoints)
        {
            return true;
        }

        combatant.Character.AddEffectIfNoLock(new(
            KnownEffectIds.Regeneration,
            60,
            effect.Strength,
            1));
        combatant.Character.CurrentHitPoints = checked(
            (byte)Math.Min(
                combatant.Character.MaximumHitPoints,
                combatant.Character.CurrentHitPoints + 1));
        if (!combatant.Character.InPlay &&
            combatant.Character.Status == CreatureStatus.Dying)
        {
            combatant.Character.Status = CreatureStatus.Unconscious;
        }
        combatant.Character.InPlay = true;
        return true;
    }

    private void ProcessRemovalExplosion(CharacterId ownerId)
    {
        var owner = Find(ownerId);
        owner.Character.Status = CreatureStatus.Gone;
        owner.Character.InPlay = false;
        owner.Character.CurrentHitPoints = 0;
        owner.Target = null;
        owner.MadeAttack = false;
        owner.EndActions();

        foreach (var nearby in combatants.Where(candidate =>
            candidate.IsInPlay &&
            !ReferenceEquals(candidate, owner) &&
            CombatGeometry.ChebyshevDistance(owner.Position, candidate.Position) <= 1))
        {
            var damage = RollDamage(3, 6);
            CombatDamageService.Apply(nearby, damage);
            ResolveHitPointZeroEffects(nearby);

            var savingThrow = new SavingThrowService(random).Roll(
                nearby.Character,
                4);
            if (!savingThrow.Saved)
            {
                nearby.Character.AddEffect(new(
                    KnownEffectIds.EndActions,
                    0,
                    255,
                    0));
            }
        }
    }

    private IReadOnlyCollection<CombatPosition> GetDownedPositions()
    {
        return combatants
            .Where(candidate =>
                !candidate.IsInPlay &&
                candidate.Character.Status is
                    CreatureStatus.Unconscious or
                    CreatureStatus.Dying or
                    CreatureStatus.Dead)
            .Select(candidate => candidate.Position)
            .ToArray();
    }

    private void RecordDownedCreature(CombatantState combatant)
    {
        if (!combatant.IsPartyMember ||
            downedBodies.Any(body =>
                body.Creature == combatant.Character.Identity.Id))
        {
            combatant.Initiative = 0;
            combatant.Movement = 0;
            combatant.QueuedSpell = null;
            combatant.Guarding = false;
            return;
        }

        var underlying = terrain.MarkCorpse(combatant.Position);
        downedBodies.Add(new(
            combatant.Character.Identity.Id,
            combatant.Position,
            underlying));
        combatant.Initiative = 0;
        combatant.Movement = 0;
        combatant.QueuedSpell = null;
        combatant.QueuedSpellSource = null;
        combatant.Guarding = false;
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

    public static byte GetIconSize(CombatantState combatant) =>
        (byte)Math.Max(
            1,
            combatant.Character.Appearance.IconDimensions & 0x7f);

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

    private static bool IsAdjacent(CombatPosition first, CombatPosition second) =>
        Math.Max(
            Math.Abs(first.X - second.X),
            Math.Abs(first.Y - second.Y)) == 1;

    private static bool IsWithinFrontArc(
        CombatFacing facing,
        CombatPosition from,
        CombatPosition to)
    {
        var direction = CombatGeometry.DirectionToward(from, to);
        var difference = ((byte)direction - (byte)facing + 8) & 7;
        return difference <= 2 || difference >= 6;
    }
}
