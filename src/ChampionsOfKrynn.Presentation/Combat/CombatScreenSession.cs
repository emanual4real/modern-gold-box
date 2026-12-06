using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Formats.Maps;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class CombatScreenSession
{
    private static readonly string[] CommandOptions =
    [
        "Attack",
        "Move",
        "Cast",
        "Use Item",
        "Guard",
        "End Turn",
    ];

    private static readonly (string Name, int X, int Y)[] MoveOptions =
    [
        ("North", 0, -1),
        ("Northeast", 1, -1),
        ("East", 1, 0),
        ("Southeast", 1, 1),
        ("South", 0, 1),
        ("Southwest", -1, 1),
        ("West", -1, 0),
        ("Northwest", -1, -1),
    ];

    private readonly Party party;
    private readonly EclEncounterState encounter;
    private readonly bool automatic;
    private readonly IEclCreatureCatalog catalog;
    private readonly IRandom random;
    private readonly ExplorationMapState? mapState;
    private readonly BaseItemCatalog? baseItems;
    private readonly ReadiedItemQuery? readiedItems;
    private readonly CombatWeaponCatalog? weapons;
    private readonly CombatSpellCatalog spellCatalog =
        SourceCombatSpellCatalog.Create();
    private readonly List<CombatEncounterAction> actions = [];
    private readonly List<CombatRoundResult> rounds = [];
    private CombatAttackCommand? attack;
    private CombatMoveCommand? move;
    private CombatEncounterCoordinator? coordinator;
    private CombatSession? combat;
    private CombatArenaState? arena;
    private CombatEncounterResult? result;
    private IReadOnlyList<CombatantState> combatants = [];
    private IReadOnlyList<CombatantState> targets = [];
    private IReadOnlyList<SpellCastSelection> castEntries = [];
    private SpellCastSelection? selectedCast;
    private CombatScreenMode manualReturnMode;
    private CombatPosition manualAimPosition;
    private bool manualAimAllowsGround;
    private readonly Dictionary<CharacterId, byte>
        combatPictureIds = [];

    public CombatScreenSession(
        Party party,
        EclEncounterState encounter,
        IEclCreatureCatalog catalog,
        IRandom random,
        ExplorationMapState? mapState = null,
        BaseItemCatalog? baseItems = null,
        bool automatic = false)
    {
        this.party =
            party ?? throw new ArgumentNullException(nameof(party));
        this.encounter =
            encounter ??
            throw new ArgumentNullException(nameof(encounter));
        this.catalog =
            catalog ??
            throw new ArgumentNullException(nameof(catalog));
        this.random =
            random ?? throw new ArgumentNullException(nameof(random));
        this.automatic = automatic;
        this.mapState = mapState;
        this.baseItems = baseItems;
        readiedItems = null;
        weapons = null;
        if (baseItems is not null)
        {
            readiedItems = new(baseItems);
            var weaponTypes = Enumerable.Range(0, 129)
                .Select(value => new ItemTypeId((byte)value))
                .Where(type =>
                    baseItems.TryGet(type, out var definition) &&
                    definition.Slot == 0 &&
                    definition.SmallDamageRolls > 0 &&
                    definition.SmallDamageDice > 1)
                .ToArray();
            weapons = CombatWeaponCatalog.FromBaseItems(
                baseItems,
                weaponTypes,
                new CombatWeaponProfile(2, 1, 2));
        }
    }

    public CombatScreenMode Mode { get; private set; } =
        CombatScreenMode.Begin;

    public bool Completed => result is not null;

    public bool ReturnRequested { get; private set; }

    public CombatEncounterResult? Result => result;

    public CombatOutcome? Outcome => result?.Outcome.Outcome;

    public bool Automatic => automatic;

    public int EnemyCount => encounter.CreatureCount;

    public IReadOnlyList<CombatantState> Combatants => combatants;

    public IReadOnlyList<CombatEncounterAction> Actions => actions;

    public CombatArenaState? Arena => arena;

    public int Selection { get; private set; }

    public int ActionSelection { get; private set; }

    public int Round => combat?.Round ?? 0;

    public CombatantState? Current => combat?.Current;

    public CombatantState? FocusedCombatant =>
        Mode == CombatScreenMode.ManualTarget
            ? ManualAimTarget
            : Mode is CombatScreenMode.Target or
                CombatScreenMode.CastTarget or
                CombatScreenMode.UseTarget
                ? targets.ElementAtOrDefault(Selection)
                : Current;

    public CombatPosition? FocusedMoveDestination =>
        Mode == CombatScreenMode.Move && Current is { } current
            ? new CombatPosition(
                Math.Clamp(
                    current.Position.X + MoveOptions[
                        Selection].X,
                    0,
                    CombatPosition.MaximumX),
                Math.Clamp(
                    current.Position.Y + MoveOptions[
                        Selection].Y,
                    0,
                    CombatPosition.MaximumY))
            : null;

    public CombatPosition? FocusedPosition =>
        Mode == CombatScreenMode.ManualTarget
            ? manualAimPosition
            : FocusedMoveDestination ??
                FocusedCombatant?.Position;

    public CombatPosition ManualAimPosition =>
        manualAimPosition;

    public CombatantState? ManualAimTarget =>
        manualAimAllowsGround
            ? null
            : targets.FirstOrDefault(target =>
                IsManualTargetAllowed(target) &&
                GridIconFootprint.GetTiles(
                        new(
                            target.Position.X,
                            target.Position.Y),
                        NormalizeIconSize(target))
                    .Contains(
                        new(
                            manualAimPosition.X,
                            manualAimPosition.Y)));

    public bool ManualAimValid =>
        Mode == CombatScreenMode.ManualTarget &&
        (manualAimAllowsGround
            ? IsManualGroundAllowed()
            : ManualAimTarget is not null);

    public byte CombatPictureId(CharacterId id) =>
        combatPictureIds.GetValueOrDefault(id);

    public byte SpriteFrameOffset(CharacterId id)
    {
        var action = actions.LastOrDefault();
        return action?.Actor == id &&
            action.Decision.Intent is not
                (CombatAiIntent.Done or
                 CombatAiIntent.Guard)
            ? (byte)128
            : (byte)0;
    }

    public string Status { get; private set; } =
        "Press Enter to begin combat.";

    public IReadOnlyList<string> Options =>
        Mode switch
        {
            CombatScreenMode.Commands => CommandOptions,
            CombatScreenMode.Target =>
                targets.Select(target =>
                    target.Character.Identity.Name).ToArray(),
            CombatScreenMode.Move =>
                MoveOptions.Select(option => option.Name).ToArray(),
            CombatScreenMode.CastSpell =>
                castEntries.Select(CastSpellLabel).ToArray(),
            CombatScreenMode.UseItem =>
                castEntries.Select(CastSpellLabel).ToArray(),
            CombatScreenMode.CastTarget =>
                targets.Select(target =>
                    target.Character.Identity.Name).ToArray(),
            CombatScreenMode.UseTarget =>
                targets.Select(target =>
                    target.Character.Identity.Name).ToArray(),
            _ => [],
        };

    public string ActionSummary =>
        actions.Count == 0
            ? "No combat actions were recorded."
            : FormatAction(actions[ActionSelection]);

    public IReadOnlyList<string> ActionLog =>
        actions.Select(FormatAction).ToArray();

    public void MoveSelection(int amount)
    {
        if (Options.Count == 0)
        {
            return;
        }
        Selection =
            (Selection + amount % Options.Count + Options.Count) %
            Options.Count;
    }

    public void MoveAction(int amount)
    {
        if (actions.Count == 0)
        {
            return;
        }
        ActionSelection =
            (ActionSelection + amount % actions.Count + actions.Count) %
            actions.Count;
    }

    public void Activate()
    {
        switch (Mode)
        {
            case CombatScreenMode.Begin:
                BeginEncounter();
                return;
            case CombatScreenMode.Commands:
                ActivateCommand(Selection);
                return;
            case CombatScreenMode.Target:
                AttackTarget(targets[Selection]);
                return;
            case CombatScreenMode.Move:
                MoveCurrent();
                return;
            case CombatScreenMode.CastSpell:
                SelectCastSpell();
                return;
            case CombatScreenMode.CastTarget:
                CastTarget(targets[Selection]);
                return;
            case CombatScreenMode.UseItem:
                SelectUseItem();
                return;
            case CombatScreenMode.UseTarget:
                CastTarget(targets[Selection]);
                return;
            case CombatScreenMode.ManualTarget:
                ConfirmManualTarget();
                return;
            case CombatScreenMode.Complete:
                ReturnRequested = true;
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown combat screen mode {Mode}.");
        }
    }

    public void Cancel()
    {
        if (Mode is
            CombatScreenMode.Target or
            CombatScreenMode.Move or
            CombatScreenMode.CastSpell or
            CombatScreenMode.CastTarget or
            CombatScreenMode.UseItem or
            CombatScreenMode.UseTarget)
        {
            Mode = CombatScreenMode.Commands;
            Selection = 0;
            Status = "Choose a combat action.";
        }
        else if (Mode == CombatScreenMode.ManualTarget)
        {
            Mode = manualReturnMode;
            var manualTarget = ManualAimTarget;
            Selection = Math.Max(
                0,
                manualTarget is null
                    ? -1
                    : targets.ToList().IndexOf(
                        manualTarget));
            Status = "Target selection cancelled.";
            manualAimAllowsGround = false;
        }
    }

    public void BeginManualTarget()
    {
        if (Mode is not
            (CombatScreenMode.Target or
             CombatScreenMode.CastTarget or
             CombatScreenMode.UseTarget) ||
            targets.Count == 0)
        {
            return;
        }
        manualReturnMode = Mode;
        manualAimAllowsGround = false;
        manualAimPosition =
            targets[Selection].Position;
        Mode = CombatScreenMode.ManualTarget;
        Status = "Manual target cursor. Enter confirms; Esc cancels.";
    }

    private void BeginManualGroundTarget(
        CombatScreenMode returnMode)
    {
        manualReturnMode = returnMode;
        manualAimAllowsGround = true;
        manualAimPosition = Current?.Position ??
            throw new InvalidOperationException(
                "Ground targeting requires a current combatant.");
        Mode = CombatScreenMode.ManualTarget;
        Status =
            "Choose a ground cell. Enter confirms; Esc cancels.";
    }

    public void MoveManualTarget(
        int deltaX,
        int deltaY)
    {
        if (Mode != CombatScreenMode.ManualTarget)
        {
            return;
        }
        manualAimPosition = new(
            Math.Clamp(
                manualAimPosition.X + deltaX,
                0,
                CombatPosition.MaximumX),
            Math.Clamp(
                manualAimPosition.Y + deltaY,
                0,
                CombatPosition.MaximumY));
        Status = ManualAimValid
            ? manualAimAllowsGround
                ? $"Ground target {manualAimPosition.X},{manualAimPosition.Y}."
                : $"Target {ManualAimTarget!.Character.Identity.Name}."
            : manualAimAllowsGround
                ? "Ground target is out of range or blocked."
                : "No target at cursor.";
    }

    private void BeginEncounter()
    {
        var partyCombatants = party.Members
            .Select((member, index) => new CombatantState(
                member,
                CombatSide.Player,
                new(1, 1 + index),
                isPartyMember: true))
            .ToArray();
        var expanded = new EclCombatEncounterFactory(catalog)
            .CreateCombatants(
                encounter,
                partyCombatants,
                index => new(
                    3 + index % 47,
                    1 + index / 47));
        var enemyPictureIds = encounter.Monsters
            .SelectMany(group =>
                Enumerable.Repeat(
                    group.CombatPictureId,
                    group.Count))
            .ToArray();
        var enemyIndex = 0;
        foreach (var combatant in expanded.Where(
                     combatant =>
                         !combatant.IsPartyMember))
        {
            combatPictureIds[
                combatant.Character.Identity.Id] =
                enemyPictureIds[enemyIndex++];
        }
        foreach (var combatant in expanded)
        {
            combatant.SetPrimaryWeapon(
                weapons is not null
                    ? weapons.Resolve(
                        combatant.Character)
                    : combatant.IsPartyMember
                        ? new(2, 1, 8)
                        : new(2, 1, 4));
        }

        combatants = expanded;
        attack = new(random);
        move = new(attack);
        coordinator = new(
            attack,
            spells: spellCatalog,
            ammunition: readiedItems is null
                ? null
                : combatant =>
                    readiedItems.FindDamagingRangedWeapon(
                        combatant.Character),
            baseItems: baseItems,
            weapons: weapons);
        var generated = new CombatArenaState();
        ICombatArenaMap activeArena = generated;
        if (mapState is not null)
        {
            var dungeon =
                new GeoDungeonArenaSource(mapState.Map);
            generated = new DungeonArenaGenerator(random)
                .Generate(
                    dungeon,
                    mapState.X,
                    mapState.Y);
            activeArena = generated;
            var unplaced = new CombatPlacementService(
                    activeArena,
                    dungeon,
                    mapState.X,
                    mapState.Y,
                    overland: false)
                .PlaceAll(
                    combatants,
                    (GridDirection)mapState.Facing,
                    encounter.Distance);
            if (unplaced.Count > 0)
            {
                throw new InvalidOperationException(
                    $"{unplaced.Count} combatants could not be " +
                    "placed in the generated dungeon arena.");
            }
        }
        arena = generated;
        combat = new(
            combatants,
            random,
            roundLimit: 15,
            arenaMap: activeArena);
        combat.Start();
        if (automatic)
        {
            Mode = CombatScreenMode.Commands;
        }
        BeginRound();
        ContinueUntilPlayer();
    }

    public bool AdvanceAutomatic()
    {
        if (!automatic)
        {
            return false;
        }
        if (Mode == CombatScreenMode.Begin)
        {
            BeginEncounter();
            return true;
        }
        if (result is not null)
        {
            ReturnRequested = true;
            return true;
        }

        ContinueUntilPlayer();
        return true;
    }

    private void BeginRound()
    {
        combat!.BeginRound(
            combat.Round == 0
                ? encounter.SurpriseMask
                : (byte)0);
    }

    private void ContinueUntilPlayer()
    {
        while (combat!.IsActive)
        {
            var current = combat.Current;
            if (current is null)
            {
                FinishRound();
                if (result is not null)
                {
                    return;
                }
                continue;
            }

            if (current.IsPartyMember && !automatic)
            {
                var preparation = combat.PrepareTurn(current);
                if (!preparation.CanAct)
                {
                    current.EndActions();
                    actions.Add(new(
                        combat.Round,
                        current.Character.Identity.Id,
                        new(CombatAiIntent.Done)));
                    combat.AdvanceTurn();
                    continue;
                }

                Mode = CombatScreenMode.Commands;
                Selection = 0;
                Status =
                    $"{current.Character.Identity.Name}'s turn.";
                return;
            }

            actions.AddRange(
                coordinator!.RunCurrentTurn(
                    combat,
                    new(
                        MaximumRounds: combat.RoundLimit,
                        SurpriseMask: encounter.SurpriseMask)));
            combat.AdvanceTurn();
            if (automatic)
            {
                return;
            }
        }
    }

    private void FinishRound()
    {
        var round = combat!.EndRound();
        rounds.Add(round);
        if (round.Complete)
        {
            var outcome = combat.EndAndCleanup(round.Outcome);
            result = new(
                outcome,
                actions.ToArray(),
                rounds.ToArray());
            Mode = CombatScreenMode.Complete;
            Selection = 0;
            ActionSelection = Math.Max(0, actions.Count - 1);
            Status = $"Combat outcome: {outcome.Outcome}.";
            return;
        }

        if (combat.Round >= combat.RoundLimit)
        {
            var outcome = combat.EndAndCleanup(
                CombatOutcome.RoundLimit);
            result = new(
                outcome,
                actions.ToArray(),
                rounds.ToArray());
            Mode = CombatScreenMode.Complete;
            Status = "Round limit reached.";
            return;
        }

        BeginRound();
    }

    private void ActivateCommand(int command)
    {
        switch (command)
        {
            case 0:
                targets = combat!.GetAdjacentEnemyTargets(
                    Current!.Character.Identity.Id)
                    .Select(entry => entry.Target)
                    .ToArray();
                if (targets.Count == 0)
                {
                    Status = "No adjacent enemy to attack.";
                    return;
                }
                Mode = CombatScreenMode.Target;
                Selection = 0;
                Status = "Choose an attack target.";
                return;
            case 1:
                Mode = CombatScreenMode.Move;
                Selection = 0;
                Status = "Choose a direction.";
                return;
            case 2:
                BeginCast();
                return;
            case 3:
                BeginUse();
                return;
            case 4:
                GuardCurrent();
                return;
            case 5:
                EndPlayerTurn();
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown combat command {command}.");
        }
    }

    private void AttackTarget(CombatantState target)
    {
        var current = Current!;
        var outcome = attack!.ExecuteEquipped(
            combat!,
            current,
            target);
        actions.Add(new(
            combat!.Round,
            current.Character.Identity.Id,
            new(
                CombatAiIntent.MeleeAttack,
                target.Character.Identity.Id),
            Attack: outcome));
        Mode = CombatScreenMode.Commands;
        Selection = 0;
        Status = outcome.Hit
            ? $"{current.Character.Identity.Name} hits for {outcome.DamageApplied}."
            : $"{current.Character.Identity.Name} misses.";
        if (current.Initiative == 0)
        {
            FinishPlayerActions();
        }
    }

    private void ConfirmManualTarget()
    {
        if (manualAimAllowsGround)
        {
            if (!IsManualGroundAllowed())
            {
                Status =
                    "The ground target is out of range or line of sight.";
                return;
            }
            CastGroundTarget();
            return;
        }
        if (ManualAimTarget is not { } target)
        {
            Status = "The cursor does not identify a valid target.";
            return;
        }
        var returnMode = manualReturnMode;
        Selection = Array.IndexOf(
            targets.ToArray(),
            target);
        Mode = returnMode;
        if (returnMode == CombatScreenMode.Target)
        {
            AttackTarget(target);
            return;
        }
        CastTarget(target);
    }

    private void MoveCurrent()
    {
        var current = Current!;
        var direction = MoveOptions[Selection];
        var destination = new CombatPosition(
            Math.Clamp(
                current.Position.X + direction.X,
                0,
                CombatPosition.MaximumX),
            Math.Clamp(
                current.Position.Y + direction.Y,
                0,
                CombatPosition.MaximumY));
        var outcome = move!.Execute(
            combat!,
            current.Character.Identity.Id,
            destination);
        actions.Add(new(
            combat!.Round,
            current.Character.Identity.Id,
            new(CombatAiIntent.Move),
            Movement: outcome));
        Mode = CombatScreenMode.Commands;
        Selection = 0;
        Status = outcome.Moved
            ? $"{current.Character.Identity.Name} moves."
            : "That direction is blocked.";
        if (current.Movement == 0 && current.Initiative == 0)
        {
            FinishPlayerActions();
        }
    }

    private void GuardCurrent()
    {
        var current = Current!;
        if (!current.TryGuard())
        {
            Status = "Guard is unavailable.";
            return;
        }
        actions.Add(new(
            combat!.Round,
            current.Character.Identity.Id,
            new(CombatAiIntent.Guard)));
        Status = $"{current.Character.Identity.Name} guards.";
        FinishPlayerActions();
    }

    private void BeginCast()
    {
        var current = Current!;
        var spellEntries = new SpellCastSelectionBuilder()
            .Build(current.Character, inCombat: true);
        castEntries = spellEntries
            .Where(entry =>
                spellCatalog.TryGet(
                    entry.Spell,
                    out var profile) &&
                profile.CombatAllowed)
            .ToArray();
        if (castEntries.Count == 0)
        {
            Status = "No spells are available to cast.";
            return;
        }
        Mode = CombatScreenMode.CastSpell;
        Selection = 0;
        Status = "Choose a combat spell.";
    }

    private void SelectCastSpell()
    {
        selectedCast = castEntries[Selection];
        if (UsesGroundTarget(selectedCast.Spell))
        {
            BeginManualGroundTarget(
                CombatScreenMode.CastSpell);
            return;
        }
        targets = combat!.Combatants
            .Where(target => target.IsInPlay)
            .ToArray();
        Mode = CombatScreenMode.CastTarget;
        Selection = 0;
        Status = "Choose a spell target.";
    }

    private void BeginUse()
    {
        if (!CombatActionPolicy.CanUseItem(Current!))
        {
            Status = "This character cannot use an item now.";
            return;
        }
        var selections = new SpellCastSelectionBuilder()
            .Build(Current!.Character, inCombat: true)
            .Where(entry =>
                entry.Source.Kind ==
                    SpellCastSourceKind.Item);
        if (baseItems is not null)
        {
            selections = selections.Concat(
                Current!.Character.Inventory
                    .Where(item =>
                        item.Equipped &&
                        item.Variant is StandardItemData)
                    .Select(item =>
                        (Item: item,
                         Data: (StandardItemData)item.Variant))
                    .Where(entry =>
                        entry.Data.Special < 0x80 &&
                        entry.Data.Effect.Value > 0)
                    .Select(entry =>
                    {
                        var spellValue = entry.Data.Effect.Value > 56
                            ? entry.Data.Effect.Value - 23
                            : entry.Data.Effect.Value;
                        return new SpellCastSelection(
                            new(checked((byte)spellValue)),
                            SpellCastSource.FromItem(entry.Item));
                    }));
        }
        castEntries = selections
            .Where(entry =>
                spellCatalog.TryGet(
                    entry.Spell,
                    out var profile) &&
                profile.CombatAllowed)
            .ToArray();
        if (castEntries.Count == 0)
        {
            Status = "No usable scrolls are available.";
            return;
        }
        Mode = CombatScreenMode.UseItem;
        Selection = 0;
        Status = "Choose a scroll spell.";
    }

    private void SelectUseItem()
    {
        selectedCast = castEntries[Selection];
        if (UsesGroundTarget(selectedCast.Spell))
        {
            BeginManualGroundTarget(
                CombatScreenMode.UseItem);
            return;
        }
        targets = combat!.Combatants
            .Where(target => target.IsInPlay)
            .ToArray();
        Mode = CombatScreenMode.UseTarget;
        Selection = 0;
        Status = "Choose an item target.";
    }

    private void CastTarget(CombatantState target)
    {
        var current = Current!;
        var selection = selectedCast!;
        try
        {
            var outcome = coordinator!.ExecutePlayerSpell(
                combat!,
                current,
                target,
                selection.Spell,
                selection.Source);
            actions.Add(outcome);
            Status =
                $"Casting {KnownSpellNames.Get(selection.Spell) ?? "spell"}.";
            Mode = CombatScreenMode.Commands;
            Selection = 0;
            castEntries = [];
            selectedCast = null;
            if (current.QueuedSpell is not null)
            {
                var activeCombat = combat!;
                actions.AddRange(coordinator.RunCurrentTurn(
                    activeCombat,
                    new(
                        MaximumRounds: activeCombat.RoundLimit,
                        SurpriseMask: encounter.SurpriseMask),
                    prepare: false));
            }
            if (current.Initiative == 0)
            {
                FinishPlayerActions();
            }
        }
        catch (InvalidOperationException exception)
        {
            Status = exception.Message;
        }
    }

    private void CastGroundTarget()
    {
        var current = Current!;
        var selection = selectedCast!;
        try
        {
            var outcome =
                coordinator!.ExecutePlayerSpellAt(
                    combat!,
                    current,
                    manualAimPosition,
                    selection.Spell,
                    selection.Source);
            actions.Add(outcome);
            Status =
                $"Casting {KnownSpellNames.Get(selection.Spell) ?? "spell"} at {manualAimPosition.X},{manualAimPosition.Y}.";
            Mode = CombatScreenMode.Commands;
            Selection = 0;
            castEntries = [];
            selectedCast = null;
            manualAimAllowsGround = false;
            if (current.QueuedSpell is not null)
            {
                var activeCombat = combat!;
                actions.AddRange(
                    coordinator.RunCurrentTurn(
                        activeCombat,
                        new(
                            MaximumRounds:
                                activeCombat.RoundLimit,
                            SurpriseMask:
                                encounter.SurpriseMask),
                        prepare: false));
            }
            if (current.Initiative == 0)
            {
                FinishPlayerActions();
            }
        }
        catch (InvalidOperationException exception)
        {
            Status = exception.Message;
        }
    }

    private void EndPlayerTurn()
    {
        var current = Current!;
        current.EndActions();
        actions.Add(new(
            combat!.Round,
            current.Character.Identity.Id,
            new(CombatAiIntent.Done)));
        FinishPlayerActions();
    }

    private void FinishPlayerActions()
    {
        combat!.AdvanceTurn();
        ContinueUntilPlayer();
    }

    private string FormatAction(CombatEncounterAction action)
    {
        var actor = combatants
            .FirstOrDefault(combatant =>
                combatant.Character.Identity.Id == action.Actor);
        var actorName = actor?.Character.Identity.Name ??
            $"Character {action.Actor.Value}";
        var actorHealth = actor is null
            ? string.Empty
            : $" {actor.Character.CurrentHitPoints}/" +
              $"{actor.Character.MaximumHitPoints}";
        var targetCombatant = action.Decision.Target is { } targetId
            ? combatants
                .FirstOrDefault(combatant =>
                    combatant.Character.Identity.Id == targetId)
            : null;
        var targetText = targetCombatant is null
            ? string.Empty
            : $" -> {targetCombatant.Character.Identity.Name} " +
              $"{targetCombatant.Character.CurrentHitPoints}/" +
              $"{targetCombatant.Character.MaximumHitPoints}";
        var detail = action.Attack is { } attack
            ? attack.Hit
                ? $"HIT {attack.DamageApplied}"
                : "MISS"
            : action.Movement is not null
                ? action.Movement.Moved ? "MOVED" : "BLOCKED"
                : action.Spell is not null
                    ? "SPELL RESOLVED"
                    : action.Decision.Intent.ToString()
                        .ToUpperInvariant();
        return $"R{action.Round} {actorName}{actorHealth} " +
            $"{detail}{targetText}";
    }

    private static string CastSpellLabel(
        SpellCastSelection selection)
    {
        var name = KnownSpellNames.Get(selection.Spell) ??
            $"Spell {selection.Spell.Value}";
        var source = selection.Source.Kind ==
            SpellCastSourceKind.Memorized
            ? "memorized"
            : selection.Source.Item!.Name;
        return $"{name} ({source})";
    }

    private static byte NormalizeIconSize(
        CombatantState combatant)
    {
        var size = (byte)(
            combatant.Character.Appearance.IconDimensions &
            0x07);
        return size == 0 ? (byte)1 : size;
    }

    private bool IsManualTargetAllowed(
        CombatantState target)
    {
        if (manualReturnMode is CombatScreenMode.Target)
        {
            return true;
        }
        if (selectedCast is not { } selection ||
            Current is not { } current ||
            combat is not { } activeCombat)
        {
            return false;
        }
        var definition =
            KnownSpellDefinitions.All.FirstOrDefault(
                candidate =>
                    candidate.Id == selection.Spell);
        var range = definition is null
            ? spellCatalog.TryGet(
                    selection.Spell,
                    out var profile)
                ? profile.Range
                : 0
            : MagicSpellRules.CalculateSpellRange(
                current.Character,
                definition,
                castByItem:
                    selection.Source.Kind ==
                    SpellCastSourceKind.Item);
        return activeCombat.WalkLine(
                current.Character.Identity.Id,
                target.Position,
                range)
            .Reached &&
            activeCombat.CanTarget(
                current.Character.Identity.Id,
                target.Character.Identity.Id,
                allowSameSide: true);
    }

    private bool IsManualGroundAllowed()
    {
        if (selectedCast is not { } selection ||
                Current is not { } current ||
                combat is not { } activeCombat)
        {
                return false;
        }
        var definition =
                KnownSpellDefinitions.All.FirstOrDefault(
                    candidate =>
                        candidate.Id == selection.Spell);
        if (definition is null ||
                definition.Area % 16 is < 8 or > 14)
        {
                return false;
        }
        var range = MagicSpellRules.CalculateSpellRange(
                current.Character,
                definition,
                castByItem:
                    selection.Source.Kind ==
                    SpellCastSourceKind.Item);
        return activeCombat.WalkLine(
                    current.Character.Identity.Id,
                    manualAimPosition,
                    range)
                .Reached;
    }

    private static bool UsesGroundTarget(
        SpellId spell) =>
        KnownSpellDefinitions.All.Any(
                definition =>
                    definition.Id == spell &&
                    definition.Area % 16 is >= 8 and <= 14);
}
