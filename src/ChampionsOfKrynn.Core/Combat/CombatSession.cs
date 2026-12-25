using Krynn.Core.Combat;
using Krynn.Core.Characters;
using Krynn.Core.Moons;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Combat.Events;
using ModernGoldBox.Core;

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
    // Creatures whose icon CreatureDowned or PutOutOfPlayWithStatus has
    // taken off the arena (the source's arenaLoc.size := 0) and that have
    // not been returned to it since.
    private readonly HashSet<CharacterId> iconRemoved = [];
    private readonly List<CombatEvent> pendingEvents = [];
    // GDVars.bankHead (effhndlr.pas:1481-1494): weapons knocked from their
    // owners' hands, appended in disarm order across all owners.
    private readonly List<(CharacterId OwnerId, Item Item)> bankPool = [];
    // cbtacts.pas:930-946: copies of thrown weapons that ran out, in the
    // order they were thrown (the tail of GDVars.treasureItems).
    private readonly List<Item> thrownTreasure = [];
    private readonly GameClock? clock;
    private int currentIndex;
    private readonly List<IEffectAuraScope?> previousAuraScopes = [];
    private readonly CombatEffectAuraScope auraScope;

    public CombatSession(
        IEnumerable<CombatantState> combatants,
        IRandom random,
        byte roundLimit = 15,
        ICombatArenaMap? arenaMap = null,
        ushort partyMovementModifier = 0,
        ReadiedItemQuery? readiedItemQuery = null,
        CombatTerrainState? terrain = null,
        GameClock? clock = null,
        bool view3D = false,
        IRobeMoonSource? robeMoon = null)
    {
        this.clock = clock;
        RobeMoon = robeMoon;
        View3D = view3D;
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
        // fxengine.pas:322-338: in combat TriggerEffect's aura search walks
        // the combatants. The scopes the characters had (their party's)
        // return when the session ends.
        auraScope = new CombatEffectAuraScope(this);
        foreach (var combatant in this.combatants)
        {
            combatant.EventSink = RecordEvent;
            previousAuraScopes.Add(combatant.Character.AuraScope);
            combatant.Character.AuraScope = auraScope;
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

        if (readiedItemQuery is not null)
        {
            // charhlp.pas RecalcStats, as effect handlers such as
            // EffCoughing (effhndlr.pas:1026) call it mid-combat.
            var recalculation = new EquipmentRecalculationService(
                readiedItemQuery.BaseItems);
            foreach (var combatant in this.combatants)
            {
                combatant.StatsRecalculation = character =>
                    recalculation.Recalculate(character);
            }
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

    /// <summary>
    /// Events the session has recorded since the last call, in source
    /// order: CreatureDowned (<see cref="CombatCreatureDownedEvent"/>),
    /// PutOutOfPlayWithStatus (<see cref="CombatCreatureRemovedEvent"/>),
    /// ProcessExplodingCreatures' "explodes." message, and the spell steps
    /// <see cref="CombatNonWeaponDamageService"/> and the spell dispatcher
    /// record. Commands drain them into their own event lists where they
    /// happen; the coordinator and EndRound attach what is left to the
    /// action or round.
    /// </summary>
    public IReadOnlyList<CombatEvent> TakeEvents()
    {
        if (pendingEvents.Count == 0)
        {
            return [];
        }
        var taken = pendingEvents.ToArray();
        pendingEvents.Clear();
        return taken;
    }
    /// <summary>
    /// GDVars.roundLimit: 15 at the start (combatst.pas:835), moved to 15
    /// rounds past the current one by every attack (cbtacts.pas:899,
    /// <see cref="ExtendRoundLimit"/>).
    /// </summary>
    public byte RoundLimit { get; private set; }

    /// <summary>
    /// Copies of thrown weapons used up in this combat (cbtacts.pas:930-946),
    /// in throw order. They join the treasure after combat unless the party
    /// fled or was destroyed (postcbt.pas:660-683).
    /// </summary>
    public IReadOnlyList<Item> ThrownTreasure => thrownTreasure;

    /// <summary>
    /// cbtacts.pas:899 MakeAttack: roundLimit := roundNumber + 15, both
    /// Bytes. The source's roundNumber counts completed rounds, so during
    /// a round it is <see cref="Round"/> - 1.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: the Byte sum wraps once roundNumber passes 240, so an
    /// attack in round 242 or later sets a limit below the round number and
    /// the battle ends at that round's end.
    /// </remarks>
    public void ExtendRoundLimit()
    {
        var roundNumber = unchecked((byte)Math.Max(0, Round - 1));
        RoundLimit = unchecked((byte)(roundNumber + 15));
    }
    public ushort PartyMovementModifier { get; }

    /// <summary>
    /// zone0^.view3dFlag (zone0 offset $1CC): nonzero when the battle is
    /// fought on a 3D (dungeon) map. magic.pas:1755 SpellFireball rebuilds
    /// its target list only when it is 0.
    /// </summary>
    public bool View3D { get; }

    /// <summary>
    /// Where the moon phases of the robe orders are kept, for a robed mage's
    /// caster level (charhlp.pas:1501-1508); null applies no moon.
    /// </summary>
    public IRobeMoonSource? RobeMoon { get; }

    /// <summary>
    /// GDVars.inRange (gdvars.pas:625): the value the last pass of
    /// combatai.pas AiMoveAttack left. Each pass clears it (line 515) and
    /// sets it when it attacks (lines 535, 555, 569); a fleeing creature's
    /// steps (lines 499-503) run before the pass clears it, so their
    /// gfxEnabled test (line 444) reads the value an earlier pass left,
    /// possibly another creature's.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT: the source global keeps its value from one combat to
    /// the next; each port combat starts with it False (the program-start
    /// value).
    /// </remarks>
    public bool AiInRange { get; internal set; }
    public int Round { get; private set; }

    /// <summary>
    /// GDVars.hostileHpPct, read by the computer's morale and movement
    /// checks (combatai.pas:390 and 687). The source samples it only when
    /// combat starts (combatst.pas:863) and at each round's end
    /// (combat.pas:375), so a turn reads the value of the last round's end,
    /// not the hostiles' current hit points.
    /// </summary>
    public byte HostileHitPointPercent { get; private set; }
    public bool IsActive { get; private set; }
    public bool HasArenaMap => arenaMap is not null;
    public CombatantState? Current =>
        currentIndex < 0 || currentIndex >= order.Count ? null : order[currentIndex];
    public CombatTeamCounts TeamCounts =>
        CombatTeamRules.Count(combatants);

    /// <summary>
    /// GDVars.yellTarget (gdvars.pas:623): the kender whose yell taunted
    /// creatures, set by YellTaunt (fxengine.pas:234). Combat start clears
    /// it (combatst.pas:841), so a new session has none. The combat menu
    /// offers Yell only while it is unset (combat.pas:348-350).
    /// </summary>
    public CharacterId? YellTarget { get; set; }

    /// <summary>
    /// The adjacent enemies, in target-list order. With
    /// <paramref name="countTargets"/> the list is CountTargets(cr, 1)
    /// (charhlp.pas:1376-1420): a creature under effect 91 has the yell
    /// target swapped to the front. The effect handlers that build the
    /// list with BuildTargetList alone (effhndlr.pas:1447 and others)
    /// leave it unset.
    /// </summary>
    public IReadOnlyList<GridTargetEntry<CombatantState>> GetAdjacentEnemyTargets(
        CharacterId attackerId,
        bool countTargets = false)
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
        return CombatTargetListRules.CountTargets(
            attacker,
            targets,
            countTargets && YellTarget is { } yeller
                ? combatants.FirstOrDefault(combatant =>
                    combatant.Character.Identity.Id == yeller)
                : null);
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
    /// cbtmap.pas:249-258 GetArenaContents: the creature covering the cell
    /// and the cell's terrain index, both empty (0) off the 50x25 arena.
    /// </summary>
    public CombatArenaContents GetArenaContents(int x, int y) =>
        new(BuildCreatureGrid().GetOccupant(x, y), GetArenaTerrainId(x, y));

    /// <summary>
    /// cbtmap.pas:249-258 GetArenaContents (terrain half): the source
    /// <c>arena^.cells</c> value. The port keeps the combat overlays apart
    /// from the arena map, so they are folded back in here: acid pool 29,
    /// stinking cloud 30 and corpse 31 (c_terr.pas:8-12), in the
    /// precedence of <see cref="CombatTerrainState.GetTerrain"/>. Off the
    /// arena this is 0. Without an arena map every cell is terrain 23,
    /// matching the cost of 1 used there; a map that does not model raw
    /// IDs gives null.
    /// </summary>
    public byte? GetArenaTerrainId(int x, int y)
    {
        if (!CombatCreatureGrid.IsOnArena(x, y))
        {
            return 0;
        }
        var position = new CombatPosition(x, y);
        return terrain.GetTerrain(position) switch
        {
            CombatTerrainKind.AcidPool => AcidPoolTerrainId,
            CombatTerrainKind.StinkingCloud => StinkingCloudTerrainId,
            CombatTerrainKind.Corpse => CorpseTerrainId,
            _ => arenaMap is null
                ? DefaultTerrainId
                : arenaMap.GetSourceTerrainId(position),
        };
    }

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

    // DECIDED (user, 2026-12-24, CM-3 and CM-4): cbtmap.pas:468-514 (CoK) leaves stinking cloud and acid pool cells out of
    // the costliest terrain (lines 501-508), so a footprint entirely on them reports terrain 23, and stops reading the cloud
    // flags once a cell is off the arena (lines 499-500). The port runs DKK's rule (DKK cbtmap.pas:495-534) through the shared
    // CombatTerrainProbe: cloud cells (cost 1 in CoK's table, entries 29 and 30) also compete for the terrain, and the flags
    // are read on every on-arena cell. Movement costs do not change; the terrain a revival writes under a creature on a cloud
    // does (CM-5).
    internal CombatProbeResult ProbeDirection(
        CombatCreatureGrid grid,
        CombatantState creature,
        CombatPosition origin,
        int direction)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(creature);
        var probe = CombatTerrainProbe.Probe(
            creature,
            CombatCreatureGrid.GetFootprint(creature, origin),
            direction,
            new ProbeCellReader(this, grid),
            Policy);
        var leavesArena = probe.LeavesArena;
        return new(
            probe.Occupant as CombatantState,
            leavesArena,
            leavesArena || probe.MovementCost == ImpassableMovementCost
                ? null
                : probe.MovementCost,
            probe.StinkingCloud,
            probe.AcidPool,
            probe.TerrainId);
    }

    private static readonly ChampionsCombatPolicy Policy = new();

    private sealed class ProbeCellReader(CombatSession session, CombatCreatureGrid grid) : ICombatCellReader
    {
        public CombatCreature? OccupantAt(int x, int y) => grid.GetOccupant(x, y);

        public byte? TerrainIdAt(int x, int y) => session.GetArenaTerrainId(x, y);

        // A cloud or pool cell holds its own terrain (c_terr.pas:8-10), whose table cost is 1; any other cell costs what the
        // arena map gives (a corpse, terrain 31).
        public int MovementCostAt(int x, int y)
        {
            var position = new CombatPosition(x, y);
            return session.terrain.GetTerrain(position) switch
            {
                CombatTerrainKind.StinkingCloud => SourceCombatTerrainCatalog.Get(StinkingCloudTerrainId).MovementCost,
                CombatTerrainKind.AcidPool => SourceCombatTerrainCatalog.Get(AcidPoolTerrainId).MovementCost,
                _ => session.GetTerrainMovementCost(position),
            };
        }
    }

    /// <summary>
    /// <c>GDConsts.terrainInfo[terrIdx].movementCost</c> for the terrain
    /// index GetArenaContents gives (cbtmap.pas:249-258), 255 for
    /// impassable, or null off the 50x25 arena, where the index is 0.
    /// The overlay IDs 29-31 are read from the source table; a map that
    /// does not model raw IDs gives its own cost.
    /// </summary>
    public int? GetArenaMovementCost(int x, int y)
    {
        var terrainId = GetArenaTerrainId(x, y);
        if (terrainId == 0)
        {
            return null;
        }
        return terrainId is { } id
            ? SourceCombatTerrainCatalog.Get(id).MovementCost
            : GetTerrainMovementCost(new CombatPosition(x, y));
    }

    private const byte DefaultTerrainId = 23;
    private const byte AcidPoolTerrainId = 29;
    private const byte StinkingCloudTerrainId = 30;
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

    /// <summary>
    /// magic.pas:1469-1503 SpellStinkingCloud's node for
    /// <paramref name="owner"/> at <paramref name="origin"/>. Lines
    /// 1475-1480: a cell is live when GetArenaContents gives a terrain
    /// index above 0 (on the arena) whose terrainInfo movement cost is
    /// below 255 (c_terr.pas:14). Cloud, acid-pool and corpse cells
    /// (29-31) cost 1, so a cloud covers them too.
    /// </summary>
    public CombatStinkingCloudNode CreateStinkingCloud(
        CharacterId owner,
        byte instanceId,
        CombatPosition origin)
    {
        return terrain.CreateStinkingCloud(
            owner,
            instanceId,
            origin,
            downedBodies,
            IsLiveCloudCell);
    }

    private bool IsLiveCloudCell(CombatPosition position)
    {
        var terrainId = GetArenaTerrainId(position.X, position.Y);
        if (terrainId is null)
        {
            // A map that does not model raw IDs: its own movement cost.
            return arenaMap?.GetMovementCost(position) is not null;
        }
        return terrainId > 0 &&
            SourceCombatTerrainCatalog.Get(terrainId.Value).MovementCost <
                ImpassableMovementCost;
    }

    /// <summary>
    /// effhndlr.pas:1138-1205 EffClearStinkingCloud: the first node of
    /// <paramref name="owner"/> numbered strength div 16 is cleared, after
    /// PrintBottomLine('The air clears a little...') (line 1159).
    /// </summary>
    public bool ClearStinkingCloud(CharacterId owner, byte strength)
    {
        var cleared = terrain.ClearStinkingCloud(
            owner,
            (byte)(strength / 16),
            GetDownedPositions());
        if (cleared)
        {
            pendingEvents.Add(new CombatBottomLineEvent(
                "The air clears a little..."));
        }
        return cleared;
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
            if (combatant.IsPartyMember)
            {
                RecordBody(combatant);
            }
        }
    }

    /// <param name="carriedHostileHitPointPercent">
    /// GDVars.hostileHpPct as the previous combat left it: the value kept
    /// when no hostile has maximum hit points
    /// (<see cref="HostileHitPointPercent"/>).
    /// </param>
    public void Start(byte carriedHostileHitPointPercent = 0)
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
        // combatst.pas:863: sampled once the start-of-combat triggers
        // (lines 857-862) have run.
        HostileHitPointPercent = carriedHostileHitPointPercent;
        UpdateHostileHitPointPercent();
        foreach (var combatant in combatants)
        {
            conditionService.Dispatch(this, combatant, 24);
        }
        // combatst.pas:776 and 790: a creature placed out of play has no
        // icon on the arena.
        foreach (var combatant in combatants.Where(
                     candidate => !candidate.IsInPlay))
        {
            iconRemoved.Add(combatant.Character.Identity.Id);
        }

        IsActive = true;
        Round = 0;
    }

    public IReadOnlyList<CombatantState> BeginRound(byte surpriseMask = 0)
    {
        EnsureActive();
        // No round-limit guard: combat.pas:394-397 lets the player continue
        // a battle that has reached its round limit ('Continue Battle:').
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

        combatant.AttacksTaken = 0;
        combatant.AttackAngles = 0;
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
        // combat.pas:208: RecalcStats before condition 15, so a cough
        // (effhndlr.pas:1026-1031) starts again from the recalculated
        // armor class. The combatant's rear armor class is a copy of
        // acCur[1] and is refreshed with it.
        // PORT DEFECT (combat.pas:208): skipped when the session has no
        // item catalog.
        if (combatant.StatsRecalculation is { } recalculate)
        {
            recalculate(combatant.Character);
            combatant.RearArmorClass =
                combatant.Character.Runtime.RearArmorClass ??
                combatant.Character.Progression.BaseArmorClass;
        }
        conditions.Add(conditionService.Dispatch(
            this,
            combatant,
            15));
        // DECIDED: user override (2026-12-21): the turn's panel was
        // printed before condition 15, so print it again with "(Silenced)".
        if (combatant.SilenceBlocked)
        {
            RecordEvent(new CombatCreatureInfoEvent(
                CombatCreatureInfoSnapshot.Capture(combatant)));
        }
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

        // combat.pas:373 GameTime.AdvanceTime(1, 1): one minute on the
        // clock, then TimeOutEffects (gametime.pas:210) ages every
        // creature's effects by that minute, in combat-list order, before
        // any creature's round-end triggers run. Outside camp every
        // creature is aged (gametime.pas:99-100) in a single step of one.
        var clockAdvance = AdvanceClockOneMinute();
        var expiredEffects = new List<AgedEffect>();
        foreach (var combatant in combatants)
        {
            expiredEffects.AddRange(combatant.Character.TimeOutEffects(
                1,
                effect => ExpireEffect(combatant, effect),
                out _));
        }
        // combat.pas:374 Inc(roundNumber) is BeginRound's Round++; then
        // line 375 refigures the hostiles' hit-point percentage.
        UpdateHostileHitPointPercent();

        var terrainEffects = new List<CombatTerrainEffectResult>();
        var conditionEffects = new List<CombatEffectConditionResult>();
        var terrainEffectService =
            new CombatTerrainEffectService(random);
        var conditionService =
            new CombatEffectConditionService(random);
        // combat.pas:377-388: for each creature, its condition-19 effects
        // (fxengine.pas:462-463: effects 23, 56 and 11), then
        // ConsiderTerrainEffects(creature, 0), then the dying bleed.
        foreach (var combatant in combatants)
        {
            conditionEffects.Add(
                conditionService.Dispatch(
                    this,
                    combatant,
                    19));
            // ConsiderTerrainEffects deals the acid pool's 1d6 through
            // CombatNonWeaponDamageService (fxengine.pas:542-543).
            terrainEffects.Add(
                terrainEffectService.Resolve(
                    this,
                    combatant,
                    allowCloudEffect: false));
            combatant.EndRound();
        }
        // PORT DEFECT: EndOfRound does not process the explosion queue; the
        // source runs ProcessExplodingCreatures after every creature's
        // action (combat.pas:126), so a creature queued here explodes after
        // the first action of the next round, or never when the battle
        // ends. The port has no per-action call yet and processes the
        // queue here instead.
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
                applyBandage: false))
        {
            ClockAdvance = clockAdvance,
            // Downs from round-end effects, terrain and explosions
            // (combat.pas:120-127), and any left by earlier actions.
            Events = TakeEvents(),
        };
    }

    /// <summary>
    /// One effect running out in TimeOutEffects: RemoveEffect calls its
    /// handler only when the effect was added with onRemove set
    /// (fxengine.pas:285-286), while the effect is still on the list.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT (inferred): EffTransformOnDeath adds effect 60 with
    /// onRemove False (effhndlr.pas:1045), so an animated corpse's three
    /// minutes run out without the explosion its removal handler causes.
    /// </remarks>
    private AgedEffect ExpireEffect(
        CombatantState combatant,
        AgedEffect effect)
    {
        if (effect.OnRemove == 0)
        {
            return effect;
        }
        var outerLayerHandled = ProcessExpiredTerrainEffect(effect);
        outerLayerHandled |= ProcessExpiredRegeneration(combatant, effect);
        outerLayerHandled |= ProcessExpiredDisease(combatant, effect);
        return CombatEffectLifecycleService.ApplyExpired(
            combatant,
            effect,
            outerLayerHandled);
    }

    /// <summary>
    /// cbtacts.pas:1415-1434 UpdateHostileHpPercent into
    /// <see cref="HostileHitPointPercent"/>, a Byte.
    /// </summary>
    private void UpdateHostileHitPointPercent()
    {
        HostileHitPointPercent = unchecked((byte)
            CalculateHostileHitPointPercent(HostileHitPointPercent));
    }

    /// <summary>
    /// gametime.pas:195-211 AdvanceTime(1, 1) as EndOfRound calls it: the
    /// zone clock gains a minute; ValidateClock (lines 164-182) ages every
    /// creature on the combat list at a year carry and redraws the clock
    /// ornaments when the hours carry into a day (line 174, reported in the
    /// round result as an hour carry). No clock
    /// is kept when the session has none.
    /// </summary>
    private GameClockAdvance? AdvanceClockOneMinute()
    {
        if (clock is null)
        {
            return null;
        }
        var advance = clock.Advance(GameClockUnit.Minute, 1);
        if (advance.YearBoundaryCrossings > 0)
        {
            foreach (var combatant in combatants)
            {
                combatant.Character.Identity.Age = checked(
                    (ushort)(combatant.Character.Identity.Age +
                        advance.YearBoundaryCrossings));
            }
        }
        return advance;
    }

    /// <summary>
    /// cbtacts.pas:1963-1985 VictoryCheat, once the caller has found the
    /// developer password (line 1970): prints 'The Gods intervene!', takes
    /// every hostile out of play as Dead with its icon off the arena (no
    /// CreatureDowned, so no skull and no body), and ends every creature's
    /// actions. The source does not zero the hostiles' hit points.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT (cbtacts.pas:1975-1980), user override: the source also
    /// kills charmed allies, who are hostile while charmed. The port ends
    /// the charm on them first, so they are back on the player's side.
    /// </remarks>
    public void VictoryCheat()
    {
        EnsureActive();
        pendingEvents.Add(new CombatBottomLineEvent("The Gods intervene!"));
        foreach (var combatant in combatants)
        {
            ReleaseCharmedAlly(combatant);
            if (combatant.Side == CombatSide.Enemy)
            {
                combatant.Character.InPlay = false;
                combatant.Character.Status = CreatureStatus.Dead;
                iconRemoved.Add(combatant.Character.Identity.Id);
            }
            combatant.EndActions();
        }
    }

    /// <summary>
    /// Ends the charm on a creature it turned against the player. The first
    /// Charm node saved the original side (effhndlr.pas:846: bit $20 once
    /// run, bit $40 the hostile byte). Nodes are removed last first, so
    /// that the first one's side is the one restored.
    /// </summary>
    private static void ReleaseCharmedAlly(CombatantState combatant)
    {
        var charms = combatant.Character.Effects
            .Where(effect => effect.Id == KnownEffectIds.Charm)
            .ToArray();
        if (combatant.Side != CombatSide.Enemy ||
            charms.Length == 0 ||
            (charms[0].Strength & 0x60) != 0x20)
        {
            return;
        }
        for (var index = charms.Length - 1; index >= 0; index--)
        {
            combatant.Character.RemoveEffect(KnownEffectIds.Charm, charms[index]);
            CombatEffectLifecycleService.ApplyRemoval(combatant, charms[index]);
        }
    }

    /// <summary>
    /// cbtacts.pas:925-947, the end of MakeAttack for a ranged attack that
    /// found a damaging item (the thrown weapon itself, or the readied
    /// arrows or quarrels). Unless the attacker's readied weapon is a hoopak:
    /// a stack (quantity above 0) loses the attacks made in phase 1; an item
    /// left at quantity 0 is removed from the attacker, and when the readied
    /// weapon is throwable and the item's effect is not 23, a copy, no longer
    /// readied, first joins the thrown treasure. RecalcStats follows.
    /// </summary>
    /// <returns>True when the item left the attacker's inventory.</returns>
    /// <remarks>
    /// SOURCE DEFECT: the decrement is a Byte Dec with no floor, so a stack
    /// smaller than the attacks made wraps. RecalcAttacksLeft caps the
    /// attacks by the stack first (cbtacts.pas:579-588), so only a stack of
    /// 1 with more than one attack made can reach this; the port wraps too.
    /// A single item of quantity 0 is used up by any throw.
    /// </remarks>
    public bool SpendRangedItem(
        CombatantState attacker,
        Item item,
        int phaseOneAttacksMade)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentOutOfRangeException.ThrowIfNegative(phaseOneAttacksMade);
        if (IsReadiedHoopak(attacker))
        {
            return false;
        }
        if (item.Quantity > 0)
        {
            item.SetQuantity(unchecked((byte)(
                item.Quantity - phaseOneAttacksMade)));
        }
        var removed = false;
        if (item.Quantity == 0)
        {
            var effect = item.Variant is StandardItemData standard
                ? standard.Effect
                : 0;
            if (HasThrowableWeapon(attacker) && effect != 23)
            {
                thrownTreasure.Add(item.Copy(
                    item.Id,
                    item.Quantity,
                    equipped: false));
            }
            removed = attacker.Character.RemoveItem(item.Id);
        }
        if (readiedItemQuery is not null)
        {
            new EquipmentRecalculationService(readiedItemQuery.BaseItems)
                .Recalculate(attacker.Character);
        }
        return removed;
    }

    /// <summary>charhlp.pas:1617-1624 HasReadiedHoopak.</summary>
    private bool IsReadiedHoopak(CombatantState combatant) =>
        readiedItemQuery is not null
            ? readiedItemQuery.HasReadiedHoopak(combatant.Character)
            : combatant.PrimaryWeapon?.ItemType == KnownItemTypes.Hoopak;

    /// <summary>charhlp.pas:1626-1634 HasThrowableWeapon.</summary>
    private bool HasThrowableWeapon(CombatantState combatant) =>
        readiedItemQuery is not null
            ? readiedItemQuery.HasThrowableWeapon(combatant.Character)
            : combatant.PrimaryWeapon is { Range: > 1, Throwable: true };

    /// <summary>
    /// cbtacts.pas:1646-1653 (ManualAimCursor): a cell holding no creature
    /// but corpse terrain names the downed party body recorded there; the
    /// loop has no break, so the last matching body wins.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT (cbtacts.pas:1648, cbtmap.pas:558-559,
    /// magic.pas:1500-1502): a body under a stinking cloud lies on cloud
    /// terrain, so the cursor does not find it until the cloud clears
    /// (see <see cref="CombatTerrainState.MarkCorpse"/>). Kept as in the
    /// source.
    /// </remarks>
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

    /// <summary>
    /// fxengine.pas RemoveEffectsHp0 and TriggerEffectsWithCondition(13),
    /// then, while the creature is still out of play and not Exploded,
    /// CreatureDowned, as ProcessAttackResult (cbtacts.pas:356-361) and
    /// InflictNonWeaponDamage (fxengine.pas:1022-1027) run them. Pass
    /// <paramref name="creatureDowned"/> false for a caller that runs
    /// CreatureDowned itself (KillCreature).
    /// </summary>
    /// <remarks>
    /// The source's callers reach this only for a creature that has just
    /// left play. Port callers may resolve a creature again after it is
    /// already down, so CreatureDowned is skipped while the creature's icon
    /// is already off the arena; a creature returned to the arena
    /// (<see cref="RestoreArenaIcon"/>) can go down again.
    /// </remarks>
    public CombatEffectConditionResult? ResolveHitPointZeroEffects(
        CombatantState combatant,
        CombatantState? attacker = null,
        bool creatureDowned = true) =>
        ResolveHitPointZeroEffects(
            combatant,
            attacker,
            creatureDowned,
            out _);

    /// <inheritdoc cref="ResolveHitPointZeroEffects(CombatantState, CombatantState?, bool)"/>
    /// <param name="downed">Whether CreatureDowned was recorded.</param>
    public CombatEffectConditionResult? ResolveHitPointZeroEffects(
        CombatantState combatant,
        CombatantState? attacker,
        bool creatureDowned,
        out bool downed)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        downed = false;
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
        if (creatureDowned &&
            !combatant.IsInPlay &&
            combatant.Character.Status != CreatureStatus.Exploded &&
            !iconRemoved.Contains(combatant.Character.Identity.Id))
        {
            CreatureDowned(combatant);
            downed = true;
        }
        return result;
    }

    /// <summary>
    /// fxengine.pas:658-677 PutOutOfPlayWithStatus: an in-play creature
    /// prints <paramref name="message"/> (a
    /// <see cref="CombatCreatureRemovedEvent"/>), leaves play with the
    /// status (hit points zeroed unless Running), loses its icon, and,
    /// when its actions end, its hit-point-zero effects.
    /// </summary>
    public bool PutOutOfPlayWithStatus(
        CombatantState combatant,
        CreatureStatus status,
        string message = "")
    {
        ArgumentNullException.ThrowIfNull(combatant);
        if (!ReferenceEquals(Find(combatant.Character.Identity.Id), combatant) ||
            !combatant.IsInPlay)
        {
            return false;
        }

        ArgumentNullException.ThrowIfNull(message);
        // Lines 664-665: the message prints while the icon is drawn.
        pendingEvents.Add(new CombatCreatureRemovedEvent(
            combatant.Character.Identity.Id,
            message));
        combatant.Character.InPlay = false;
        combatant.Character.Status = status;
        if (status != CreatureStatus.Running)
        {
            combatant.Character.CurrentHitPoints = 0;
        }
        // Lines 670-673: the icon is erased and leaves the arena.
        iconRemoved.Add(combatant.Character.Identity.Id);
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

        Find(actor).Target = Find(target);
        return true;
    }

    public void TurnOnAuto(CharacterId actor)
    {
        var combatant = Find(actor);
        combatant.Character.Runtime.QuickFight = 1;
        if (combatant.TargetId is { } targetId)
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
        var attackDirection = CombatPositionGeometry.DirectionToward(
            defenderState.Position,
            attackerState.Position);
        defenderState.AttacksTaken = checked((byte)(defenderState.AttacksTaken + 1));
        defenderState.AttackAngles = checked((byte)(
            (defenderState.AttackAngles +
                CombatGeometry.FacingAngle(defenderState.Facing, attackDirection)) & 7));
        attackerState.Facing = CombatPositionGeometry.DirectionToward(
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
        if (!CanMove(id, destination))
        {
            return false;
        }
        MoveCreature(Find(id), destination);
        return true;
    }

    /// <summary>
    /// The checks MoveMenu (combat.pas:465-482) and AiMoveStep make before
    /// a step: the mover is in play and not helpless, the destination is
    /// one cell away, and ProbeDirection over the shifted footprint finds
    /// no other creature, no tile off the arena and no impassable terrain.
    /// The movement left is not checked; MoveMenu refuses a step costing
    /// more (lines 480-481) before calling the move.
    /// </summary>
    public bool CanMove(CharacterId id, CombatPosition destination)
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
        return probe.Occupant is null && probe.MovementCost is not null;
    }

    /// <summary>
    /// cbtacts.pas:391-430 CombatMoveCreature, rules part: the step's cost
    /// (terrain cost × 2, or × 3 diagonally) comes off the movement left,
    /// or the movement drops to 0 when it costs more (lines 407-414); the
    /// creature moves one cell (lines 421-423) and its flank count and
    /// spread are cleared (lines 426-427). Nothing is checked here: a
    /// creature an attack of opportunity left helpless still steps, as in
    /// the source; callers check the step with <see cref="CanMove"/> first.
    /// </summary>
    /// <exception cref="ArgumentException">The destination is not one
    /// cell away.</exception>
    public void MoveCreature(
        CombatantState combatant,
        CombatPosition destination)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        if (StepDirection(combatant.Position, destination) is not { } direction)
        {
            throw new ArgumentException(
                "A step must be to an adjacent cell.",
                nameof(destination));
        }
        // PORT DEFECT: lines 407-410 charge the terrain cost of the
        // destination anchor cell (arena^.cells[ny, nx]); the port charges
        // ProbeDirection's highest cost over the shifted footprint, which
        // MoveMenu only uses to refuse the step (combat.pas:477-481). The
        // two differ for a larger icon over mixed terrain and for a cloud
        // or acid-pool anchor cell.
        var terrainCost = ProbeDirection(combatant, direction).MovementCost ??
            ImpassableMovementCost;
        var movementCost = checked(
            terrainCost * ((direction & 1) == 0 ? 2 : 3));

        combatant.Movement = movementCost > combatant.Movement
            ? (byte)0
            : checked((byte)(combatant.Movement - movementCost));
        combatant.MoveTo(destination);
        combatant.AttacksTaken = 0;
        combatant.AttackAngles = 0;
    }

    /// <summary>
    /// cbtmap.pas:576-617 IsValidCreatureLoc with moving False: the
    /// creature fits at its current cell when ProbeDirection over its own
    /// footprint (direction 8, line 592) finds no other creature, no tile
    /// off the arena, and no impassable terrain (line 593).
    /// </summary>
    /// <remarks>
    /// This only answers the question; <see cref="TryRestoreToArena"/>
    /// also gives the icon back and runs the moving branch.
    /// </remarks>
    public bool CanOccupyCurrentPosition(CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        var probe = ProbeDirection(combatant, 8);
        return IsValidProbe(probe);
    }

    /// <summary>
    /// cbtmap.pas:576-617 IsValidCreatureLoc at the creature's current
    /// cell, as fxengine.pas:1088 ReviveDeadCreature calls it. When
    /// ProbeDirection(8) over its footprint finds no other creature, no
    /// tile off the arena and no impassable terrain (lines 592-593), the
    /// icon goes back on the arena (lines 589, 612) and, with
    /// <paramref name="moving"/> for a party member, lines 597-611 run:
    /// the creature's body entries are cleared, and unless another body
    /// lies on the cell, the cell gets the terrain the last of those
    /// entries recorded that was not a corpse (31), or the probe's terrain
    /// when there is none.
    /// </summary>
    /// <remarks>
    /// The terrain is written to the anchor cell only, as in the source,
    /// even for a larger icon.
    /// </remarks>
    public bool TryRestoreToArena(CombatantState combatant, bool moving)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return TryRestoreToArena(combatant, combatant.Position, moving);
    }

    /// <summary>
    /// cbtmap.pas:576-617 IsValidCreatureLoc at cell
    /// <paramref name="position"/>: lines 590-591 set the creature's arena
    /// position to (x, y) before ProbeDirection(8) checks the footprint
    /// there (line 592), so the probe, the body cleanup and the terrain
    /// write-back (lines 605-610) all use the new cell. The position stays
    /// set when the check fails, as in the source. Otherwise as
    /// <see cref="TryRestoreToArena(CombatantState, bool)"/>.
    /// </summary>
    /// <remarks>
    /// combat.pas:429 UndoMove (CombatScreenSession.UndoMove) calls it with
    /// the cell where the move began. magic.pas:2142 SpellDimensionDoor
    /// (CombatSpellEffectDispatcher.DispatchDimensionDoor) calls it with
    /// the spell's target cell.
    /// </remarks>
    public bool TryRestoreToArena(
        CombatantState combatant,
        CombatPosition position,
        bool moving)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        // Line 589: arenaLoc.size := iconDimensions and $7F, not
        // placement's $07 (combatst.pas:772). For a size of 1-4 bits 3-6
        // are clear, so both masks agree and the footprint the grid
        // derives (CombatCreatureGrid.GetIconSize) is this size; zero
        // (0x00 or 0x80) is the port's documented one-cell normalization
        // under either mask.
        var iconDimensions = combatant.Character.Appearance.IconDimensions;
        var iconSize = iconDimensions & 0x7F;
        if (iconSize > 4)
        {
            // SOURCE DEFECT: gdconsts.pas:555 declares iconDelta[1..4], and
            // GetIconTileDelta (cbtmap.pas:156-160) indexes it with this
            // size unchecked, so a size of 5-127 reads past the table. The
            // shipped MON*CHA.DAX records hold only 0x01 and 0x82-0x84,
            // where both masks agree. The port rejects the size before it
            // changes any state.
            throw new InvalidOperationException(
                $"Icon dimensions 0x{iconDimensions:X2} give arena icon size " +
                $"{iconSize}; the source icon table covers sizes 1-4.");
        }
        combatant.MoveTo(position);
        var probe = ProbeDirection(combatant, 8);
        if (!IsValidProbe(probe))
        {
            // PORT DEFECT: line 594 zeroes the icon size, taking the
            // creature off the grid. The port derives grid membership from
            // in-play state (CombatCreatureGrid), and the revive handlers
            // (effhndlr.pas:862-865) set the creature in play before this
            // check, so after a failure it still covers its cells.
            return false;
        }
        RestoreArenaIcon(combatant);
        if (moving && combatant.IsPartyMember)
        {
            ClearBodiesAndRestoreCell(combatant, probe.TerrainId);
        }
        return true;
    }

    // Line 593: (c <> 0) or (t = 0) or impassable; MovementCost is null
    // both off the arena and for impassable terrain.
    private static bool IsValidProbe(CombatProbeResult probe) =>
        probe.Occupant is null && probe.MovementCost is not null;

    /// <summary>
    /// cbtmap.pas:598-610: <paramref name="terrainId"/> starts as
    /// ProbeDirection's terrainIndex; each of the creature's entries whose
    /// terrain is not the corpse replaces it, and every entry is cleared.
    /// The cell is written only when no remaining entry lies there.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT: the source zeroes a cleared entry in place (creature
    /// nil at cell (0,0), terrain 0) and keeps downedCount; the port
    /// removes it. They differ only at cell (0,0): there a zeroed entry
    /// after a real body makes cbtacts.pas:1650-1653 ManualAimCursor find
    /// no one, and effhndlr.pas:1566-1569 an acid pool record terrain 0.
    /// </remarks>
    private void ClearBodiesAndRestoreCell(
        CombatantState combatant,
        byte? terrainId)
    {
        var id = combatant.Character.Identity.Id;
        foreach (var body in downedBodies)
        {
            if (body.Creature == id &&
                body.UnderlyingTerrainId != CorpseTerrainId)
            {
                terrainId = body.UnderlyingTerrainId;
            }
        }
        downedBodies.RemoveAll(body => body.Creature == id);
        if (!downedBodies.Any(body => body.Position == combatant.Position))
        {
            // SOURCE DEFECT: an entry recorded under a stinking cloud or an
            // acid pool holds 30 or 29 (line 556); written back after that
            // cloud or pool has gone, it leaves an ownerless cloud or pool
            // cell.
            terrain.WriteCellTerrain(combatant.Position, terrainId);
        }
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
                !attacker.Panicked &&
                !attacker.Character.HasEffect(KnownEffectIds.Helpless) &&
                (attacker.PrimaryWeapon is not { Range: > 1, Throwable: false }) &&
                attacker.Side != mover.Side &&
                IsAdjacent(attacker.Position, mover.Position) &&
                !IsAdjacent(attacker.Position, destination) &&
                (attacker.Initiative > 0 ||
                 attacker.AttacksTaken == 0 ||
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
        bankPool.Add((ownerId, item));
    }

    /// <summary>
    /// The weapon profiles used to re-resolve a combatant whose weapon is
    /// taken away in mid-action.
    /// </summary>
    public CombatWeaponCatalog? WeaponCatalog { get; set; }

    internal bool HasItemData => readiedItemQuery is not null;

    internal void AddEvent(CombatEvent combatEvent) =>
        pendingEvents.Add(combatEvent);

    internal void RefreshDisarmed(CombatantState combatant)
    {
        if (readiedItemQuery is not null)
        {
            new EquipmentRecalculationService(readiedItemQuery.BaseItems)
                .Recalculate(combatant.Character);
        }
        if (WeaponCatalog is not null)
        {
            combatant.SetPrimaryWeapon(
                WeaponCatalog.Resolve(combatant.Character));
        }
        pendingEvents.Add(new CombatCreatureInfoEvent(
            CombatCreatureInfoSnapshot.Capture(combatant)));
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
        for (var index = 0; index < combatants.Count; index++)
        {
            if (ReferenceEquals(
                    combatants[index].Character.AuraScope,
                    auraScope))
            {
                combatants[index].Character.AuraScope =
                    previousAuraScopes[index];
            }
        }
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

            combatant.ClearTransientState();
        }

        var bankReturns = ReturnBankPool();

        var result = new CombatEndResult(
            outcome,
            Round,
            CountInPlay(CombatSide.Player),
            CountInPlay(CombatSide.Enemy),
            effectsRemoved)
        {
            ThrownTreasure = thrownTreasure.ToArray(),
            BankReturns = bankReturns,
        };
        End();
        return result;
    }

    /// <summary>
    /// postcbt.pas:617-638 BankPoolClone: each banked weapon, in bank
    /// order, is given back to its owner through
    /// Shop.GiveItemCopyToCreature (shop.pas:100-125). An owner who cannot
    /// carry it (viewchar.pas:69 CannotCarryItem) loses it: the bank node
    /// is freed either way (lines 633-636) and "OverLoaded" goes to the
    /// bottom line (shop.pas:106), which the caller presents from
    /// <see cref="CombatEndResult.BankReturns"/>.
    /// </summary>
    /// <remarks>
    /// The source sets GDVars.curChar to each owner (line 629) and leaves
    /// it on the last one; <see cref="CombatEndResult.LastBankOwner"/>
    /// carries that so the post-combat duel share can read it
    /// (postcbt.pas:57-58).
    /// </remarks>
    private IReadOnlyList<CombatBankReturn> ReturnBankPool()
    {
        if (bankPool.Count == 0)
        {
            return [];
        }

        var baseItems = readiedItemQuery?.BaseItems;
        var giver = baseItems is null
            ? null
            : new ShopPurchaseService(
                new ItemInventoryService(
                    new CharacterInventoryCalculator(baseItems)),
                new EquipmentRecalculationService(baseItems));
        var returns = new List<CombatBankReturn>(bankPool.Count);
        foreach (var (ownerId, item) in bankPool)
        {
            var owner = Find(ownerId).Character;
            if (giver is not null)
            {
                var given = giver.GiveItemCopyToCreature(
                    owner,
                    item,
                    out var copy);
                returns.Add(new(ownerId, copy ?? item, !given));
            }
            else
            {
                // PORT DEFECT (shop.pas:105-124): without a base-item
                // catalog the session cannot run CannotCarryItem or
                // RecalcStats, so the weapon is always returned and the
                // owner's stats are not recomputed.
                owner.AddItem(item);
                returns.Add(new(ownerId, item, false));
            }
        }

        // postcbt.pas:638.
        bankPool.Clear();
        return returns;
    }

    private void ResetForRound(CombatantState combatant, byte surpriseMask)
    {
        combatant.QueuedSpell = null;
        combatant.QueuedSpellSource = null;
        combatant.CanCast = !IsInStinkingCloud(combatant);
        combatant.CanUseItem = true;
        combatant.SilenceBlocked = false;
        combatant.Attacked = false;
        combatant.AttackForm = 2;
        combatant.SweepTargets = combatant.Character.Runtime.AttackLevel;
        combatant.Guarding = false;
        combatant.Movement =
            combatant.CalculateMovementRate(PartyMovementModifier);
        var (primaryRate, ammunitionLimit) =
            GetPrimaryAttackRate(combatant);
        var secondaryRate = checked((byte)Math.Min(
            byte.MaxValue,
            CombatEffectConditionService.ApplyRateCondition(
                combatant,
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
        combatant.AttacksTaken = 0;
        combatant.AttackAngles = 0;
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
            ? (sbyte)0
            : (sbyte)initiative;
        // Effect 3 is not run here: cbtacts.pas:206-239 BeginRound has no
        // effect-3 trigger. EffSticksToSnakes runs at the creature's turn
        // start (combat.pas:200, condition 7; see
        // CombatEffectConditionService).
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
            // fxengine.pas:1123: PrintCreatureMessage with the pause.
            pendingEvents.Add(new CombatCreatureMessageEvent(
                explosionId,
                "explodes.",
                Pause: true));

            foreach (var nearby in combatants.Where(candidate =>
                candidate.IsInPlay &&
                !ReferenceEquals(candidate, exploded) &&
                candidate.Character.Status != CreatureStatus.Exploded &&
                CombatPositionGeometry.ChebyshevDistance(
                    exploded.Position,
                    candidate.Position) <= 1))
            {
                var damage = RollDamage(1, 6);
                // fxengine.pas:1129: InflictNonWeaponDamage(nearby, 1d6, 0,
                // False) with the elementMask of 0 set at line 1115.
                // Unimplemented: conditions 6 and 20 on the neighbour before the damage
                // (fxengine.pas:978-986).
                CombatNonWeaponDamageService.Inflict(
                    this,
                    nearby,
                    damage,
                    elementMask: 0);
            }

            exploded.Character.Status = CreatureStatus.Dead;
            exploded.Character.InPlay = false;
            exploded.Character.CurrentHitPoints = 0;
            exploded.Target = null;
            exploded.Attacked = false;
            exploded.EndActions();
            // fxengine.pas:1135: CreatureDowned for every queued creature.
            CreatureDowned(exploded);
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

    /// <summary>
    /// effhndlr.pas:767-781 EffSticksToSnakes, run straight after the cast
    /// by SpellSticksToSnakes (magic.pas:2045-2046) and at each turn start
    /// by condition 7 (combat.pas:200, fxengine.pas:405-406): the creature's
    /// phase-one plus phase-two attacks (a Byte sum) come off the first
    /// effect 3's strength, which is removed when it is not above them;
    /// PrintNameStringAnim(cr, 1, 'is fighting with snakes') and
    /// ClearMessageWindow; then EndActions.
    /// </summary>
    internal void RunSticksToSnakesHandler(CombatantState combatant)
    {
        ConsumeSticksToSnakes(combatant);
        RecordEvent(new CombatEffectMessageEvent(
            combatant.Character.Identity.Id,
            "is fighting with snakes"));
        combatant.EndActions();
    }

    private static void ConsumeSticksToSnakes(CombatantState combatant)
    {
        // effhndlr.pas:772-776: penalty (Byte) := curAtt[1] + curAtt[2].
        var penalty = unchecked((byte)(
            combatant.GetAttacksRemaining(1) +
            combatant.GetAttacksRemaining(2)));
        combatant.Character.TryConsumeEffectStrength(
            KnownEffectIds.SticksToSnakes,
            penalty);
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
                combatant,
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

    /// <summary>
    /// effhndlr.pas:1064-1068, 1245-1268: effects 34, 43 and 44 run their
    /// handler when they run out (they are added with onRemove set). 34
    /// runs 43 then 44. The Strength half renews effect 43 for 60 minutes
    /// and takes a point of Strength with 'is weakened' (at 3 or below the
    /// creature goes helpless); the hit-point half renews effect 44 for 10
    /// minutes and runs InflictNonWeaponDamage(1) (at 1 hit point or below
    /// the creature goes helpless).
    /// </summary>
    /// <remarks>
    /// PORT DEFECT (effhndlr.pas:1262-1264): InflictNonWeaponDamage runs
    /// condition 6 on the damage. The port applies only effect 59 (cancel
    /// damage); a reflecting creature has no curChar to turn the damage
    /// on, and the other condition-6 effects read the element mask, which
    /// is 0.
    /// </remarks>
    private bool ProcessExpiredDisease(
        CombatantState combatant,
        AgedEffect effect)
    {
        if (effect.Id != KnownEffectIds.Diseased &&
            effect.Id != KnownEffectIds.DiseaseStrength &&
            effect.Id != KnownEffectIds.DiseaseHitPoints)
        {
            return false;
        }

        var messages = new List<CreatureMessage>();
        DiseaseEffectHandler.Apply(
            combatant.Character,
            effect.Id,
            effect.Strength,
            effectLocked: false,
            messages,
            inflictDamage: character =>
            {
                if (character.HasEffect(KnownEffectIds.CancelDamage))
                {
                    return 0;
                }

                return CombatNonWeaponDamageService.Inflict(
                    this,
                    combatant,
                    1,
                    0)?.Applied ?? 0;
            });
        foreach (var message in messages)
        {
            // effhndlr.pas:1251: PrintCreatureMessage(creature, 'is
            // weakened', 10, True).
            RecordEvent(new CombatCreatureMessageEvent(
                message.Character,
                message.Text,
                Pause: true));
        }

        return true;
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
        // effhndlr.pas:1359-1365: the neighbours are listed first, then
        // KillCreature(Gone, 'explodes!').
        var neighbours = combatants.Where(candidate =>
            candidate.IsInPlay &&
            !ReferenceEquals(candidate, owner) &&
            CombatPositionGeometry.ChebyshevDistance(owner.Position, candidate.Position) <= 1)
            .ToArray();
        KillCreature(owner, CreatureStatus.Gone, "explodes!");
        owner.Target = null;
        owner.Attacked = false;
        owner.EndActions();

        foreach (var nearby in neighbours.Where(candidate => candidate.IsInPlay))
        {
            var damage = RollDamage(3, 6);
            // effhndlr.pas:1371: InflictNonWeaponDamage(nearby, 3d6, 0,
            // False).
            // Unimplemented: conditions 6 and 20 on the neighbour before the damage
            // (fxengine.pas:978-986).
            // PORT DEFECT: the source words the damage with whatever
            // GDVars.elementMask the last writer left; the port uses mask 0, the value
            // cbtacts.pas:286, magic.pas:873 and fxengine.pas:1115 leave.
            CombatNonWeaponDamageService.Inflict(
                this,
                nearby,
                damage,
                elementMask: 0);

            // PORT DEFECT: effhndlr.pas:1373 RollSavingThrow(nearby, 4, 0)
            // reads curChar for effects 8/9/45/46 (effhndlr.pas:809-825):
            // whatever creature last began a turn with initiative > 0
            // (combat.pas:204) or whichever path removed effect 60. The port
            // keeps no such stale global, so no opposing character is
            // passed and those effects add nothing to this save.
            var savingThrow = new SavingThrowService(random, RobeMoon).Roll(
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

    /// <summary>
    /// The cells of the recorded bodies (GDVars.downedCreatures), which
    /// alone decide whether a drained pool or cleared cloud leaves a corpse
    /// (effhndlr.pas:1165-1171 and 1788-1793). Enemies record none.
    /// </summary>
    private IReadOnlyCollection<CombatPosition> GetDownedPositions() =>
        downedBodies.Select(body => body.Position).ToArray();

    /// <summary>
    /// The combat part of a removal handler that an item coming off ran
    /// outside the combat layer (viewchar.pas:598-602, fxengine.pas:
    /// 286-287). Returns true when the removal's combat part was run.
    /// </summary>
    /// <remarks>
    /// Only effect 117 EffDisruption has a combat part ported
    /// (effhndlr.pas:2086-2097): it ignores the removed flag, so it tests
    /// the wielder's current or last target. An undead target (charType
    /// bit $02) with a nonzero levelUndead is killed as Gone with 'is
    /// disrupted'; any other undead target doubles currentDamage, a scratch
    /// value each attack sets before reading (cbtacts.pas:274-282), so the
    /// port skips the doubling.
    /// Effect 89's gAttackRoll := -1 (effhndlr.pas:1887-1895) needs no
    /// work here: nothing reads it before the next roll (see
    /// EffectHandlerDispatcher). Unimplemented: the other outer-layer
    /// removals the dispatcher flags.
    /// SOURCE DEFECT (effhndlr.pas:2090): target is read with no nil
    /// check; a wielder that never had a target reads a stale pointer.
    /// C# has none, so no target means nothing happens.
    /// </remarks>
    public bool ApplyItemRemovalOuterLayer(
        CombatantState wielder,
        EffectRemovalResult? removal)
    {
        ArgumentNullException.ThrowIfNull(wielder);
        if (removal is not { HandlerIncomplete: true, Effect: { } node })
        {
            return false;
        }

        if (node.Id == KnownEffectIds.MirrorImage)
        {
            // effhndlr.pas:1004-1013 EffMirrorImage ignores the removed
            // flag: RollDice(1, strength div 16 + 1) above 1 loses an
            // image, with NullifyAttack(0) on scratch, the 'lost an image'
            // message (row 10, pause) and Dec(strength) on the node being
            // freed. The die is spent whether or not it succeeds. A node
            // with strength below 32 always rolls 1, so the decrement never
            // reaches 0 and the nested RemoveEffect(28) (line 1011) cannot
            // run on the node being removed.
            // PORT DEFECT (effhndlr.pas:1006): the source also tests
            // currentSpell <= 0 or multiTarget = 0, stale globals outside a
            // spell; the port treats no spell as in progress.
            if (random.Next(1, (node.Strength >> 4) + 1) > 1)
            {
                RecordEvent(new CombatCreatureMessageEvent(
                    wielder.Character.Identity.Id,
                    "lost an image",
                    Pause: true));
            }
            return true;
        }

        if (node.Id == KnownEffectIds.EvilStench)
        {
            // effhndlr.pas:1747-1765 EffEvilStench ignores the removed
            // flag: the wielder prints 'emits an evil stench' (row 10, no
            // pause), then each adjacent enemy that fails a type 4 saving
            // throw and lacks effect 118 adds effect 118 to the wielder
            // (line 1762 names creature, not target, which the shared
            // service follows).
            // Unimplemented: the 'is affected' name animation
            // (effhndlr.pas:1761).
            // PORT DEFECT: CombatConditionFifteenTargetService.ApplyEvilStench
            // does not print the 'emits an evil stench' line (effhndlr.pas:1752),
            // so condition 15 shows it silently; here the line is recorded.
            RecordEvent(new CombatCreatureMessageEvent(
                wielder.Character.Identity.Id,
                "emits an evil stench"));
            new CombatConditionFifteenTargetService(random)
                .ApplyEvilStench(this, wielder);
            return true;
        }

        if (node.Id == KnownEffectIds.FrightenAllEnemies)
        {
            // effhndlr.pas:1839-1865 EffFrightenAllEnemies ignores the
            // removed flag: every enemy of the wielder without effects 92,
            // 111 or 119 is terrified (level 3 or below, effect 111, turned)
            // or, failing a type 4 save, afraid (effect 119).
            // The service prints 'is terrified' / 'is afraid' through
            // AddEffectWithMessage (effhndlr.pas:1855, 1860). currentSpell
            // is 0 here (PORT DEFECT: the port does not track the stale
            // value the last spell left).
            new FrightenAllEnemiesEffectService(random)
                .Apply(this, wielder);
            return true;
        }

        if (node.Id == KnownEffectIds.ParalyzingStrike)
        {
            // effhndlr.pas:1832-1836 EffParalyzingStrike ignores the removed
            // flag: it zeroes currentDamage (scratch each attack resets) and
            // ParalyzeTarget (effhndlr.pas:691-698) paralyzes the wielder's
            // combat target for 100 minutes unless it saves (type 0).
            // SOURCE DEFECT (effhndlr.pas:692): target is read with no nil
            // check; a wielder that never had a target reads a stale
            // pointer. C# has none, so no target means nothing happens.
            // PORT DEFECT: no 'is Paralyzed' name animation
            // (effhndlr.pas:695).
            if (wielder.TargetId is { } paralyzeTargetId)
            {
                new CombatPostHitEffectService(random, RobeMoon)
                    .TryParalyzeTarget(Find(paralyzeTargetId), wielder.Character);
            }
            return true;
        }

        if (node.Id == KnownEffectIds.StrongPoisonAttack)
        {
            // effhndlr.pas:1866-1869 EffStrongPoisonAttack ignores the
            // removed flag: PoisonTarget(creature, -2) (effhndlr.pas:
            // 1412-1428) makes the wielder's combat target save (type 0) or
            // be poisoned and killed.
            // SOURCE DEFECT (effhndlr.pas:1418): target is read with no nil
            // check; a wielder that never had a target reads a stale
            // pointer. C# has none, so no target means nothing happens.
            if (wielder.TargetId is { } poisonTargetId)
            {
                CombatPoisonTarget.Apply(
                    this,
                    new SavingThrowService(random, RobeMoon),
                    wielder,
                    Find(poisonTargetId),
                    -2);
            }
            return true;
        }

        if (node.Id == KnownEffectIds.SlightPoisonAttack)
        {
            // effhndlr.pas:1871-1874 EffSlightPoisonAttack ignores the
            // removed flag: PoisonTarget(creature, 1) (effhndlr.pas:
            // 1412-1428) makes the wielder's combat target save (type 0,
            // +1) or be poisoned and killed.
            // SOURCE DEFECT (effhndlr.pas:1418): target is read with no nil
            // check; a wielder that never had a target reads a stale
            // pointer. C# has none, so no target means nothing happens.
            if (wielder.TargetId is { } slightPoisonTargetId)
            {
                CombatPoisonTarget.Apply(
                    this,
                    new SavingThrowService(random, RobeMoon),
                    wielder,
                    Find(slightPoisonTargetId),
                    1);
            }
            return true;
        }

        if (node.Id == KnownEffectIds.GhoulParalysis)
        {
            // effhndlr.pas:1880-1885 EffGhoulPara ignores the removed flag:
            // a wielder's combat target whose race is above Qualinesti elf
            // is paralyzed for 100 minutes unless it saves (type 0)
            // (ParalyzeTarget, effhndlr.pas:691-698).
            // SOURCE DEFECT (effhndlr.pas:1881): target is read with no nil
            // check; a wielder that never had a target reads a stale
            // pointer. C# has none, so no target means nothing happens.
            // PORT DEFECT: no 'is Paralyzed' name animation
            // (effhndlr.pas:695).
            if (wielder.TargetId is { } ghoulTargetId)
            {
                new CombatPostHitEffectService(random, RobeMoon)
                    .ApplyGhoulParalysis(Find(ghoulTargetId), wielder.Character);
            }
            return true;
        }

        if (node.Id == KnownEffectIds.ZapAttacker)
        {
            // effhndlr.pas:2048-2063 EffZapAttacker ignores the removed
            // flag and zaps GDVars.curChar when it is within distance 1 of
            // the wielder. The item menu's curChar is the wielder (distance
            // 0), so the wielder prints 'gets zapped' (row 10, pause) and
            // InflictNonWeaponDamage(curChar, currentDamage * 2, 0, False)
            // runs with element mask $08.
            // PORT DEFECT: the port keeps no GDVars.currentDamage; it reads
            // 0, the value each attack resets it to (cbtacts.pas:278,
            // 793), so the damage is 0 and nothing is inflicted (lines
            // 989-990). The source would double whatever the last attack
            // left behind.
            // Unimplemented: conditions 6 and 20 on the wielder
            // (fxengine.pas:980-986), as in CombatDefenderDamageEffectService.
            RecordEvent(new CombatCreatureMessageEvent(
                wielder.Character.Identity.Id,
                "gets zapped",
                Pause: true));
            CombatNonWeaponDamageService.Inflict(
                this,
                wielder,
                0,
                elementMask: 0x08,
                attacker: wielder);
            return true;
        }

        if (node.Id == KnownEffectIds.RemoveAcidPool)
        {
            // effhndlr.pas:1767-1800 EffRemoveAcidPool ignores the removed
            // flag: it finds the wielder's pool whose instance id equals the
            // node's strength, prints 'The acid drains away..' and puts back
            // the terrain or a corpse. With no such pool it exits silently.
            // Unimplemented: redrawing the remaining clouds and pools
            // (effhndlr.pas:1800 onward) is presentation.
            // PORT DEFECT: the expiry path (ProcessExpiredTerrainEffect)
            // drains without printing the line (effhndlr.pas:1782); only
            // this path records it.
            if (DrainAcidPool(wielder.Character.Identity.Id, node.Strength))
            {
                RecordEvent(new CombatBottomLineEvent(
                    "The acid drains away.."));
            }
            return true;
        }

        if (node.Id == KnownEffectIds.GateInDeadAllies)
        {
            // effhndlr.pas:1646-1724 EffGateInDeadAllies ignores the
            // removed flag: below half its maximum hit points the wielder
            // gates in the run of removed creatures, exactly as when the
            // effect fires from condition 15.
            // SOURCE DEFECT (effhndlr.pas:1721, fxengine.pas:274-302): the
            // handler ends with RemoveEffect(76, nil). While the item's
            // node is being removed it is still linked with onRemove True
            // (viewchar.pas:598-602), so that call runs the handler again
            // with the same hit points, which ends in the same call:
            // endless recursion until the stack overflows. C# cannot
            // follow that, so the port runs the handler once. The port's
            // node is already unlinked, so the service's own removal of
            // effect 76 only affects another node of the wielder's, if any.
            new CombatConditionFifteenTargetService(random)
                .GateInDeadAllies(this, wielder);
            return true;
        }

        if (node.Id == KnownEffectIds.ReflectSpell)
        {
            // effhndlr.pas:1579-1597 EffReflectSpell ignores the removed
            // flag: RollDice(1, 10) is spent, and on a 1 (with a spell area
            // below 8) the creature prints 'reflects the spell' (row 10, no
            // pause). The rest only rewrites scratch (targetX/Y,
            // spellTargets, the local creature pointer) and animates the
            // icon.
            // PORT DEFECT (effhndlr.pas:1581-1582): the source tests
            // spellTbl[currentSpell].area, a stale global outside a spell
            // (area above 14 reflects whatever the die shows); the port
            // treats no spell as in progress, area 0, so only a 1 reflects.
            // Unimplemented: the icon animation (effhndlr.pas:1590-1594).
            if (random.Next(1, 10) == 1)
            {
                RecordEvent(new CombatCreatureMessageEvent(
                    wielder.Character.Identity.Id,
                    "reflects the spell"));
            }
            return true;
        }

        if (node.Id == KnownEffectIds.HalfElfResistance ||
            node.Id == KnownEffectIds.ElfResistance)
        {
            // effhndlr.pas:900-906 EffHalfElfResistance and 1922-1928
            // EffElfResistance (threshold 90) ignore the removed flag:
            // RollDice(1, 100) is spent, and a roll within the threshold
            // (30 or 90) runs NullifyAttack(11) and NullifyAttack(53), which only zero
            // the scratch currentDamage (and currentEffectId) that each
            // attack sets again (cbtacts.pas:274-282; fxengine.pas:1042).
            // The die is the only lasting result, so the port draws it.
            random.Next(1, 100);
            return true;
        }

        if (node.Id == KnownEffectIds.PoisonDamage)
        {
            // effhndlr.pas:879-888 EffSlowPoisonHit ignores the removed
            // flag: AddEffectIfNoLock adds a fresh effect 15 (10 minutes,
            // the node's strength, onRemove True), and when it was added
            // and the wielder has more than 1 hit point, element mask 0 and
            // 1 point of InflictNonWeaponDamage. The poison therefore
            // outlives the item, as the source leaves it.
            // Unimplemented: DisplayParty outside combat (line 886) is the
            // camp's.
            if (wielder.Character.AddEffectIfNoLock(new(
                    KnownEffectIds.PoisonDamage,
                    10,
                    node.Strength,
                    1)) &&
                wielder.Character.CurrentHitPoints > 1)
            {
                CombatNonWeaponDamageService.Inflict(
                    this,
                    wielder,
                    1,
                    elementMask: 0);
            }
            return true;
        }

        if (node.Id == KnownEffectIds.ReviveAsMad)
        {
            // effhndlr.pas:860-873 EffReviveAsMad ignores the removed flag:
            // a wielder whose status is not Okay is revived mad, as when
            // condition 13 fires. An Okay wielder (the usual case) is left
            // alone.
            // SOURCE DEFECT (effhndlr.pas:872, fxengine.pas:274-296): the
            // handler's RemoveEffect(13, handlerData) frees the node being
            // removed, which the outer RemoveEffect then unlinks, walking
            // off the list. C# has no freed node; the node is already gone
            // and no other effect 13 is removed.
            CombatHitPointZeroEffectService.ApplyReviveAsMad(
                this,
                wielder,
                removeEffect: false);
            return true;
        }

        if (node.Id == KnownEffectIds.SticksToSnakes)
        {
            // effhndlr.pas:767-781 EffSticksToSnakes ignores the removed
            // flag: penalty (a Byte) is phase-one plus phase-two attacks
            // left. A strength above it comes off the node being freed, a
            // no-op. Otherwise RemoveEffect(3, nil) removes the first
            // effect 3 (line 777), then 'is fighting with snakes' and
            // EndActions run (lines 778-780).
            // SOURCE DEFECT (effhndlr.pas:777, fxengine.pas:274-296): the
            // item's node is appended last, so when it is also the first
            // effect 3 the inner RemoveEffect frees it and the outer one
            // then unlinks a freed node, walking off the list. C# has no
            // freed node: the port removes nothing more. When another
            // effect 3 comes first, that one is removed, as in the source.
            var penalty = unchecked((byte)(
                wielder.GetAttacksRemaining(1) +
                wielder.GetAttacksRemaining(2)));
            if (node.Strength <= penalty)
            {
                wielder.Character.RemoveEffect(KnownEffectIds.SticksToSnakes);
            }
            RecordEvent(new CombatEffectMessageEvent(
                wielder.Character.Identity.Id,
                "is fighting with snakes"));
            wielder.EndActions();
            return true;
        }

        if (node.Id != KnownEffectIds.Disruption)
        {
            return false;
        }

        if (wielder.TargetId is { } targetId)
        {
            var target = Find(targetId);
            if ((target.Character.Identity.CharacterType & 0x02) != 0 &&
                target.Character.Runtime.LevelUndead > 0)
            {
                KillCreature(
                    target,
                    CreatureStatus.Gone,
                    "is disrupted",
                    wielder);
            }
        }
        return true;
    }

    /// <summary>
    /// fxengine.pas:245-262 KillCreature in combat: the message (no pause),
    /// then, unless the creature is already Stoned, Dead or Gone, the
    /// status, out of play, zero hit points, hit-point-zero removals and
    /// condition 13, CreatureDowned while still out of play and not
    /// Exploded, PauseOnly and ClearMessageWindow. A Dying or Unconscious
    /// creature passes the guard and is downed again (see the SOURCE
    /// DEFECT on <see cref="CreatureDowned"/>). Callers: disruption
    /// (effhndlr.pas:2093), poison (1426), effect-60 removal (1365).
    /// </summary>
    public void KillCreature(
        CombatantState creature,
        CreatureStatus status,
        string message,
        CombatantState? attacker = null)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(message);
        pendingEvents.Add(new CombatCreatureMessageEvent(
            creature.Character.Identity.Id,
            message));
        if (creature.Character.Status is
            CreatureStatus.Stoned or
            CreatureStatus.Dead or
            CreatureStatus.Gone)
        {
            return;
        }
        creature.Character.Status = status;
        creature.Character.InPlay = false;
        creature.Character.CurrentHitPoints = 0;
        ResolveHitPointZeroEffects(
            creature,
            attacker,
            creatureDowned: false);
        if (!creature.IsInPlay &&
            creature.Character.Status != CreatureStatus.Exploded)
        {
            CreatureDowned(creature);
        }
        pendingEvents.Add(new CombatPauseEvent());
        pendingEvents.Add(new CombatMessageWindowClearedEvent());
    }

    /// <summary>
    /// Records a message the rules print outside an event-recording
    /// command, in order with the session's other events.
    /// </summary>
    internal void RecordEvent(CombatEvent combatEvent)
    {
        ArgumentNullException.ThrowIfNull(combatEvent);
        pendingEvents.Add(combatEvent);
    }

    /// <summary>
    /// cbtmap.pas:516-574 CreatureDowned in combat: records a
    /// <see cref="CombatCreatureDownedEvent"/> (the scroll, skull flash and
    /// pause are presentation), records a party member's body and marks its
    /// cell as a corpse unless a stinking cloud covers it (lines 556-563),
    /// takes the icon off the arena (lines 565-567) and clears initiative,
    /// movement and guarding (lines 569-572; the queued spell is kept, CM-6).
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: lines 533-536 mean to leave at once when the creature
    /// already has a body, but test downedCreatures[animationFrame] eight
    /// times with animationFrame not yet set, so the check finds the body
    /// only when that uninitialized index happens to hold it. The port takes
    /// the check as never finding it (an inference: the stack value cannot
    /// be reproduced). A second CreatureDowned for a party member, such as
    /// KillCreature on a Dying one (fxengine.pas:247-257), therefore flashes
    /// the skull again and records a second body whose terrain is the
    /// corpse; IsValidCreatureLoc skips corpse terrain when it restores a
    /// cell (cbtmap.pas:600-602).
    /// </remarks>
    public void CreatureDowned(CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        pendingEvents.Add(new CombatCreatureDownedEvent(
            combatant.Character.Identity.Id));
        if (combatant.IsPartyMember)
        {
            RecordBody(combatant);
        }
        iconRemoved.Add(combatant.Character.Identity.Id);
        combatant.Initiative = 0;
        combatant.Movement = 0;
        // DECIDED (user, 2026-12-24, CM-6): cbtmap.pas:571 (CoK) also clears the queued spell (spellCast := 0); DKK's
        // CreatureDowned (cbtmap.pas:536-592, DKK) does not, and clears it only when the spell is cast or the creature's
        // turn begins (combat.pas:285, cbtacts.pas:278, DKK). The port follows DKK: a creature downed while waiting on a
        // slow spell keeps it queued.
        combatant.Guarding = false;
    }

    /// <summary>
    /// cbtmap.pas:579-613 IsValidCreatureLoc sets a revived creature's icon
    /// size again: it can be downed or put out of play once more.
    /// </summary>
    public void RestoreArenaIcon(CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        iconRemoved.Remove(combatant.Character.Identity.Id);
    }

    /// <summary>
    /// cbtmap.pas:556-563 and combatst.pas:780-785: a body entry with the
    /// terrain under it, and corpse terrain on the cell.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: downedCreatures holds eight entries
    /// (gdvars.pas:370) and downedCount is incremented without a bound, so
    /// a ninth entry (possible through the duplicate-check defect above)
    /// writes past the array. The port keeps every entry.
    /// </remarks>
    private void RecordBody(CombatantState combatant)
    {
        var underlyingId = GetArenaTerrainId(
            combatant.Position.X,
            combatant.Position.Y);
        var underlying = terrain.MarkCorpse(combatant.Position);
        downedBodies.Add(new(
            combatant.Character.Identity.Id,
            combatant.Position,
            underlying,
            underlyingId));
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
        GridDirection facing,
        CombatPosition from,
        CombatPosition to)
    {
        var direction = CombatPositionGeometry.DirectionToward(from, to);
        var difference = ((byte)direction - (byte)facing + 8) & 7;
        return difference <= 2 || difference >= 6;
    }
}
