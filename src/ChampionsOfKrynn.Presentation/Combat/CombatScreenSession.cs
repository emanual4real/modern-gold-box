using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Maps;
using ModernGoldBox.Core;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class CombatScreenSession
{
    private readonly Party party;
    private readonly EclEncounterState encounter;
    private readonly bool automatic;
    private readonly byte hostileMoraleBase;
    private readonly byte partyMovementModifier;
    private readonly ZoneThac0Modifiers zoneThac0;
    private readonly IEclCreatureCatalog catalog;
    private readonly IRandom random;
    private readonly ExplorationMapState? mapState;
    private readonly BaseItemCatalog? baseItems;
    private readonly bool overland;
    private readonly OverlandFacing? overlandFacing;
    private readonly ReadiedItemQuery? readiedItems;
    private readonly CombatWeaponCatalog? weapons;
    private readonly CombatSpellCatalog spellCatalog =
        SourceCombatSpellCatalog.Create();
    private readonly List<CombatEncounterAction> actions = [];
    private readonly List<CombatRoundResult> rounds = [];
    private CombatAttackCommand? attack;
    private CombatRangedAttackCommand? rangedAttack;
    private CombatFleeCommand? flee;
    private CombatMoveCommand? move;
    private CombatEncounterCoordinator? coordinator;
    private CombatSession? combat;
    private CombatArenaState? arena;
    private CombatEncounterResult? result;
    private CombatAiTurn? computerTurn;
    private CombatAiKey pendingComputerTurnKey;
    private CombatAiKey menuKey;
    private IReadOnlyList<CombatantState> combatants = [];
    private IReadOnlyList<CombatantState> targets = [];
    private IReadOnlyList<SpellCastSelection> castEntries = [];
    private LabeledVerticalMenu? castMenu;
    private HorizontalMenuSession? castCommands;
    private IReadOnlyList<SpellMenuEntry> castMenuEntries = [];
    private Item? castMenuScroll;
    private CharacterViewSession? itemUseView;
    private SpellCastSelection? selectedCast;
    // True while the player aims a queued spell that resolves after its
    // cast delay (combat.pas:238-242): leaving the aim asks 'Abort
    // Spell? ' instead of going back to the menus.
    private bool resumingQueuedCast;
    private CombatScreenMode manualReturnMode;
    private CombatPosition manualAimPosition;
    private MoveUndoState? moveUndo;
    private CharacterId? pendingAllyTarget;
    private CombatScreenMode pendingAllyReturnMode;
    private int targetSelection;
    private bool manualAimAllowsGround;
    // cbtacts.pas:1838-1840: after the manual cursor is left with Exit,
    // CombatAimMenu's currentTarget is nil and the aim cell is the one the
    // cursor started from. Kept only for area types 8-14 and 15, whose
    // SelectCombatTargets branches take a cell with no creature
    // (cbtacts.pas:1189-1210).
    private CombatPosition? clearedAimCell;
    // cbtacts.pas:1816 CombatAimMenu's local 'ground': True when the menu
    // opens and after Next or Prev (lines 1821, 1827), and otherwise the
    // 'valid' that ManualAimCursor last left (line 1830 passes it as the
    // var parameter). AimTargetMenu offers Target only while it is True
    // (line 1518).
    private bool aimCellValid = true;
    // A ScrollView(x, y, 0, 8) the aim menus ask for (cbtmap.pas:386-412):
    // the view is recentred on the cell unless it is already the centre.
    private CombatPosition? pendingViewRecenter;
    private CombatPosition manualStartPosition;
    private readonly GameClock? clock;
    private readonly bool antiMagic;
    private readonly QuickFightMagic quickFightMagic;
    private readonly Action? clockHourCarried;
    private CombatRoundResult? pendingContinueRound;
    private CombatSpellTargetSelection? spellPicks;
    private CombatScreenMode spellPickMode;
    private readonly Dictionary<CharacterId, byte>
        combatPictureIds = [];

    public CombatScreenSession(
        Party party,
        EclEncounterState encounter,
        IEclCreatureCatalog catalog,
        IRandom random,
        ExplorationMapState? mapState = null,
        BaseItemCatalog? baseItems = null,
        bool automatic = false,
        byte gameDelay = 0,
        byte hostileMoraleBase = 0,
        byte partyMovementModifier = 0,
        bool overland = false,
        OverlandFacing? overlandFacing = null,
        GameClock? clock = null,
        Action? clockHourCarried = null,
        bool developerUnlocked = false,
        bool antiMagic = false,
        QuickFightMagic? quickFightMagic = null,
        ZoneThac0Modifiers zoneThac0 = default)
    {
        this.zoneThac0 = zoneThac0;
        this.quickFightMagic = quickFightMagic ?? new();
        this.clock = clock;
        // c_gbvm.pas:ANTI_MAGIC ($4BE5), read by viewchar.pas:485 and
        // combatai.pas:193; no combat path changes it.
        this.antiMagic = antiMagic;
        this.clockHourCarried = clockHourCarried;
        DeveloperUnlocked = developerUnlocked;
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
        this.hostileMoraleBase = hostileMoraleBase;
        this.partyMovementModifier = partyMovementModifier;
        this.overland = overland;
        this.overlandFacing = overlandFacing;
        this.mapState = mapState;
        this.baseItems = baseItems;
        GameDelay = gameDelay > 9 ? (byte)9 : gameDelay;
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

    private void ConfirmAllyAttack(bool confirmed)
    {
        var target = combatants.FirstOrDefault(
            candidate =>
                candidate.Character.Identity.Id ==
                pendingAllyTarget);
        pendingAllyTarget = null;
        Mode = pendingAllyReturnMode;
        Selection = 0;
        if (!confirmed || target is null)
        {
            Status = "Movement continues.";
            return;
        }
        // DECIDED (user, 2026-12-24, CB-1): only the flag is set, as in DKK (cbtacts.pas:1382-1398). CoK's CheckAttackAlly
        // (cbtacts.pas:1456-1481) also turns every healthy NPC of the party hostile.
        AttackedAlly = true;
        AttackTarget(target, allowSameSide: true);
    }

    private void ConfirmFlee(bool confirmed)
    {
        if (!confirmed)
        {
            Mode = CombatScreenMode.Move;
            Selection = 0;
            Status = "Movement continues.";
            return;
        }
        var current = Current!;
        var result = flee!.Execute(
            combat!,
            current);
        AddAction(new(
            combat!.Round,
            current.Character.Identity.Id,
            new(CombatAiIntent.Flee),
            Flee: result));
        moveUndo = null;
        Status = result.Escaped
            ? $"{current.Character.Identity.Name} flees."
            : $"{current.Character.Identity.Name} cannot escape.";
        FinishPlayerActions();
    }

    public CombatScreenMode Mode { get; private set; } =
        CombatScreenMode.Begin;

    public bool Completed => result is not null;

    private IEnumerator<AgingPage<CombatantState>>? aging;
    private CombatOutcome agingOutcome;

    /// <summary>The aging message that waits for a key, or null.</summary>
    public AgingPage<CombatantState>? AgingPage =>
        Mode == CombatScreenMode.AgingDeaths ? aging!.Current : null;

    public bool ReturnRequested { get; private set; }

    public CombatEncounterResult? Result => result;

    public CombatOutcome? Outcome => result?.Outcome.Outcome;

    public bool Automatic => automatic;

    public byte GameDelay { get; private set; }

    public bool AttackedAlly { get; private set; }

    public bool MagicEnabled
    {
        get => quickFightMagic.IsOn;
        private set => quickFightMagic.IsOn = value;
    }

    public int EnemyCount => encounter.CreatureCount;

    public IReadOnlyList<CombatantState> Combatants => combatants;

    public IReadOnlyList<CombatEncounterAction> Actions => actions;

    /// <summary>
    /// Round-end events (CreatureDowned, "explodes.") with the number of
    /// actions recorded before them, for presentation in order.
    /// </summary>
    public IReadOnlyList<CombatRoundEvents> RoundEvents => roundEvents;

    private readonly List<CombatRoundEvents> roundEvents = [];

    /// <summary>
    /// Records an action with the session events no command took
    /// (<see cref="CombatEncounterAction.WithSessionEvents"/>).
    /// </summary>
    private void AddAction(CombatEncounterAction action) =>
        actions.Add(combat is { } session
            ? action.WithSessionEvents(session)
            : action);

    private void AddActions(IEnumerable<CombatEncounterAction> added)
    {
        var before = actions.Count;
        actions.AddRange(added);
        if (actions.Count > before && combat is { } session)
        {
            actions[^1] = actions[^1].WithSessionEvents(session);
        }
    }

    private readonly Dictionary<int, double> presentationHolds = [];

    /// <summary>
    /// Seconds the presentation waits before showing the action at
    /// <paramref name="actionIndex"/> in <see cref="Actions"/>: the
    /// Delay(200) of combat.pas:297 and 571 when the computer takes over.
    /// </summary>
    /// <summary>
    /// The side panel for a creature as printed (charhlp.pas:606-641
    /// CombatPrintCreatureInfo): its name, the snapshot's numbers and
    /// status, and the readied weapon named by PrintItemString, with the
    /// Detect Magic mark when a party member has Detect Magic (lines
    /// 476-485).
    /// </summary>
    public IReadOnlyList<CombatPanelLine> CreatureInfoLines(
        CombatCreatureInfoSnapshot info)
    {
        ArgumentNullException.ThrowIfNull(info);
        var creature = combatants.FirstOrDefault(candidate =>
            candidate.Character.Identity.Id == info.Creature);
        if (creature is null)
        {
            return [];
        }
        var character = creature.Character;
        var weapon = readiedItems?.GetReadiedWeapon(character) ??
            character.Runtime.Equipped[0];
        var detectMagic = combatants.Any(candidate =>
            candidate.IsPartyMember &&
            candidate.Character.HasEffect(KnownEffectIds.DetectMagic));
        return CombatCreatureInfoLayout.Build(
            info,
            character.Identity.Name,
            weapon is null
                ? null
                : ItemDisplayNameService.Format(weapon, detectMagic));
    }

    /// <summary>
    /// cbtacts.pas:1276-1281 CastSpellCombat: a player's cast marks the
    /// panel dirty and prints the caster before the spell.
    /// </summary>
    private static CombatEncounterAction WithCasterPrint(
        CombatEncounterAction action,
        CombatCreatureInfoEvent print) =>
        action with { LeadingEvents = [print, .. action.LeadingEvents] };

    public double PresentationHoldBefore(int actionIndex) =>
        presentationHolds.GetValueOrDefault(actionIndex);

    private void HoldBeforeNextAction(double seconds) =>
        presentationHolds[actions.Count] =
            presentationHolds.GetValueOrDefault(actions.Count) + seconds;

    public CombatArenaState? Arena => arena;

    /// <summary>
    /// The terrain id drawn for a cell. The source writes acid pools,
    /// stinking clouds and bodies into the arena cells themselves
    /// (c_terr.pas:8-12; cbtmap.pas:558-559 CreatureDowned,
    /// combatst.pas:782 PlaceAllCreatures, magic.pas:1502 and effhndlr.pas
    /// clouds and pools), so they draw as those tiles;
    /// the port keeps them in the combat terrain state.
    /// </summary>
    public byte? TerrainIdAt(CombatPosition position)
    {
        if (arena is null)
        {
            return null;
        }
        return (combat?.Terrain.GetTerrain(position) ??
                arena.GetTerrain(position)) switch
            {
                CombatTerrainKind.AcidPool => 29,
                CombatTerrainKind.StinkingCloud => 30,
                CombatTerrainKind.Cloudkill => ChampionsCombatPolicy.CloudkillTerrainId,
                CombatTerrainKind.Corpse => 31,
                _ => arena.GetTerrainId(position),
            };
    }

    /// <summary>
    /// The terrain to keep drawing on a downed creature's cell until its
    /// skull flash ends, or null to draw the cell as it is: the terrain
    /// under the acid pool it left, else under its latest body
    /// (cbtmap.pas:556 downedCreatures[].terrain). A repeated body records the corpse it lies on (the
    /// duplicate-check SOURCE DEFECT on CombatSession.CreatureDowned), so
    /// the latest body over other terrain is preferred.
    /// </summary>
    /// <remarks>
    /// DECIDED: user override (2026-12-21): the source draws the acid
    /// pool before the skull flash, under the falling creature's icon
    /// (effhndlr.pas:1572-1575, then cbtmap.pas:541-552). The port shows the
    /// pool once the flash has ended.
    /// </remarks>
    public (CombatPosition Position, byte TerrainId)? HeldTerrainIdAt(
        CharacterId creature)
    {
        if (arena is not null &&
            combat?.Terrain.AcidPools.LastOrDefault(candidate =>
                candidate.Owner == creature) is { } pool)
        {
            return (pool.Position, DrawnId(pool.UnderlyingTerrain, pool.Position));
        }
        var bodies = combat?.DownedBodies
            .Where(candidate => candidate.Creature == creature)
            .ToArray() ?? [];
        if (arena is null ||
            (bodies.LastOrDefault(candidate =>
                 candidate.UnderlyingTerrain != CombatTerrainKind.Corpse) ??
             bodies.LastOrDefault()) is not { } body)
        {
            return null;
        }
        return (body.Position, DrawnId(body.UnderlyingTerrain, body.Position));
    }

    private byte DrawnId(CombatTerrainKind kind, CombatPosition position) =>
        kind switch
        {
            CombatTerrainKind.AcidPool => 29,
            CombatTerrainKind.StinkingCloud => 30,
            CombatTerrainKind.Cloudkill => ChampionsCombatPolicy.CloudkillTerrainId,
            CombatTerrainKind.Corpse => 31,
            _ => arena!.GetTerrainId(position),
        };

    public int Selection { get; private set; }

    public int ActionSelection { get; private set; }

    public int Round => combat?.Round ?? 0;

    public CombatantState? Current => combat?.Current;

    public CombatantState? FocusedCombatant =>
        Mode == CombatScreenMode.ManualTarget
            ? ManualCursorCreature
            : Mode is CombatScreenMode.Target or
                CombatScreenMode.CastTarget or
                CombatScreenMode.UseTarget
                ? clearedAimCell is null
                    ? targets.ElementAtOrDefault(targetSelection)
                    : null
                : Current;

    public CombatPosition? FocusedMoveDestination =>
        Mode == CombatScreenMode.Move
            ? Current?.Position
            : null;

    public CombatPosition? FocusedPosition =>
        Mode == CombatScreenMode.ManualTarget
            ? manualAimPosition
            : FocusedMoveDestination ??
                FocusedCombatant?.Position;

    public CombatPosition ManualAimPosition =>
        manualAimPosition;

    /// <summary>
    /// Takes the cell an aim menu last recentred the view on with
    /// ScrollView(x, y, 0, 8): Center (cbtacts.pas:1874-1879), Exit
    /// (lines 1880-1884) and Escape (lines 1885-1890) in CombatAimMenu,
    /// and leaving ManualAimCursor (line 1716). Null when none is waiting.
    /// </summary>
    public CombatPosition? TakeViewRecenter()
    {
        var cell = pendingViewRecenter;
        pendingViewRecenter = null;
        return cell;
    }

    /// <summary>CombatAimMenu's aim cell (px, py).</summary>
    private CombatPosition? AimCell =>
        clearedAimCell ??
            targets.ElementAtOrDefault(targetSelection)?.Position;

    public CombatantState? ManualAimTarget =>
        manualAimAllowsGround ||
        ManualCursorCreature is not { } creature ||
        !IsManualTargetAllowed(creature)
            ? null
            : creature;

    /// <summary>
    /// cbtacts.pas:1638-1659: the creature under the cursor, shown in the
    /// panel whenever the line from the aimer reaches its cell, valid or
    /// not.
    /// </summary>
    public CombatantState? ManualCursorCreature =>
        Mode == CombatScreenMode.ManualTarget &&
        combat is not null &&
        Current is not null &&
        ManualWeaponLine().Reached
            // Line 1632: GetArenaContents at the cursor cell.
            ? combat.GetArenaOccupant(manualAimPosition) ??
                combat.FindDownedBodyAt(manualAimPosition)
            : null;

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
            new CombatPresentationCueService()
                .Create(action)
                .AttackFrame
            ? (byte)128
            : (byte)0;
    }

    public string Status { get; private set; } =
        "Press Enter to begin combat.";

    public IReadOnlyList<string> Options =>
        // No menu while the computer plays a creature (combatai.pas).
        computerTurn is not null
            ? []
            : Mode switch
        {
            CombatScreenMode.Commands => CommandOptions(),
            CombatScreenMode.AgingDeaths => [],
            CombatScreenMode.View => [],
            CombatScreenMode.Done => DoneOptions(),
            CombatScreenMode.Speed => SpeedOptions(),
            CombatScreenMode.FleeConfirmation or
                CombatScreenMode.AllyAttackConfirmation or
                CombatScreenMode.ContinueBattleConfirmation or
                CombatScreenMode.FireShieldAbort or
                CombatScreenMode.QueuedSpellAbort =>
                ["Yes", "No"],
            CombatScreenMode.FireShieldFlame => ["Hot", "Cold"],
            CombatScreenMode.Target or
                CombatScreenMode.CastTarget or
                CombatScreenMode.UseTarget =>
                AimOptions(),
            CombatScreenMode.Move =>
                ["Done"],
            // cbtacts.pas:1674-1679 ManualAimCursor: one option, Target
            // on a valid cell and Exit otherwise.
            CombatScreenMode.ManualTarget =>
                ManualAimValid ? ["Target"] : ["Exit"],
            CombatScreenMode.CastSpell =>
                castCommands?.Options
                    .Select(option => option.Text)
                    .ToArray() ?? [],
            CombatScreenMode.UseItem =>
                castCommands?.Options
                    .Select(option => option.Text)
                    .ToArray() ?? [],
            _ => [],
        };

    public string ActionSummary =>
        actions.Count == 0
            ? "No combat actions were recorded."
            : FormatAction(actions[ActionSelection]);

    public IReadOnlyList<string> ActionLog =>
        actions.Select(FormatAction).ToArray();

    /// <summary>
    /// The character sheet shown by View (viewchar.pas:ViewCharMenu,
    /// reached from combat.pas:251-255); null outside View.
    /// </summary>
    public CharacterViewSession? CharacterView { get; private set; }

    public Party Party => party;

    /// <summary>
    /// Left and Right in View: the sheet's horizontal menu, or the item
    /// and money action menus.
    /// </summary>
    public void MoveViewHorizontal(int amount) =>
        CharacterView?.MoveHorizontal(amount);

    /// <summary>Up and Down in View: the sheet's list highlight.</summary>
    public void MoveViewVertical(int amount) =>
        CharacterView?.MoveSelection(amount);

    public void Type(char value)
    {
        if (CharacterView is { } view)
        {
            HandleViewResult(view, view.Type(value));
        }
    }

    public void Backspace() =>
        CharacterView?.Backspace();

    public void MoveSelection(int amount)
    {
        if (Mode is CombatScreenMode.CastSpell or CombatScreenMode.UseItem)
        {
            // menucore.pas:MenuVertical Up/Down (MoveLine).
            if (amount != 0)
            {
                castMenu?.MoveLine(down: amount > 0);
            }
            return;
        }
        if (Mode == CombatScreenMode.View)
        {
            MoveViewHorizontal(amount);
            return;
        }
        if (Options.Count == 0)
        {
            return;
        }
        Selection = SelectionCursor.Move(
            Selection,
            amount,
            Options.Count);
    }

    /// <summary>
    /// True when the options are a menucore.pas:MenuHorizontal bottom-row
    /// menu, whose capital letters are hotkeys.
    /// </summary>
    /// <summary>
    /// menucore.pas:742-752 YesNoMenu sets horizontalChoice to 2, so No is
    /// highlighted first.
    /// </summary>
    private const int YesNoDefault = 1;

    private readonly Queue<string> bottomLines = new();

    /// <summary>
    /// The query MenuHorizontal draws before the menu on row 24 in
    /// LightMagenta: MoveMenu's "Move/Attack, Move Left = n" before
    /// " Done" (combat.pas:450-452), and the YesNoMenu prompts "Flee:"
    /// (line 476) and "Attack Ally: " (cbtacts.pas CheckAttackAlly).
    /// </summary>
    public string? MenuQuery =>
        computerTurn is not null
            ? null
            : Mode switch
        {
            CombatScreenMode.Move when Current is { } current =>
                $"Move/Attack, Move Left = {current.Movement / 2} ",
            CombatScreenMode.FleeConfirmation => "Flee:",
            CombatScreenMode.AllyAttackConfirmation => "Attack Ally: ",
            CombatScreenMode.ContinueBattleConfirmation =>
                "Continue Battle:",
            // magic.pas:2182 and 2197 SpellFireShield.
            CombatScreenMode.FireShieldFlame => "flame type: ",
            CombatScreenMode.FireShieldAbort => "Abort spell? ",
            // magic.pas:984 CastSpell.
            CombatScreenMode.QueuedSpellAbort => "Abort Spell? ",
            // cbtacts.pas:1535 AimTargetMenu.
            CombatScreenMode.Target or
                CombatScreenMode.CastTarget or
                CombatScreenMode.UseTarget => "Aim:",
            CombatScreenMode.ManualTarget => "(Use Cursor keys) ",
            // combat.pas:SpeedMenu lines 588-595: the query is
            // 'GameSpeed (' + gameDelay + ') :' and the menu text starts
            // with a space (' Slower Faster Exit'), so the options begin
            // one column after the query.
            CombatScreenMode.Speed => $"GameSpeed ({GameDelay}) : ",
            _ => null,
        };

    /// <summary>
    /// Returns, once and in order, each message for
    /// CharHlp.PrintBottomLine (charhlp.pas:965-971): row 24 in light
    /// green for PauseOnly, then cleared.
    /// </summary>
    public string? TakeBottomLine() =>
        bottomLines.TryDequeue(out var line) ? line : null;

    public bool HotkeyMenu =>
        Mode is CombatScreenMode.Move or
            CombatScreenMode.Commands or
            CombatScreenMode.Done or
            CombatScreenMode.Speed or
            CombatScreenMode.FleeConfirmation or
            CombatScreenMode.AllyAttackConfirmation or
            CombatScreenMode.ContinueBattleConfirmation or
            CombatScreenMode.FireShieldFlame or
            CombatScreenMode.FireShieldAbort or
            CombatScreenMode.QueuedSpellAbort or
            CombatScreenMode.Target or
            CombatScreenMode.CastTarget or
            CombatScreenMode.UseTarget or
            CombatScreenMode.ManualTarget;

    /// <summary>
    /// menucore.pas:MenuHorizontal char-select (lines 395-410): a letter
    /// or digit on the menu highlights its option and returns it, and the
    /// caller acts on it as on Enter. Returns false for other keys.
    /// </summary>
    public bool ActivateHotkey(char key)
    {
        if (Mode is CombatScreenMode.CastSpell or CombatScreenMode.UseItem)
        {
            // menucore.pas:MenuHorizontal returns only a hotkey on the
            // menu (lines 395-410): C, E, and N or P while shown.
            if (castCommands is not { } commands ||
                !commands.TrySelect(char.ToUpperInvariant(key)))
            {
                return false;
            }
            RunCastCommand(commands.SelectedHotkey);
            return true;
        }
        if (!HotkeyMenu)
        {
            return false;
        }
        var hotkey = char.ToUpperInvariant(key);
        if (hotkey is not (>= '0' and <= '9' or >= 'A' and <= 'Z'))
        {
            return false;
        }
        var options = Options;
        for (var index = 0; index < options.Count; index++)
        {
            if (options[index].Length > 0 &&
                options[index][0] == hotkey)
            {
                Selection = index;
                Activate();
                return true;
            }
        }
        return false;
    }

    public void ReleasePartyQuickFight()
    {
        foreach (var combatant in combatants.Where(
                     candidate =>
                         candidate.IsPartyMember &&
                         candidate.Character.Identity.Npc <
                             0x80))
        {
            combatant.Character.Runtime.QuickFight = 0;
        }
        Status = "Party manual control restored.";
    }

    /// <summary>
    /// combat.pas:288-298 (Alt-Q / Alt-A): every creature on the combat
    /// list goes to quick fight (TurnOnAuto, lines 605-611, which also
    /// drops a target on its own side), and roundIndex is stepped back
    /// with the creature's initiative set to TURN_FINISHED_INITIATIVE, so
    /// the same creature takes its turn again at once, under the computer
    /// (CreatureAction turns the 20 into 19, line 202).
    /// </summary>
    public void EnablePartyQuickFight()
    {
        var current = Current!;
        current.Initiative = CombatSession.TurnFinishedInitiative;
        foreach (var combatant in combatants)
        {
            combat!.TurnOnAuto(combatant.Character.Identity.Id);
        }
        // Lines 296-297: ClearBottomLine, Delay(200). The host draws
        // row 24 cleared (BottomLine.Clear) while the hold is presented.
        HoldBeforeNextAction(CombatTiming.AutoControlSeconds);
        moveUndo = null;
        Mode = CombatScreenMode.Commands;
        Selection = 0;
        if (!BeginComputerTurn(prepare: true))
        {
            ContinueUntilPlayer();
        }
    }

    /// <summary>
    /// The developer password was given (cbtacts.pas:1970); only then does
    /// Alt-X's VictoryCheat run.
    /// </summary>
    public bool DeveloperUnlocked { get; }

    /// <summary>
    /// combat.pas:300-305 (Alt-X on the command menu): with the developer
    /// password, VictoryCheat ('The Gods intervene!', every hostile Dead,
    /// every creature's actions ended) and the menu is done; otherwise
    /// 'That doesn't work' on the bottom line and the menu stays.
    /// </summary>
    public void TryVictoryCheat()
    {
        if (Mode != CombatScreenMode.Commands ||
            computerTurn is not null ||
            Current is not { } current)
        {
            return;
        }
        if (!DeveloperUnlocked)
        {
            bottomLines.Enqueue("That doesn't work");
            return;
        }
        combat!.VictoryCheat();
        AddAction(new(
            combat.Round,
            current.Character.Identity.Id,
            new(CombatAiIntent.Done)));
        moveUndo = null;
        Selection = 0;
        FinishPlayerActions();
    }

    public void ToggleMagic()
    {
        MagicEnabled = !MagicEnabled;
        // combat.pas:284-286.
        Status = MagicEnabled
            ? "Magic On"
            : "Magic Off";
        bottomLines.Enqueue(Status);
    }

    public void MoveAction(int amount)
    {
        if (actions.Count == 0)
        {
            return;
        }
        ActionSelection =
            SelectionCursor.Move(
                ActionSelection,
                amount,
                actions.Count);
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
            case CombatScreenMode.View:
                if (CharacterView is { } view)
                {
                    HandleViewResult(view, view.Activate());
                }
                else
                {
                    EndView();
                }
                return;
            case CombatScreenMode.Done:
                ActivateDoneCommand(Selection);
                return;
            case CombatScreenMode.Speed:
                ActivateSpeedCommand(Selection);
                return;
            case CombatScreenMode.FleeConfirmation:
                ConfirmFlee(Selection == 0);
                return;
            case CombatScreenMode.AllyAttackConfirmation:
                ConfirmAllyAttack(Selection == 0);
                return;
            case CombatScreenMode.ContinueBattleConfirmation:
                ConfirmContinueBattle(Selection == 0);
                return;
            case CombatScreenMode.FireShieldFlame:
                CompleteFireShield(Selection == 0
                    ? FireShieldChoice.Hot
                    : FireShieldChoice.Cold);
                return;
            case CombatScreenMode.FireShieldAbort:
                if (Selection == 0)
                {
                    CompleteFireShield(FireShieldChoice.Abort);
                }
                else
                {
                    // magic.pas:2198-2201: any answer but Y repeats the
                    // flame menu.
                    Mode = CombatScreenMode.FireShieldFlame;
                    Status = "Choose flame type.";
                }
                return;
            case CombatScreenMode.QueuedSpellAbort:
                if (Selection == 0)
                {
                    AbortQueuedSpell();
                }
                else
                {
                    // magic.pas:982-988: any answer but Y leaves ok True,
                    // so the aim menu runs again.
                    OpenQueuedSpellAim();
                }
                return;
            case CombatScreenMode.Target:
                ActivateAimCommand();
                return;
            case CombatScreenMode.Move:
                FinishMove();
                return;
            case CombatScreenMode.CastSpell:
                // MenuHorizontal returns the highlighted option's hotkey.
                if (castCommands is { } commands)
                {
                    RunCastCommand(commands.SelectedHotkey);
                }
                return;
            case CombatScreenMode.CastTarget:
                ActivateAimCommand();
                return;
            case CombatScreenMode.UseItem:
                if (castCommands is { } scrollCommands)
                {
                    RunCastCommand(scrollCommands.SelectedHotkey);
                }
                return;
            case CombatScreenMode.UseTarget:
                ActivateAimCommand();
                return;
            case CombatScreenMode.ManualTarget:
                // menucore.pas MenuHorizontal: Enter returns the shown
                // option's hotkey, so it exits on an invalid cell.
                if (ManualAimValid)
                {
                    ConfirmManualTarget();
                }
                else
                {
                    ExitManualTarget();
                }
                return;
            case CombatScreenMode.AgingDeaths:
                if (!NextAgingPage())
                {
                    FinishCombat(agingOutcome);
                }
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
        if (Mode == CombatScreenMode.View)
        {
            if (CharacterView is not { } view || view.Cancel())
            {
                EndView();
            }
            return;
        }
        if (Mode == CombatScreenMode.Move)
        {
            UndoMove();
            return;
        }
        if (Mode == CombatScreenMode.ContinueBattleConfirmation)
        {
            // menucore.pas:748-750: YesNoMenu repeats until Y or N.
            return;
        }
        if (Mode == CombatScreenMode.FireShieldFlame)
        {
            // magic.pas:2197: Escape makes MenuHorizontal return #0
            // (menucore.pas), neither H nor C, so 'Abort spell? ' asks.
            // The highlight is the shared horizontalChoice, so it stays.
            Mode = CombatScreenMode.FireShieldAbort;
            Status = "Abort spell?";
            return;
        }
        if (Mode == CombatScreenMode.QueuedSpellAbort)
        {
            // menucore.pas:748-750: YesNoMenu repeats until Y or N.
            return;
        }
        if (Mode == CombatScreenMode.FireShieldAbort)
        {
            // magic.pas:2198: Escape's #0 is not 'Y'; the flame menu
            // repeats.
            Mode = CombatScreenMode.FireShieldFlame;
            Status = "Choose flame type.";
            return;
        }
        if (Mode == CombatScreenMode.FleeConfirmation)
        {
            Mode = CombatScreenMode.Move;
            Selection = 0;
            Status = "Movement continues.";
            return;
        }
        if (Mode ==
            CombatScreenMode.AllyAttackConfirmation)
        {
            pendingAllyTarget = null;
            Mode = pendingAllyReturnMode;
            Selection = 0;
            Status = "Movement continues.";
            return;
        }
        if (Mode == CombatScreenMode.UseItem)
        {
            // menucore.pas:269-273: Escape returns 0, as Exit does.
            ReturnToItemUseView();
            return;
        }
        if (Mode is
            CombatScreenMode.Target or
            CombatScreenMode.CastTarget or
            CombatScreenMode.UseTarget)
        {
            // cbtacts.pas:1885-1890: Escape scrolls back to the cell the
            // menu opened on (oldPx, oldPy), its first target's: the
            // aimer (lines 1807-1813).
            pendingViewRecenter = targets.FirstOrDefault()?.Position;
            clearedAimCell = null;
        }
        if (Mode is
                CombatScreenMode.CastTarget or
                CombatScreenMode.UseTarget &&
            CancelSpellPicks())
        {
            return;
        }
        if (Mode is
                CombatScreenMode.CastTarget or
                CombatScreenMode.UseTarget &&
            resumingQueuedCast)
        {
            AskAbortQueuedSpell();
            return;
        }
        if (Mode is
            CombatScreenMode.Target or
            CombatScreenMode.CastSpell or
            CombatScreenMode.CastTarget or
            CombatScreenMode.UseItem or
            CombatScreenMode.UseTarget)
        {
            if (Mode is
                CombatScreenMode.UseItem or
                CombatScreenMode.UseTarget)
            {
                RefreshPrimaryAttackBudget();
            }
            Mode = CombatScreenMode.Commands;
            Selection = 0;
            Status = "Choose a combat action.";
        }
        else if (Mode == CombatScreenMode.Speed)
        {
            Mode = CombatScreenMode.Done;
            Selection = 0;
            Status = "Choose how to finish this turn.";
        }
        else if (Mode == CombatScreenMode.Done)
        {
            Mode = CombatScreenMode.Commands;
            Selection = 0;
            Status = "Choose a combat action.";
        }
        else if (Mode == CombatScreenMode.ManualTarget)
        {
            ExitManualTarget();
        }
    }

    /// <summary>
    /// cbtacts.pas:1707-1718, 1834-1857: Exit or Escape leaves the cursor
    /// for the Aim menu with Manual highlighted (horizontalChoice 3).
    /// The source then leaves no creature shown (sel.cr is cleared) and
    /// may still offer Target (lines 1838-1840, 1858-1871) when the cell
    /// the cursor was left on was valid: ManualAimCursor's 'valid' comes
    /// back as the menu's 'ground' (line 1830, <see cref="aimCellValid"/>).
    /// For a spell of area type 8-14 or 15 the port keeps that: the aim
    /// is left on the starting cell with no creature, and Target casts at
    /// the cell (lines 1189-1210).
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: 'valid' belongs to the cell the cursor was left on
    /// (Escape on a valid cell, or Exit, shown only on an invalid one),
    /// but Target then confirms the cell the cursor started from
    /// (lines 1713-1714, 1858-1860).
    /// PORT DEFECT: for any other aim the port shows the target the cursor
    /// started from again. In the source, Target would then confirm nil:
    /// a weapon attack on nil (ConfirmAttackTarget, line 1868), or a spell
    /// pick of nil that SelectCombatTargets keeps as a target
    /// (cbtacts.pas:1217-1247).
    /// </remarks>
    private void ExitManualTarget()
    {
        var leftValid = ManualAimValid;
        // Line 1716: ScrollView(savedCx, savedCy, 0, 8).
        pendingViewRecenter = manualStartPosition;
        Mode = manualReturnMode;
        manualAimAllowsGround = false;
        aimCellValid = leftValid;
        if (Mode is CombatScreenMode.CastTarget or
                CombatScreenMode.UseTarget &&
            spellPicks is null &&
            selectedCast is { } selection &&
            KnownSpellDefinitions.Find(selection.Spell) is
                { Area: var area } &&
            area % 16 >= 8)
        {
            clearedAimCell = manualStartPosition;
            Selection = 2;
            Status = "No target.";
            return;
        }
        Selection = Mode is CombatScreenMode.Target or
            CombatScreenMode.CastTarget or
            CombatScreenMode.UseTarget
            ? 2
            : 0;
        Status = "Target selection cancelled.";
    }

    /// <summary>
    /// cbtacts.pas:1831-1836 'M': ManualAimCursor from the aim cell, with
    /// the aim's groundMode: 1 for a spell of area type 8-14 (line 1199),
    /// so a bare cell may be chosen.
    /// </summary>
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
        manualAimAllowsGround =
            Mode is not CombatScreenMode.Target &&
            selectedCast is { } selection &&
            UsesGroundTarget(selection.Spell);
        // cbtacts.pas:1836: the cursor starts on the aim cell (px, py),
        // which is the cleared cell when the aim has no creature.
        manualAimPosition = clearedAimCell ??
            targets[targetSelection].Position;
        manualStartPosition = manualAimPosition;
        clearedAimCell = null;
        Mode = CombatScreenMode.ManualTarget;
        Status = manualAimAllowsGround
            ? "Choose a ground cell. Enter confirms; Esc cancels."
            : "Manual target cursor. Enter confirms; Esc cancels.";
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
                CombatTeamRules.SideOf(member),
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
        // combatst.pas:524-528 InitCreatureCombatData: every creature's
        // statistics are recalculated before combat. Monster records store
        // 0 in their current armor class bytes (397-398), so without this a
        // creature the AI never re-equips keeps a decoded armor class of 60.
        // It runs before the weapons are resolved: with nothing readied the
        // weapon is the recalculated current phase-1 profile
        // (CombatWeaponCatalog.Resolve).
        if (baseItems is not null)
        {
            var recalculation = new EquipmentRecalculationService(baseItems);
            foreach (var combatant in expanded)
            {
                recalculation.Recalculate(combatant.Character);
            }
        }
        // combatst.pas:537-540 InitCreatureCombatData.
        foreach (var combatant in expanded)
        {
            combatant.Character.Identity.SetNpc(
                CombatEntryRules.NpcOnEntry(
                    combatant.Character.Identity.Npc,
                    combatant.Side,
                    combatant.IsPartyMember,
                    hostileMoraleBase));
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
        // DECIDED (user, 2026-12-24, CB-9): DKK's leadership (combat.pas:81, before CombatStart).
        // DECIDED (user, 2026-12-25): it also takes the party's own members off quick fight (DKK cbtacts.pas:2179-2246). CoK's
        // source has no such reset and keeps the setting from one fight to the next.
        var led = KnightLeadership.Use(
            combatants,
            new DiceRoller(random));
        attack = new(random);
        rangedAttack = new(attack);
        flee = new(random);
        move = new(attack);
        coordinator = new(
            attack,
            spells: spellCatalog,
            turnUndead: new CombatTurnUndeadCommand(random),
            ammunition: readiedItems is null
                ? null
                : combatant =>
                    readiedItems.FindDamagingRangedWeapon(
                        combatant.Character),
            baseItems: baseItems,
            weapons: weapons);
        var generated = new CombatArenaState();
        ICombatArenaMap activeArena = generated;
        IReadOnlyList<CombatantState> unplaced = [];
        if (overland)
        {
            generated = new WildernessArenaGenerator(random)
                .Generate(15);
            activeArena = generated;
            unplaced = ChampionsPlacement.PlaceAll(
                generated,
                combatants,
                new PlacementSettings(
                    (GridDirection)(
                        overlandFacing ?? OverlandFacing.North),
                    encounter.Distance));
        }
        else if (mapState is not null)
        {
            var dungeon =
                new GeoDungeonArenaSource(mapState.Map);
            generated = new DungeonArenaGenerator(random)
                .Generate(
                    dungeon,
                    mapState.X,
                    mapState.Y);
            activeArena = generated;
            unplaced = ChampionsPlacement.PlaceAll(
                generated,
                combatants,
                new PlacementSettings(
                    (GridDirection)mapState.Facing,
                    encounter.Distance,
                    Map: dungeon,
                    PartyX: mapState.X,
                    PartyY: mapState.Y));
        }
        RemoveUnplaced(unplaced);
        arena = generated;
        combat = new(
            combatants,
            random,
            roundLimit: 15,
            arenaMap: activeArena,
            partyMovementModifier:
                partyMovementModifier,
            // charhlp.pas FindDamagingRangedWeapon and RecalcAttacksLeft
            // (cbtacts.pas:556-592) read the readied items for the ranged
            // rate of fire and the ammunition cap.
            readiedItemQuery: readiedItems,
            clock: clock)
        {
            ZoneThac0 = zoneThac0,
        };
        combat.WeaponCatalog = weapons;
        // DECIDED (user, 2026-12-25, CS-5; DUEL CODE): duelFlag is never set nonzero in the source (see
        // EclEncounterState.Duel), so combat here is never a duel.
        combat.RecordStartingBodies();
        combat.Start();
        // PORT DEFECT: DKK opens a window with this line and waits for a key (cbtacts.pas:2229-2245); the port prints it on the
        // bottom line until the combat screens are shared (C10).
        if (led is [var (leader, follower), ..])
        {
            combat.RecordEvent(new CombatBottomLineEvent(
                $"{leader.Character.Identity.Name} leads {follower.Character.Identity.Name}."));
        }
        if (automatic)
        {
            Mode = CombatScreenMode.Commands;
        }
        BeginRound();
        ContinueUntilPlayer();
    }

    /// <summary>
    /// combatst.pas:796-803 PlaceAllCreatures: a non-party creature with no
    /// free square is removed from the fight.
    /// </summary>
    private void RemoveUnplaced(IReadOnlyList<CombatantState> unplaced)
    {
        if (unplaced.Count == 0)
        {
            return;
        }
        // Unimplemented: combatst.pas:805-807 keeps an unplaced party
        // member in combat without an arena icon. The port has no off-arena
        // combatant state; the party is placed first, so this needs an
        // arena with fewer free squares than party members.
        if (unplaced.Any(combatant => combatant.IsPartyMember))
        {
            throw new InvalidOperationException(
                "A party member could not be placed in the combat arena.");
        }
        combatants = combatants.Except(unplaced).ToArray();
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
        if (computerTurn is not null)
        {
            // A paced computer turn is still being shown.
            return;
        }
        if (Mode == CombatScreenMode.AgingDeaths)
        {
            // The battle is over; its aging messages wait for keys.
            return;
        }
        while (combat!.IsActive)
        {
            var current = combat.Current;
            if (current is null)
            {
                FinishRound();
                // The battle ended, its aging messages wait for a key, or
                // 'Continue Battle:' waits for the player
                // (combat.pas:395-397).
                if (result is not null ||
                    Mode is CombatScreenMode.AgingDeaths or
                        CombatScreenMode.ContinueBattleConfirmation)
                {
                    return;
                }
                continue;
            }

            if (current.Initiative == 0)
            {
                SkipFinishedTurn(current);
                continue;
            }

            if (current.IsPartyMember &&
                current.Character.Runtime.QuickFight != 0 &&
                !automatic)
            {
                if (BeginComputerTurn(prepare: true))
                {
                    return;
                }
                continue;
            }

            if (current.IsPartyMember && !automatic)
            {
                // combat.pas:200-211 CreatureAction: conditions 7 and 15
                // run before ManualControl, also for a pending spell.
                var preparation = combat.PrepareTurn(current);
                if (!preparation.CanAct)
                {
                    current.EndActions();
                    AddAction(new(
                        combat!.Round,
                        current.Character.Identity.Id,
                        new(CombatAiIntent.Done)));
                    combat.AdvanceTurn();
                    continue;
                }
                // Their messages show now, not with the next action.
                var turnStart = combat.TakeEvents();
                if (turnStart.Count > 0)
                {
                    AddAction(new(
                        combat.Round,
                        current.Character.Identity.Id,
                        new(CombatAiIntent.Done))
                    {
                        LeadingEvents = turnStart,
                    });
                }

                if (current.QueuedSpell is { } queued)
                {
                    // combat.pas:238-242 ManualControl: spellCast resolves
                    // at once through CastSpell(spellId, 0, 1), then
                    // EndActions. CastSpell's miscast comes first
                    // (magic.pas:935-941), then the aim menu.
                    if (coordinator!.ResumeQueuedPlayerSpell(
                            combat,
                            current) is { } miscast)
                    {
                        AddAction(miscast);
                        combat.AdvanceTurn();
                        continue;
                    }
                    selectedCast = new SpellCastSelection(
                        queued,
                        current.QueuedSpellSource ??
                            SpellCastSource.Memorized);
                    resumingQueuedCast = true;
                    if (spellCatalog.TryGet(queued, out var queuedProfile) &&
                        queuedProfile.TargetMode ==
                            CombatSpellTargetMode.FireShield)
                    {
                        // SpellFireShield asks the player (magic.pas:2182);
                        // the cast completes once answered.
                        // PORT DEFECT: the source's highlight is the shared
                        // horizontalChoice, left by whatever menu ran last;
                        // the port starts on Hot.
                        Mode = CombatScreenMode.FireShieldFlame;
                        Selection = 0;
                        Status = "Choose flame type.";
                        return;
                    }
                    if (TargetsCaster(queued))
                    {
                        // cbtacts.pas:1131-1135: an area of 0 takes the
                        // caster with no aim menu.
                        AddAction(coordinator.CompleteQueuedPlayerSpell(
                            combat,
                            current,
                            current));
                        selectedCast = null;
                        resumingQueuedCast = false;
                        combat.AdvanceTurn();
                        continue;
                    }
                    OpenQueuedSpellAim();
                    return;
                }
                Mode = CombatScreenMode.Commands;
                Selection = 0;
                Status = "Choose a combat action.";
                HandWaitingKeyToMenu();
                return;
            }

            if (BeginComputerTurn(prepare: true) || automatic)
            {
                return;
            }
        }
    }

    /// <summary>
    /// combat.pas:199-202 CreatureAction for a creature with no initiative
    /// left: its condition-7 effects fire, and it gets no view, cursor or
    /// panel.
    /// </summary>
    private void SkipFinishedTurn(CombatantState current)
    {
        combat!.PrepareTurn(current);
        var events = combat.TakeEvents();
        if (events.Count > 0)
        {
            AddAction(new(
                combat.Round,
                current.Character.Identity.Id,
                new(CombatAiIntent.Done))
            {
                LeadingEvents = events,
            });
        }
        combat.AdvanceTurn();
    }

    /// <summary>
    /// Shows each pass of a computer turn before the next one runs, so a
    /// key pressed while it is shown reaches CheckKeystroke
    /// (combatai.pas:606-648) at the source's next check. Off, a computer
    /// turn runs to its end at once and reads no keys.
    /// </summary>
    public bool PaceComputerTurns { get; set; }

    /// <summary>
    /// A computer turn has passes left to run
    /// (<see cref="AdvanceComputerTurn"/>).
    /// </summary>
    public bool ComputerTurnWaiting => computerTurn is not null;

    /// <summary>
    /// A key pressed during a computer turn. Only the first one waiting is
    /// read; CheckKeystroke discards the rest when it next runs
    /// (combatai.pas:647). Returns true when the key was buffered, so the
    /// caller can keep the raw key in case the command menu reads it
    /// instead (<see cref="TakeMenuKey"/>).
    /// </summary>
    public bool PressComputerTurnKey(CombatAiKey key)
    {
        if (computerTurn is null ||
            key == CombatAiKey.None ||
            pendingComputerTurnKey != CombatAiKey.None)
        {
            return false;
        }
        pendingComputerTurnKey = key;
        return true;
    }

    /// <summary>
    /// The key still waiting from a computer turn when the command menu
    /// opened, or <see cref="CombatAiKey.None"/>. Only CheckKeystroke
    /// flushes the keyboard buffer (combatai.pas:647), so a key pressed
    /// after a turn's last check stays there and MenuHorizontal
    /// (combat.pas:354) reads it as its first key. The caller replays the
    /// raw key it kept from <see cref="PressComputerTurnKey"/>. Reading
    /// it clears it.
    /// </summary>
    public CombatAiKey TakeMenuKey()
    {
        var key = menuKey;
        menuKey = CombatAiKey.None;
        return key;
    }

    private void HandWaitingKeyToMenu()
    {
        if (pendingComputerTurnKey == CombatAiKey.None)
        {
            return;
        }
        // PORT DEFECT: the port buffers only the first key typed since the
        // last CheckKeystroke; any later keys still in the source's BIOS
        // buffer would also reach the menu, but are dropped here.
        menuKey = pendingComputerTurnKey;
        pendingComputerTurnKey = CombatAiKey.None;
    }

    /// <summary>
    /// Runs the waiting computer turn's next pass; when the turn is over,
    /// play goes on to the next creature.
    /// </summary>
    public void AdvanceComputerTurn()
    {
        if (computerTurn is null || combat is null)
        {
            return;
        }
        if (StepComputerTurn())
        {
            return;
        }
        if (result is null)
        {
            ContinueUntilPlayer();
        }
    }

    private CombatAiKey ReadComputerTurnKey()
    {
        var key = pendingComputerTurnKey;
        pendingComputerTurnKey = CombatAiKey.None;
        return key;
    }

    private CombatEncounterOptions ComputerTurnOptions() =>
        new(
            MaximumRounds: combat!.RoundLimit,
            HostileMoraleBase: hostileMoraleBase,
            // combatai.pas:TurnUndeadAi (lines 119-132): a computer cleric
            // turns undead before it casts.
            AllowTurnUndead: true,
            SurpriseMask: encounter.SurpriseMask,
            MagicEnabled: MagicEnabled,
            AntiMagic: antiMagic,
            // combatai.pas:397-404: a fleeing creature runs against the
            // party's facing (GDVars.mapState.facing).
            PartyFacing: overland
                ? (byte)(overlandFacing ?? OverlandFacing.North)
                : mapState is { } map
                    ? (byte)map.Facing
                    : null,
            ReadKey: PaceComputerTurns ? ReadComputerTurnKey : null,
            DeveloperUnlocked: DeveloperUnlocked);

    /// <summary>
    /// Starts the current creature's computer turn. Returns true while it
    /// waits to be shown (paced); false once it is over and the turn has
    /// advanced.
    /// </summary>
    private bool BeginComputerTurn(bool prepare)
    {
        // A waiting key stays in the buffer until a CheckKeystroke reads
        // it, even across a turn that ends before its first check. One
        // handed to a menu that never read it goes back to the buffer.
        if (menuKey != CombatAiKey.None &&
            pendingComputerTurnKey == CombatAiKey.None)
        {
            pendingComputerTurnKey = menuKey;
        }
        menuKey = CombatAiKey.None;
        ComputerMoveLine = null;
        computerTurn = coordinator!.BeginTurn(
            combat!,
            ComputerTurnOptions(),
            prepare);
        // Paced, even the first pass waits until what is already queued
        // (the previous creature's actions) has been shown.
        return PaceComputerTurns || StepComputerTurn();
    }

    private bool StepComputerTurn()
    {
        var turn = computerTurn!;
        var movementBefore = turn.Creature.Movement;
        while (turn.Next(ComputerTurnOptions()) is { } action)
        {
            MagicEnabled = turn.MagicEnabled;
            if (action.Decision.Intent is
                    CombatAiIntent.Move or CombatAiIntent.Flee)
            {
                // combatai.pas:380-382 AiMoveStep: row 24 in LightGreen
                // with the movement left before the step.
                ComputerMoveLine =
                    $"Move/Attack, Move Left = {movementBefore / 2} ";
            }
            AddAction(action);
            if (PaceComputerTurns)
            {
                return true;
            }
            movementBefore = turn.Creature.Movement;
        }
        MagicEnabled = turn.MagicEnabled;
        computerTurn = null;
        ComputerMoveLine = null;
        combat!.AdvanceTurn();
        return false;
    }

    /// <summary>
    /// The row-24 line a computer creature's movement step prints
    /// (combatai.pas:380-382); CombatAiControl's ClearBottomLine (line 73)
    /// removes it when the next computer turn starts, and the host draws
    /// row 24 cleared (BottomLine.Clear) when there is no line.
    /// </summary>
    public string? ComputerMoveLine { get; private set; }

    private void FinishRound()
    {
        var round = combat!.EndRound();
        rounds.Add(round);
        if (round.Events.Count > 0)
        {
            roundEvents.Add(new(actions.Count, round.Events));
        }
        if (round.DyingPartyMember is { Found: true })
        {
            // combat.pas:388-389: BandageDying(False) finds a dying party
            // member.
            // DECIDED (user, 2026-12-26): DKK's lowercase wording; CoK writes 'Your Teammate is Dying' (combat.pas:389).
            bottomLines.Enqueue("your teammate is dying");
        }
        if (round.ClockAdvance is { HourCarries: > 0 } advance)
        {
            // gametime.pas:174: ValidateClock redraws the clock ornaments
            // each time the hours carry into a new day.
            for (long carry = 0; carry < advance.HourCarries; carry++)
            {
                clockHourCarried?.Invoke();
            }
        }
        // combat.pas:395-397: with the party alone on the field and no demo
        // running, 'Continue Battle:' Y keeps the battle going, even past
        // the round limit.
        if (round.Complete &&
            round.PlayerSurvivors > 0 &&
            round.EnemySurvivors == 0 &&
            !automatic)
        {
            pendingContinueRound = round;
            Mode = CombatScreenMode.ContinueBattleConfirmation;
            // menucore.pas:742-752 YesNoMenu highlights No.
            Selection = YesNoDefault;
            Status = "Continue Battle:";
            return;
        }
        if (round.Complete)
        {
            CompleteCombat(round.Outcome);
            return;
        }

        BeginRound();
    }

    private void CompleteCombat(CombatOutcome roundOutcome)
    {
        // combat.pas:116 (DKK): the aging deaths, a key at a time, before the battle is cleaned up.
        if (!automatic)
        {
            aging = combat!.AgingDeathPages().GetEnumerator();
            agingOutcome = roundOutcome;
            if (NextAgingPage())
            {
                Mode = CombatScreenMode.AgingDeaths;
                Selection = 0;
                return;
            }
        }

        FinishCombat(roundOutcome);
    }

    // The next message that waits for a key. A death is shown by the kill's own events: its message, then the fall (cbtmap.pas:CreatureDowned).
    private bool NextAgingPage()
    {
        while (aging!.MoveNext())
        {
            var events = combat!.TakeEvents();
            if (events.Count > 0)
            {
                roundEvents.Add(new(actions.Count, events));
            }

            if (aging.Current.Kind != AgingPageKind.Death)
            {
                return true;
            }
        }

        return false;
    }

    private void FinishCombat(CombatOutcome roundOutcome)
    {
        var outcome = combat!.EndAndCleanup(roundOutcome);
        result = new(
            outcome,
            actions.ToArray(),
            rounds.ToArray());
        Mode = CombatScreenMode.Complete;
        Selection = 0;
        ActionSelection = Math.Max(0, actions.Count - 1);
        Status = $"Combat outcome: {outcome.Outcome}.";
    }

    /// <summary>
    /// combat.pas:395-397 YesNoMenu('Continue Battle:'): Y clears done and
    /// the next round begins; anything else ends the battle as it stood.
    /// </summary>
    private void ConfirmContinueBattle(bool continueBattle)
    {
        var round = pendingContinueRound ??
            throw new InvalidOperationException(
                "No battle is waiting to continue.");
        pendingContinueRound = null;
        if (!continueBattle)
        {
            CompleteCombat(round.Outcome);
            return;
        }
        Mode = CombatScreenMode.Commands;
        Selection = 0;
        Status = "Choose a combat action.";
        BeginRound();
        ContinueUntilPlayer();
    }

    private void ActivateCommand(int command)
    {
        var option = Options.ElementAtOrDefault(command);
        switch (option)
        {
            case "Move":
                BeginMove();
                return;
            case "View":
                ViewCurrent();
                return;
            case "Aim":
                // combat.pas:256 runs CombatAimMenu with range -1 (255,
                // the weapon's reach) and weaponMode 1. The menu always
                // opens (cbtacts.pas:1807-1809 start at curIdx 1, the
                // nearest target: the aimer itself at distance 0), for which Target is not
                // offered.
                targets = combat!.GetAimTargets(
                    Current!.Character.Identity.Id);
                Mode = CombatScreenMode.Target;
                Selection = 0;
                targetSelection = 0;
                clearedAimCell = null;
                aimCellValid = true;
                Status = AimStatus();
                return;
            case "Use":
                BeginUse();
                return;
            case "Cast":
                BeginCast();
                return;
            case "Turn":
                TurnUndead();
                return;
            case "Yell":
                Yell();
                return;
            case "Done":
                Mode = CombatScreenMode.Done;
                Selection = 0;
                Status = "Choose how to finish this turn.";
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown combat command {option}.");
        }
    }

    private IReadOnlyList<string> CommandOptions()
    {
        var current = Current;
        if (current is null)
        {
            return [];
        }

        var options = new List<string>();
        if (current.Movement > 0)
        {
            options.Add("Move");
        }
        options.Add("View");
        options.Add("Aim");
        if (current.Character.Inventory.Count > 0)
        {
            options.Add("Use");
        }
        if (current.CanCast &&
            new SpellCastSelectionBuilder()
                .Build(current.Character, inCombat: true)
                .Count > 0)
        {
            options.Add("Cast");
        }
        if (CanTurnUndead(current))
        {
            options.Add("Turn");
        }
        if (current.Character.Identity.Race == Race.Kender &&
            combat?.YellTarget is null)
        {
            options.Add("Yell");
        }
        options.Add("Done");
        return options;
    }

    private IReadOnlyList<string> AimOptions()
    {
        var options = new List<string>
        {
            "Next",
            "Prev",
            "Manual",
        };
        if (TargetOffered())
        {
            options.Add("Target");
        }
        options.Add("Center");
        options.Add("Exit");
        return options;
    }

    private void ActivateAimCommand()
    {
        var option = Options.ElementAtOrDefault(Selection);
        switch (option)
        {
            case "Next":
                // cbtacts.pas:1817-1826: N and P step from the kept index
                // and set currentTarget again; ground is True again
                // (lines 1821, 1827).
                clearedAimCell = null;
                aimCellValid = true;
                if (targets.Count > 0)
                {
                    targetSelection =
                        (targetSelection + 1) %
                        targets.Count;
                }
                Status = AimStatus();
                return;
            case "Prev":
                clearedAimCell = null;
                aimCellValid = true;
                if (targets.Count > 0)
                {
                    targetSelection =
                        (targetSelection - 1 +
                         targets.Count) %
                        targets.Count;
                }
                Status = AimStatus();
                return;
            case "Manual":
                BeginManualTarget();
                return;
            case "Target":
                if (clearedAimCell is { } cell)
                {
                    // cbtacts.pas:1858-1871: Target with currentTarget nil
                    // confirms the cell with no creature; SelectSpellTarget
                    // stores nil in combatAddr^.target (line 1073) and
                    // SelectCombatTargets takes the area type 15 fallback
                    // (lines 1189-1197), a target list at the cell.
                    clearedAimCell = null;
                    manualAimPosition = cell;
                    CastGroundTarget();
                    return;
                }
                if (!TargetOffered())
                {
                    return;
                }
                var target = targets[targetSelection];
                if (Mode == CombatScreenMode.Target &&
                    target.Side == Current!.Side)
                {
                    pendingAllyTarget =
                        target.Character.Identity.Id;
                    pendingAllyReturnMode = Mode;
                    Mode =
                        CombatScreenMode.AllyAttackConfirmation;
                    Selection = YesNoDefault;
                    Status =
                        $"Attack ally {target.Character.Identity.Name}?";
                    return;
                }
                if (Mode == CombatScreenMode.Target)
                {
                    AttackTarget(target);
                }
                else
                {
                    CastTarget(target);
                }
                return;
            case "Center":
                // cbtacts.pas:1874-1879: ScrollView(px, py, 0, 8).
                pendingViewRecenter = AimCell;
                Status = AimStatus("Centered on");
                return;
            case "Exit":
                // Lines 1880-1884: ScrollView(px, py, 0, 8).
                pendingViewRecenter = AimCell;
                clearedAimCell = null;
                if (CancelSpellPicks())
                {
                    return;
                }
                if (resumingQueuedCast &&
                    Mode is CombatScreenMode.CastTarget or
                        CombatScreenMode.UseTarget)
                {
                    AskAbortQueuedSpell();
                    return;
                }
                // PORT DEFECT: for a spell with no cast delay the source
                // is already in CastSpell here (cbtacts.pas:1285-1287), so
                // a failed pick also asks 'Abort Spell? ' (magic.pas:
                // 982-988); the port returns to the command menu and keeps
                // the spell.
                Mode = CombatScreenMode.Commands;
                Selection = 0;
                Status = "Choose a combat action.";
                HandWaitingKeyToMenu();
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown Aim command {option}.");
        }
    }

    private string AimStatus(string prefix = "Aim") =>
        FocusedCombatant is { } focused
            ? $"{prefix} {focused.Character.Identity.Name}."
            : "No target.";

    /// <summary>
    /// cbtacts.pas:1508-1527 AimTargetMenu: Target is offered when the
    /// distance, walked with terrain ignored from the aimer's upper-left
    /// cell to the aim cell (px, py), halved, is within the aim range and
    /// the menu's 'ground' flag is set (<see cref="aimCellValid"/>). A
    /// spell target (weaponMode 0) needs nothing more, its range being
    /// CalcSpellRange (SelectSpellTarget, line 1071); a weapon target
    /// must not be the aimer, and with a ranged weapon (range above 1)
    /// the aimer needs something to shoot (FindDamagingRangedWeapon) and,
    /// unless the weapon is thrown, no enemy adjacent (CountTargets).
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: AimTargetMenu never reads its attackGate, so
    /// Dimension Door (83, creatureOk 0, line 1070) is offered Target on
    /// a creature's cell from the list, which ManualAimCursor refuses
    /// (lines 1662-1664).
    /// </remarks>
    private bool TargetOffered()
    {
        if (targets.ElementAtOrDefault(targetSelection) is not
            { } target)
        {
            return false;
        }
        if (!aimCellValid)
        {
            return false;
        }
        var aimCell = clearedAimCell ?? target.Position;
        if (Mode != CombatScreenMode.Target)
        {
            return AimDistance(aimCell) <= SpellAimRange();
        }
        return AimDistance(aimCell) <=
                AimRange(Current!) &&
            WeaponAimAllows(target);
    }

    /// <summary>
    /// cbtacts.pas:1071 SelectSpellTarget: the player's spell aim reaches
    /// ShortInt(CalcSpellRange(spellId)), which CombatAimMenu
    /// (lines 1799-1806) treats as the weapon aim's range: 255 becomes
    /// the readied weapon's range, and 0 or 255 becomes 1.
    /// </summary>
    private int SpellAimRange()
    {
        if (selectedCast is not { } selection ||
            Current is not { } current)
        {
            return 0;
        }
        var definition =
            KnownSpellDefinitions.Find(selection.Spell);
        var range = definition is null
            ? spellCatalog.TryGet(
                    selection.Spell,
                    out var profile)
                ? unchecked((byte)profile.Range)
                : (byte)0
            : MagicSpellRules.CalculateSpellRange(
                current.Character,
                definition,
                castByItem:
                    selection.Source.Kind ==
                    SpellCastSourceKind.Item,
                moon: combat?.RobeMoon);
        return AimRange(current, range);
    }

    /// <summary>
    /// The weapon conditions shared by AimTargetMenu
    /// (cbtacts.pas:1519-1526) and ManualAimCursor (lines 1665-1670).
    /// </summary>
    private bool WeaponAimAllows(CombatantState target)
    {
        var current = Current!;
        if (ReferenceEquals(target, current))
        {
            return false;
        }
        if (!HasRangedWeapon(current))
        {
            return true;
        }
        return CanDamageAtRange(current) &&
            (combat!.GetAdjacentEnemyTargets(
                    current.Character.Identity.Id)
                .Count == 0 ||
             HasThrowableWeapon(current));
    }

    /// <summary>
    /// cbtacts.pas:1508-1514: WalkLine from the aimer's upper-left cell
    /// with the arena's distance mode forced to ignore terrain, starting
    /// from dist 255, then dist shr 1.
    /// SOURCE DEFECT: the walk ends at the target's upper-left cell, so
    /// an aimer beside the far side of a large icon is two or more cells
    /// away and is not offered Target with a melee weapon.
    /// </summary>
    private int AimDistance(CombatPosition destination) =>
        combat!.WalkLine(
                Current!.Character.Identity.Id,
                destination,
                255,
                ignoreTerrain: true)
            .DoubledDistance >> 1;

    /// <summary>
    /// cbtacts.pas:1799-1806: range 255 (the weapon aim's -1) becomes the
    /// readied weapon's range, and 0 or 255 becomes 1.
    /// </summary>
    // DECIDED (user, 2026-12-24, CB-11): the table's range, as in DKK (cbtacts.pas:1748); CoK takes 1 off.
    private static int AimRange(
        CombatantState aimer,
        byte range = byte.MaxValue)
    {
        if (range == byte.MaxValue)
        {
            range = aimer.PrimaryWeapon?.Range ?? 0;
        }
        return range is 0 or 255 ? 1 : range;
    }

    /// <summary>
    /// The "Range = n" line AimTargetMenu (cbtacts.pas:1515-1516) and
    /// ManualAimCursor (lines 1638-1643) draw on row 23 in light green
    /// for a weapon aim; ManualAimCursor clears it when the line to the
    /// cursor is blocked.
    /// </summary>
    public string? AimRangeLine
    {
        get
        {
            if (combat is null || Current is null)
            {
                return null;
            }
            if (Mode == CombatScreenMode.Target &&
                FocusedCombatant is { } focused)
            {
                return $"Range = {AimDistance(focused.Position)}";
            }
            if (Mode == CombatScreenMode.ManualTarget &&
                manualReturnMode == CombatScreenMode.Target)
            {
                var line = ManualWeaponLine();
                return line.Reached
                    ? $"Range = {line.DoubledDistance / 2}"
                    : null;
            }
            return null;
        }
    }

    private GridLineResult ManualWeaponLine() =>
        combat!.WalkLine(
            Current!.Character.Identity.Id,
            manualAimPosition,
            255);

    private IReadOnlyList<string> SpeedOptions()
    {
        var options = new List<string>();
        if (GameDelay < 9)
        {
            options.Add("Slower");
        }
        if (GameDelay > 0)
        {
            options.Add("Faster");
        }
        options.Add("Exit");
        return options;
    }

    private void ActivateSpeedCommand(int command)
    {
        var option = Options.ElementAtOrDefault(command);
        switch (option)
        {
            case "Slower":
                GameDelay = checked((byte)(GameDelay + 1));
                Status = $"GAME SPEED ({GameDelay})";
                break;
            case "Faster":
                GameDelay = checked((byte)(GameDelay - 1));
                Status = $"GAME SPEED ({GameDelay})";
                break;
            case "Exit":
                Mode = CombatScreenMode.Done;
                Selection = 0;
                Status = "Choose how to finish this turn.";
                break;
            default:
                throw new InvalidOperationException(
                    $"Unknown Speed command {option}.");
        }
    }

    private IReadOnlyList<string> DoneOptions()
    {
        var current = Current;
        if (current is null)
        {
            return [];
        }

        var options = new List<string>();
        if (CombatActionPolicy.CanGuard(current) ||
            current.Panicked)
        {
            options.Add("Guard");
        }
        options.Add("Delay");
        options.Add("Quit");
        if (BandageDyingService.Process(
                combatants,
                applyBandage: false).Found)
        {
            options.Add("Bandage");
        }
        options.Add("Auto");
        options.Add("Speed");
        options.Add("Exit");
        return options;
    }

    private void ActivateDoneCommand(int command)
    {
        var option = Options.ElementAtOrDefault(command);
        switch (option)
        {
            case "Guard":
                GuardCurrent();
                return;
            case "Delay":
                combat!.DelayCurrentTurn();
                ContinueUntilPlayer();
                return;
            case "Quit":
                EndPlayerTurn();
                return;
            case "Bandage":
                BandageDyingService.Process(
                    combatants,
                    applyBandage: true);
                EndPlayerTurn();
                return;
            case "Auto":
                combat!.TurnOnAuto(
                    Current!.Character.Identity.Id);
                // combat.pas:569-571: ClearBottomLine, FlushKeys,
                // Delay(200), then CombatAiControl. The host draws row 24
                // cleared (BottomLine.Clear) while the hold is presented.
                HoldBeforeNextAction(CombatTiming.AutoControlSeconds);
                // CombatAiControl directly: CreatureAction's preparation
                // (combat.pas:196-212) has already run for this turn.
                Mode = CombatScreenMode.Commands;
                Selection = 0;
                if (!BeginComputerTurn(prepare: false))
                {
                    ContinueUntilPlayer();
                }
                return;
            case "Speed":
                Mode = CombatScreenMode.Speed;
                Selection = 0;
                Status = $"GAME SPEED ({GameDelay})";
                return;
            case "Exit":
                Mode = CombatScreenMode.Commands;
                Selection = 0;
                Status = "Choose a combat action.";
                HandWaitingKeyToMenu();
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown Done command {option}.");
        }
    }

    private void ViewCurrent()
    {
        var character = Current!.Character;
        CharacterView = new(
            party,
            character,
            baseItems,
            inCombat: true,
            itemUseAllowed: Current.CanUseItem,
            antiMagic: antiMagic);
        Mode = CombatScreenMode.View;
        Selection = 0;
        Status = $"Viewing {character.Identity.Name}.";
    }

    /// <summary>
    /// combat.pas:251-255: after ViewCharMenu the attacks left are
    /// recalculated (CbtActs.RecalcAttacksLeft), since readying a weapon
    /// can change them, and the combat interface is redrawn.
    /// </summary>
    private void EndView()
    {
        CharacterView = null;
        Mode = CombatScreenMode.Commands;
        Selection = 0;
        RefreshPrimaryAttackBudget();
        Status = "Choose a combat action.";
    }

    private void TurnUndead()
    {
        var current = Current!;
        var result = new CombatTurnUndeadCommand(random)
            .Execute(combat!, current);
        AddAction(new(
            combat!.Round,
            current.Character.Identity.Id,
            new(CombatAiIntent.TurnUndead),
            TurnUndead: result));
        Status =
            $"{current.Character.Identity.Name} turns undead.";
        EndPlayerTurn();
    }

    private bool CanTurnUndead(CombatantState current)
    {
        var undeadCount =
            combatants.Count(candidate =>
                candidate.Side != current.Side &&
                candidate.IsInPlay &&
                candidate.UndeadLevel > 0);
        return CombatTurnUndeadCommand.IsOffered(current, undeadCount);
    }

    private void Yell()
    {
        var current = Current!;
        // The "wants to kill" messages are session events, taken into the
        // action's trailing events by AddAction.
        var result = new CombatYellCommand(
            new SavingThrowService(random, combat?.RobeMoon))
            .Execute(combat!, current);
        AddAction(new(
            combat!.Round,
            current.Character.Identity.Id,
            new(CombatAiIntent.Yell),
            Taunted: result.Taunted));
        Status = result.Messages.Count > 0
            ? string.Join(" ", result.Messages)
            : $"{current.Character.Identity.Name} yells.";
        EndPlayerTurn();
    }

    private void AttackTarget(
        CombatantState target,
        bool allowSameSide = false)
    {
        var current = Current!;
        CombatAttackResult outcome;
        var distance = combat!.Distance(current, target);
        var usedRangedAttack = current.PrimaryWeapon is
            { Ranged: true } rangedWeapon &&
            (distance > 1 || !rangedWeapon.Throwable);
        // combat.pas:513-516 MeleeAttack and cbtacts.pas:1562-1564
        // ConfirmAttackTarget try SweepAttack first, also after an attack
        // on an ally is confirmed; CheckAttackAlly may have turned that
        // ally hostile. An ally still on the attacker's side is not among
        // the adjacent enemies, so it is not swept (see the SOURCE DEFECT
        // in CombatSweepRules). ConfirmAttackTarget tries it whatever is
        // readied, a launcher that cannot be thrown included, and with no
        // weapon at all; SweepAttack itself exits unless the target is at
        // distance 1 (cbtacts.pas:621-622).
        if (distance == 1 &&
            target.Side != current.Side)
        {
            var sweep = attack!.ExecuteSweep(
                combat!,
                current,
                target);
            if (sweep is not null)
            {
                AddAction(new(
                    combat!.Round,
                    current.Character.Identity.Id,
                    new(
                        CombatAiIntent.MeleeAttack,
                        target.Character.Identity.Id),
                    Sweep: sweep));
                Mode = CombatScreenMode.Commands;
                Selection = 0;
                Status =
                    $"{current.Character.Identity.Name} sweeps";
                if (current.Initiative == 0)
                {
                    FinishPlayerActions();
                }
                return;
            }
        }
        if (usedRangedAttack)
        {
            var ranged = rangedAttack!.Execute(
                combat!,
                current,
                target,
                readiedItems?.FindDamagingRangedWeapon(
                    current.Character),
                allowSameSide);
            outcome = ranged.Attack;
            // cbtacts.pas:946-948: the thrown weapon or the last arrow is
            // gone; RecalcStats leaves nothing readied.
            if (ranged.ItemRemoved && weapons is not null)
            {
                combat!.ConfigurePrimaryWeapon(
                    current.Character.Identity.Id,
                    weapons);
            }
        }
        else
        {
            outcome = attack!.ExecuteEquipped(
                combat!,
                current,
                target,
                allowSameSide);
        }
        AddAction(new(
            combat!.Round,
            current.Character.Identity.Id,
            new(
                usedRangedAttack
                    ? CombatAiIntent.RangedAttack
                    : CombatAiIntent.MeleeAttack,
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

    private bool HasRangedWeapon(CombatantState combatant) =>
        readiedItems?.HasRangedWeapon(combatant.Character) ??
            combatant.PrimaryWeapon is { Range: > 1 };

    private bool HasThrowableWeapon(CombatantState combatant) =>
        readiedItems?.HasThrowableWeapon(combatant.Character) ??
            combatant.PrimaryWeapon is { Range: > 1, Throwable: true };

    private bool CanDamageAtRange(CombatantState combatant) =>
        readiedItems?.CanDamageAtRange(combatant.Character) ??
            combatant.PrimaryWeapon is { ConsumesAmmunition: false };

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
        var index = targets.ToList().IndexOf(target);
        if (index >= 0)
        {
            targetSelection = index;
        }
        Mode = returnMode;
        if (returnMode == CombatScreenMode.Target)
        {
            if (target.Side == Current!.Side)
            {
                pendingAllyTarget =
                    target.Character.Identity.Id;
                pendingAllyReturnMode = returnMode;
                Mode =
                    CombatScreenMode.AllyAttackConfirmation;
                Selection = YesNoDefault;
                Status =
                    $"Attack ally {target.Character.Identity.Name}?";
                return;
            }
            AttackTarget(target);
            return;
        }
        CastTarget(target);
    }

    /// <summary>
    /// MoveMenu's MenuHorizontal reinterprets the digits 1 to 9
    /// (menucore.pas:412-421) through digitScanCodes (gdconsts.pas:565-567):
    /// 1 End, 2 Down, 3 PgDn, 4 Left, 5 a space (no step), 6 Right, 7 Home,
    /// 8 Up, 9 PgUp, so the number pad and the digit row both move.
    /// Returns false for a key that is not a step.
    /// </summary>
    public bool MoveByDigit(char digit)
    {
        (int X, int Y)? step = digit switch
        {
            '1' => (-1, 1),
            '2' => (0, 1),
            '3' => (1, 1),
            '4' => (-1, 0),
            '6' => (1, 0),
            '7' => (-1, -1),
            '8' => (0, -1),
            '9' => (1, -1),
            _ => null,
        };
        if (step is not { } delta)
        {
            return false;
        }
        if (Mode == CombatScreenMode.ManualTarget)
        {
            // cbtacts.pas:1678 passes reinterpret True, and lines
            // 1694-1701 step the cursor on the same keys.
            MoveManualTarget(delta.X, delta.Y);
            return true;
        }
        if (Mode != CombatScreenMode.Move)
        {
            return false;
        }
        MoveCurrent(delta.X, delta.Y);
        return true;
    }

    public void MoveCurrent(int deltaX, int deltaY)
    {
        if (Mode != CombatScreenMode.Move)
        {
            return;
        }
        var current = Current!;
        // combat.pas:465-468: the creature turns to face the step, then
        // ProbeDirection checks its whole footprint shifted one cell.
        current.Facing = Facing(deltaX, deltaY);
        var direction = (int)current.Facing;
        var probe = combat!.ProbeDirection(current, direction);
        if (probe.Occupant is { } adjacent)
        {
            // Lines 469-470: a creature in the way is attacked.
            if (HasRangedWeapon(current) && !HasThrowableWeapon(current))
            {
                // Lines 510-511 MeleeAttack: refused before the ally
                // check, and the move goes on.
                bottomLines.Enqueue("Not with that weapon");
                Status = "Not with that weapon";
            }
            else if (adjacent.Side != current.Side)
            {
                AttackTarget(adjacent);
            }
            else
            {
                pendingAllyTarget =
                    adjacent.Character.Identity.Id;
                pendingAllyReturnMode =
                    CombatScreenMode.Move;
                Mode =
                    CombatScreenMode.AllyAttackConfirmation;
                Selection = YesNoDefault;
                Status = $"Attack ally {adjacent.Character.Identity.Name}?";
            }
            return;
        }
        if (probe.LeavesArena)
        {
            // Lines 471-475: a step off the arena (terrain 0) asks to flee.
            Mode = CombatScreenMode.FleeConfirmation;
            Selection = YesNoDefault;
            Status = "Flee?";
            return;
        }
        var destination = new CombatPosition(
            current.Position.X + deltaX,
            current.Position.Y + deltaY);
        // Lines 477-482: a step costs the terrain's movement cost times 2,
        // or 3 diagonally, and one costing more than the movement left (or
        // impassable terrain) is refused.
        var cost = probe.MovementCost is { } terrainCost
            ? terrainCost * ((direction & 1) == 0 ? 2 : 3)
            : (int?)null;
        if (cost is null || cost > current.Movement)
        {
            bottomLines.Enqueue("can't go there");
            Status = "can't go there";
            return;
        }
        var outcome = move!.Execute(
            combat!,
            current.Character.Identity.Id,
            destination);
        AddAction(new(
            combat!.Round,
            current.Character.Identity.Id,
            new(CombatAiIntent.Move),
            Movement: outcome));
        Selection = 0;
        Status = outcome.Moved
            ? $"MOVE LEFT {current.Movement / 2}"
            : "That direction is blocked.";
        // combat.pas:486-491: the move menu stays up (a creature with no
        // movement left can still attack by bumping) until Done, Enter or
        // Escape; only leaving play or becoming helpless ends it.
        if (!current.IsInPlay ||
            CombatActionPolicy.IsHelpless(current))
        {
            moveUndo = null;
            Mode = CombatScreenMode.Commands;
            Selection = 0;
            current.Movement = 0;
            FinishPlayerActions();
        }
    }

    private void BeginMove()
    {
        var current = Current!;
        moveUndo = new(
            current.Character.Identity.Id,
            current.Position,
            current.Facing,
            current.Movement,
            actions.Count);
        Mode = CombatScreenMode.Move;
        Selection = 0;
        Status = $"MOVE/ATTACK  MOVE LEFT {current.Movement / 2}";
    }

    private void FinishMove() => FinishMove("Choose a combat action.");

    // combat.pas:498-499: Escape, Enter and Done all leave MoveMenu through
    // the same tail, which drops movement below 2 half-steps.
    private void FinishMove(string status)
    {
        var current = Current!;
        if (current.Movement < 2)
        {
            current.Movement = 0;
        }
        moveUndo = null;
        Mode = CombatScreenMode.Commands;
        Selection = 0;
        Status = status;
        if (current.Movement == 0 && current.Initiative == 0)
        {
            FinishPlayerActions();
        }
    }

    /// <summary>
    /// combat.pas:425-434 UndoMove: restores the movement, puts the creature
    /// back at the cell where the move began through IsValidCreatureLoc
    /// (moving False), and restores the facing. MoveMenu then leaves
    /// through its common tail (lines 498-499). When the start cell is no
    /// longer valid, done is set (line 429) and ManualControl ends the
    /// creature's turn (combat.pas:245-250).
    /// </summary>
    /// <remarks>
    /// UpdateCombatMapTile and ScrollView (lines 428 and 430-431) only
    /// redraw. Removing the recorded movement actions is port bookkeeping
    /// for the action log; opportunity attacks and terrain effects taken
    /// during the move stay, as in the source.
    /// </remarks>
    private void UndoMove()
    {
        var snapshot = moveUndo;
        var current = Current;
        if (snapshot is null ||
            current is null ||
            current.Character.Identity.Id != snapshot.Value.Actor)
        {
            moveUndo = null;
            Mode = CombatScreenMode.Commands;
            Selection = 0;
            Status = "Choose a combat action.";
            return;
        }
        current.Movement = snapshot.Value.Movement;
        var restored = combat!.TryRestoreToArena(
            current,
            snapshot.Value.Position,
            moving: false);
        current.Facing = snapshot.Value.Facing;
        while (actions.Count > snapshot.Value.ActionCount)
        {
            actions.RemoveAt(actions.Count - 1);
        }
        if (restored)
        {
            FinishMove("Movement undone.");
            return;
        }
        // Line 429: done := not IsValidCreatureLoc. The creature stays at
        // the start cell (cbtmap.pas:590-591 already wrote it) and its turn
        // ends with the movement it had.
        // PORT DEFECT: cbtmap.pas:594 zeroes the icon size, so after the
        // next BuildArenaArrays the source grid no longer holds the
        // creature although it stays in play; the port's grid takes
        // membership from in-play state and keeps it on its start cells
        // (see CombatSession.TryRestoreToArena).
        if (current.Movement < 2)
        {
            current.Movement = 0;
        }
        moveUndo = null;
        Mode = CombatScreenMode.Commands;
        Selection = 0;
        Status = "Movement undone.";
        FinishPlayerActions();
    }

    private static GridDirection Facing(
        int deltaX,
        int deltaY) =>
        (deltaX, deltaY) switch
        {
            (0, -1) => GridDirection.North,
            (1, -1) => GridDirection.NorthEast,
            (1, 0) => GridDirection.East,
            (1, 1) => GridDirection.SouthEast,
            (0, 1) => GridDirection.South,
            (-1, 1) => GridDirection.SouthWest,
            (-1, 0) => GridDirection.West,
            _ => GridDirection.NorthWest,
        };

    private void GuardCurrent()
    {
        var current = Current!;
        if (!current.TryGuard())
        {
            Status = "Guard is unavailable.";
            return;
        }
        AddAction(new(
            combat!.Round,
            current.Character.Identity.Id,
            new(CombatAiIntent.Guard)));
        Status = $"{current.Character.Identity.Name} guards.";
        FinishPlayerActions();
    }

    /// <summary>
    /// cbtacts.pas:CastSpellCombat line 1270 calls
    /// viewchar.pas:SpellMenu(0, 1): magic.pas:GenerateSpellList(0)
    /// (lines 731-735) lists every memorized, not pending spell the class
    /// can cast, combat-only or not, merging repeats into "(n)" and
    /// keeping levels in order (AddSpellToList, lines 594-671). Scrolls
    /// are not listed; they are read through View, Items, Use.
    /// SpellSelection(1) (magic.pas:489-546) runs MenuVertical over rows
    /// 5-22 with 'Choose Spell: ' and 'Cast' plus Next, Prev and Exit.
    /// </summary>
    private void BeginCast()
    {
        var current = Current!;
        var rows = new SpellMenuListBuilder()
            .Build(
                current.Character,
                SpellMenuMode.Memorized,
                inCombat: true)
            .Rows ?? [];
        if (!rows.Any(row => !row.IsHeader))
        {
            Status = "No spells are available to cast.";
            return;
        }
        castMenuScroll = null;
        itemUseView = null;
        OpenCastMenu(rows);
        Mode = CombatScreenMode.CastSpell;
        Selection = 0;
        Status = string.Empty;
    }

    /// <summary>
    /// SpellSelection lines 525-528: idx -1 becomes 0 with a redraw;
    /// MenuVertical's start (LabeledVerticalMenu) keeps the source's
    /// highlight placement.
    /// </summary>
    private void OpenCastMenu(IReadOnlyList<SpellMenuRow> rows)
    {
        castMenuEntries = rows
            .Where(row => !row.IsHeader)
            .Select(row => row.Entry!)
            .ToArray();
        castMenu = new LabeledVerticalMenu(
            rows.Select(CastMenuMember).ToArray(),
            CastMenuRows,
            commands: "Cast");
        castCommands = new HorizontalMenuSession(castMenu.CommandText);
    }

    private void CloseCastMenu()
    {
        castMenu = null;
        castCommands = null;
        castMenuEntries = [];
        castMenuScroll = null;
        itemUseView = null;
    }

    /// <summary>magic.pas:SpellSelection line 523: rows 5 to 22.</summary>
    public const int CastMenuRows = 18;

    /// <summary>
    /// magic.pas:AddSpellToList lines 654-661: two spaces, the name, and
    /// " (n)" for a repeat; level labels from GenerateSpellList.
    /// </summary>
    private static LabeledVerticalMenuMember CastMenuMember(
        SpellMenuRow row)
    {
        if (row.IsHeader)
        {
            return new(row.LevelName, IsLabel: true);
        }
        // AddScrollSpellLine lines 582-585: ' *' marks a scroll spell
        // being scribed (bit 7).
        var text = (row.Entry!.Pending ? " *" : "  ") +
            (KnownSpellNames.Get(row.Entry.Spell) ?? string.Empty);
        if (row.Count > 1)
        {
            text += $" ({row.Count})";
        }
        return new(text, IsLabel: false);
    }

    /// <summary>
    /// magic.pas:SpellSelection lines 530-543: N and P turn the page and
    /// the menu runs again; E (or Escape) returns 0; C or Enter on Cast
    /// returns the spell under the highlight, counting only non-label
    /// members before it (lines 534-539).
    /// </summary>
    private void RunCastCommand(char hotkey)
    {
        var menu = castMenu!;
        switch (hotkey)
        {
            case 'N':
                menu.MovePage(down: true);
                break;
            case 'P':
                menu.MovePage(down: false);
                break;
            case 'E':
                if (Mode == CombatScreenMode.UseItem)
                {
                    ReturnToItemUseView();
                    return;
                }
                // CastSpellCombat with spell 0 redraws the combat screen
                // (lines 1276-1282) and casts nothing.
                EndCastSpellMenu();
                return;
            case 'C':
                if (Mode == CombatScreenMode.UseItem)
                {
                    SelectScrollSpell();
                    return;
                }
                SelectCastSpell();
                return;
        }
        // MenuVertical rebuilds the command row each pass, keeping the
        // highlighted option unless it no longer exists.
        var choice = castCommands!.Selection;
        castCommands = new HorizontalMenuSession(menu.CommandText);
        if (choice < castCommands.Options.Count)
        {
            castCommands.Select(choice);
        }
    }

    /// <summary>
    /// The scroll spell under the highlight goes to CastSpell with the
    /// scroll as its source (viewchar.pas:796-813). The list is kept: a
    /// ground aim's Exit returns to it. UseItem never reads combatOk, so a
    /// camp-only spell is cast too (see <see cref="EndCampOnlyItemCast"/>).
    /// </summary>
    private void SelectScrollSpell()
    {
        var menu = castMenu!;
        var spellIndex = menu.Members
            .Take(menu.Selection)
            .Count(member => !member.IsLabel);
        var entry = castMenuEntries[spellIndex];
        spellPicks = null;
        selectedCast = new SpellCastSelection(
            entry.Spell,
            SpellCastSource.FromItem(castMenuScroll!));
        // Every scroll spell goes to targeting, camp-only (combatOk 0) or
        // not. A spell the port has no combat profile for is refused by
        // the cast, and the refusal reaches the bottom line through
        // ReportFailedCast.
        BeginItemSpellTargeting();
    }

    private void SelectCastSpell()
    {
        var menu = castMenu!;
        var spellIndex = menu.Members
            .Take(menu.Selection)
            .Count(member => !member.IsLabel);
        // The menu is kept: a ground aim's Exit returns to this list
        // (ExitManualTarget).
        var entry = castMenuEntries[spellIndex];
        spellPicks = null;
        selectedCast = new SpellCastSelection(
            entry.Spell,
            SpellCastSource.Memorized);
        if (KnownSpellDefinitions.Find(selectedCast.Spell)
            is { CombatOk: 0 })
        {
            // cbtacts.pas:1271-1275: a spell with combatOk 0 prints
            // 'Camp Only Spell' on the bottom line and casts nothing.
            bottomLines.Enqueue("Camp Only Spell");
            EndCastSpellMenu();
            return;
        }
        if (coordinator!.IsSpellDelayed(selectedCast.Spell))
        {
            BeginDelayedCast();
            return;
        }
        if (TargetsCaster(selectedCast.Spell))
        {
            CastTarget(Current!);
            return;
        }
        OpenSpellAim(CombatScreenMode.CastTarget);
    }

    /// <summary>
    /// combat.pas:257-262: Use runs viewchar.pas:UseItemMenu for the
    /// current character, offering Use while the round's itemUseAllowed is
    /// set (lines 485-489); leaving it recalculates the attacks left.
    /// SOURCE DEFECT: line 258 sets horizontalChoice to 2 (Use), but
    /// MenuVertical resets it to 1 (menucore.pas:649), so the item menu
    /// opens with Ready highlighted, not Use.
    /// </summary>
    private void BeginUse()
    {
        var current = Current!;
        CharacterView = new(
            party,
            current.Character,
            baseItems,
            inCombat: true,
            itemUseAllowed: current.CanUseItem,
            itemMenuOnly: true,
            antiMagic: antiMagic);
        Mode = CombatScreenMode.View;
        Selection = 0;
        Status = $"{current.Character.Identity.Name}'s items.";
    }

    /// <summary>
    /// The combat-allowed spells the character's scrolls and readied
    /// effect items can cast.
    /// </summary>
    private IReadOnlyList<SpellCastSelection> ItemUseEntries(
        Character character)
    {
        var selections = new SpellCastSelectionBuilder()
            .Build(character, inCombat: true)
            .Where(entry =>
                entry.Source.Kind ==
                    SpellCastSourceKind.Item);
        if (baseItems is not null)
        {
            selections = selections.Concat(
                character.Inventory
                    .Where(item =>
                        item.Equipped &&
                        item.Variant is StandardItemData)
                    .Select(item =>
                        (Item: item,
                         Data: (StandardItemData)item.Variant))
                    .Where(entry =>
                        entry.Data.Special < 0x80 &&
                        entry.Data.Effect > 0)
                    .Select(entry =>
                    {
                        // viewchar.pas:772 UseItem casts effect and $7F.
                        return new SpellCastSelection(
                            SpellId.FromChampions(checked((byte)(entry.Data.Effect & 0x7F))),
                            SpellCastSource.FromItem(entry.Item));
                    }));
        }
        // viewchar.pas:771-773 and 805 UseItem casts an effect item's spell
        // (effect and $7F) without reading combatOk, so a camp-only spell
        // is offered too (see EndCampOnlyItemCast); only a spell the port
        // has no profile for is refused.
        return selections
            .Where(entry =>
                IsCombatLegal(entry.Spell) ||
                IsCampOnly(entry.Spell) &&
                spellCatalog.TryGet(entry.Spell, out _))
            .ToArray();
    }

    /// <summary>
    /// Whether an item or scroll spell may be used in combat. spellTbl's
    /// combatOk decides it (0 is camp-only; cbtacts.pas:1271-1275 applies
    /// the same test to memorized casts), and a profile marked
    /// CombatAllowed false is refused too. A combat-legal spell the port
    /// has no combat profile for is still offered: its cast is refused
    /// and the reason reaches the bottom line (ReportFailedCast). A spell
    /// with no spellTbl entry is offered only when it has a profile.
    /// </summary>
    private bool IsCombatLegal(SpellId spell)
    {
        var hasProfile = spellCatalog.TryGet(spell, out var profile);
        if (hasProfile && !profile.CombatAllowed)
        {
            return false;
        }
        return KnownSpellDefinitions.Find(spell) is { } definition
            ? definition.CombatOk != 0
            : hasProfile;
    }

    /// <summary>
    /// View, Items, Use (viewchar.pas:UseItem, lines 760-817): a scroll
    /// lists its spells (SpellMenu 2); another item casts its own spell
    /// at once. The sheet closes for the combat targeting.
    /// </summary>
    private void BeginViewItemUse(
        CharacterViewSession view,
        Item item)
    {
        if (ScrollCastingRules.IsReadable(item))
        {
            BeginScrollSpellMenu(view, item);
            return;
        }
        var entries = ItemUseEntries(Current!.Character)
            .Where(entry =>
                ReferenceEquals(entry.Source.Item, item))
            .ToArray();
        if (entries.Length == 0)
        {
            view.CompleteItemUse(
                "That item cannot be used now.");
            return;
        }
        CharacterView = null;
        // A miscast camp-only cast returns to this item menu
        // (ReturnToItemUseView), as UseItemMenu shows it again.
        itemUseView = view;
        castEntries = entries;
        Selection = 0;
        SelectUseItem();
    }

    /// <summary>
    /// viewchar.pas:UseItem lines 766-768 for a readable scroll:
    /// SpellMenu(2, 1) "Spells on Scroll" over
    /// magic.pas:AddScrollSpells (lines 677-698): identified scrolls only
    /// (Read Magic or a cleric reading a slot-12 scroll identifies it),
    /// each non-empty slot in order through AddScrollSpellLine (lines
    /// 552-592): a level label whenever the level changes, ' *' for a
    /// spell marked for scribing, no merged counts. SpellSelection(1)
    /// runs it with 'Choose Spell: ' and 'Cast'. No spell leaves done
    /// False (lines 773-775), so the item menu shows again.
    /// </summary>
    private void BeginScrollSpellMenu(
        CharacterViewSession view,
        Item item)
    {
        var rows = new SpellMenuListBuilder(baseItems: baseItems)
            .Build(
                Current!.Character,
                SpellMenuMode.CurrentScroll,
                inCombat: true,
                currentScroll: item)
            .Rows ?? [];
        if (!rows.Any(row => !row.IsHeader))
        {
            view.CompleteItemUse(null);
            return;
        }
        itemUseView = view;
        castMenuScroll = item;
        OpenCastMenu(rows);
        CharacterView = null;
        Mode = CombatScreenMode.UseItem;
        Selection = 0;
        Status = string.Empty;
    }

    /// <summary>
    /// SpellSelection's Exit or Escape on the scroll list returns spell
    /// 0: UseItem leaves done False and UseItemMenu shows the item menu
    /// again with no message (viewchar.pas:773-775).
    /// </summary>
    private void ReturnToItemUseView()
    {
        var view = itemUseView;
        CloseCastMenu();
        if (view is null)
        {
            EndView();
            return;
        }
        CharacterView = view;
        Mode = CombatScreenMode.View;
        Selection = 0;
        Status = string.Empty;
        view.CompleteItemUse(null);
    }

    /// <summary>
    /// Runs what a View input asked for, whether Enter or a hotkey chose
    /// it: an item Use, or Exit back to the menu.
    /// </summary>
    private void HandleViewResult(
        CharacterViewSession view,
        CharacterViewResult result)
    {
        switch (result.Kind)
        {
            case CharacterViewResultKind.Continue:
                return;
            case CharacterViewResultKind.Exit:
                EndView();
                return;
            case CharacterViewResultKind.UseItem:
                BeginViewItemUse(view, result.Item!);
                return;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(result),
                    result.Kind,
                    "Unknown character view result.");
        }
    }

    private void SelectUseItem()
    {
        selectedCast = castEntries[Selection];
        BeginItemSpellTargeting();
    }

    private void BeginItemSpellTargeting()
    {
        spellPicks = null;
        if (coordinator!.IsSpellDelayed(selectedCast!.Spell))
        {
            BeginDelayedCast();
            return;
        }
        if (TargetsCaster(selectedCast.Spell))
        {
            CastTarget(Current!);
            return;
        }
        OpenSpellAim(CombatScreenMode.UseTarget);
    }

    /// <summary>
    /// cbtacts.pas:1114-1248 SelectCombatTargets for the player: a spell of
    /// area type 5, or with more than one separate pick, reopens the aim
    /// menu after each pick until the picks are complete or the player
    /// leaves the menu; a refused pick prints 'Already been targeted' or
    /// 'Cannot target yourself' on the bottom line.
    /// </summary>
    private void CastTarget(CombatantState target)
    {
        if (selectedCast is { } groundCast &&
            UsesGroundTarget(groundCast.Spell))
        {
            // cbtacts.pas:1201-1210: the area is centred on targetX/Y,
            // the chosen creature's upper-left cell (lines 1103-1105).
            manualAimPosition = target.Position;
            CastGroundTarget();
            return;
        }
        spellPicks ??= BeginSpellPicks();
        if (spellPicks is { } picks)
        {
            switch (picks.Offer(target))
            {
                case CombatSpellPickResult.AlreadyTargeted:
                    bottomLines.Enqueue("Already been targeted");
                    break;
                case CombatSpellPickResult.CannotTargetSelf:
                    bottomLines.Enqueue("Cannot target yourself");
                    break;
            }
            if (!picks.Complete)
            {
                // The aim menu opens again for the next pick: each
                // SelectSpellTarget runs a new CombatAimMenu
                // (cbtacts.pas:1071-1072), so the list is built again and
                // starts on the aimer (lines 1807-1809).
                OpenSpellAim(spellPickMode);
                Status = "Choose the next spell target.";
                return;
            }
            FinishSpellPicks();
            return;
        }
        CastOnTargets(target, null);
    }

    /// <summary>
    /// Leaving the aim menu during the picks is SelectSpellTarget
    /// returning False (lines 1178 and 1240): the cast goes ahead with the
    /// picks made, or, for the separate picks with none, is not cast.
    /// </summary>
    /// <returns>False when no picks were under way.</returns>
    private bool CancelSpellPicks()
    {
        // Lines 1137-1145: type 5 rolls its budget before the first
        // SelectSpellTarget, so leaving the aim menu before any pick still
        // ends the loop with cast True (line 1124).
        // SOURCE DEFECT: the weighted spell (Faerie Fire 79, Charm
        // Monsters 81) is then spent on no target; the separate picks
        // refuse such a cast (line 1244).
        if (spellPicks is null &&
            Mode is CombatScreenMode.CastTarget or
                CombatScreenMode.UseTarget)
        {
            spellPicks = BeginSpellPicks();
        }
        if (spellPicks is not { } picks)
        {
            return false;
        }
        picks.Cancel();
        if (!picks.Cast)
        {
            spellPicks = null;
            return false;
        }
        FinishSpellPicks();
        return true;
    }

    /// <summary>
    /// Starts SelectCombatTargets' pick loop for the selected spell when
    /// its area takes several picks: type 5, or (area and 3) + 1 above 1.
    /// A spell with one separate pick keeps the plain single cast, which
    /// the loop would reduce to.
    /// </summary>
    private CombatSpellTargetSelection? BeginSpellPicks()
    {
        if (selectedCast is not { } selection ||
            Current is not { } current ||
            KnownSpellDefinitions.Find(selection.Spell) is
            not { } definition ||
            !CombatSpellTargetSelection.UsesPicks(definition) ||
            CombatSpellTargetSelection.SeparatePickCount(definition) == 1)
        {
            return null;
        }
        var usedItem = selection.Source.Kind ==
            SpellCastSourceKind.Item;
        spellPickMode = usedItem
            ? CombatScreenMode.UseTarget
            : CombatScreenMode.CastTarget;
        return CombatSpellTargetSelection.Begin(
            definition,
            current,
            computer: false,
            random,
            definition.Id.ChampionsNumber == 79
                ? CasterLevelRules.Calculate(
                    current.Character,
                    definition,
                    combat?.RobeMoon,
                    usedItem: usedItem)
                : 0);
    }

    private void FinishSpellPicks()
    {
        var picks = spellPicks!;
        spellPicks = null;
        CastOnTargets(picks.AimTarget, picks.Targets);
    }

    private void CastOnTargets(
        CombatantState target,
        IReadOnlyList<CombatantState>? picks)
    {
        var current = Current!;
        var selection = selectedCast!;
        try
        {
            var casterPrint = new CombatCreatureInfoEvent(
                CombatCreatureInfoSnapshot.Capture(current));
            var outcome = resumingQueuedCast
                ? coordinator!.CompleteQueuedPlayerSpell(
                    combat!,
                    current,
                    target,
                    picks)
                : coordinator!.ExecutePlayerSpell(
                    combat!,
                    current,
                    target,
                    selection.Spell,
                    selection.Source,
                    picks);
            resumingQueuedCast = false;
            AddAction(WithCasterPrint(outcome, casterPrint));
            if (selection.Source.Kind ==
                SpellCastSourceKind.Item)
            {
                RefreshPrimaryAttackBudget();
            }
            Status =
                $"Casting {KnownSpellNames.Get(selection.Spell) ?? "spell"}.";
            Mode = CombatScreenMode.Commands;
            Selection = 0;
            castEntries = [];
            selectedCast = null;
            // cbtacts.pas:1284-1300 CastSpellCombat: a delayed cast "Begins Casting"
            // and moves the caster back in the order
            // (ReorderCurrentAfterCastDelay), ending this action; the
            // spell resolves when the caster's turn comes up again
            // (ContinueUntilPlayer completes a queued spell). An
            // immediate cast ends the caster's actions.
            if (selection.Source.Kind == SpellCastSourceKind.Item &&
                IsCampOnly(selection.Spell))
            {
                EndCampOnlyItemCast(outcome);
            }
            else if (current.QueuedSpell is not null ||
                current.Initiative == 0)
            {
                FinishPlayerActions();
            }
        }
        catch (InvalidOperationException exception)
        {
            ReportFailedCast(exception);
        }
    }

    /// <summary>spellTbl's combatOk is 0 (gdconsts.pas:605-).</summary>
    private static bool IsCampOnly(SpellId spell) =>
        KnownSpellDefinitions.Find(spell) is { CombatOk: 0 };

    /// <summary>
    /// viewchar.pas:805-809 UseItem for a camp-only spell: combatOk 0
    /// skips EndActions, so done is what CastSpell left in sel. A cast
    /// that reached its handler leaves it True: UseItem spends the scroll
    /// spell (lines 812-813) and the turn ends (viewchar.pas:531-535 and
    /// combat.pas:257-261 leave both menus) with the caster's initiative
    /// and movement kept (CombatSpellCommand.Finish). An effect-74
    /// miscast (magic.pas:935-941) leaves it False: nothing is spent and
    /// UseItemMenu shows the item menu again.
    /// </summary>
    private void EndCampOnlyItemCast(CombatEncounterAction outcome)
    {
        if (outcome.Spell is null)
        {
            ReturnToItemUseView();
            return;
        }
        FinishPlayerActions();
    }

    private void CastGroundTarget()
    {
        var current = Current!;
        var selection = selectedCast!;
        try
        {
            var casterPrint = new CombatCreatureInfoEvent(
                CombatCreatureInfoSnapshot.Capture(current));
            var outcome = resumingQueuedCast
                ? coordinator!.CompleteQueuedPlayerSpellAt(
                    combat!,
                    current,
                    manualAimPosition)
                : coordinator!.ExecutePlayerSpellAt(
                    combat!,
                    current,
                    manualAimPosition,
                    selection.Spell,
                    selection.Source);
            resumingQueuedCast = false;
            AddAction(WithCasterPrint(outcome, casterPrint));
            Status =
                $"Casting {KnownSpellNames.Get(selection.Spell) ?? "spell"} at {manualAimPosition.X},{manualAimPosition.Y}.";
            Mode = CombatScreenMode.Commands;
            Selection = 0;
            castEntries = [];
            selectedCast = null;
            manualAimAllowsGround = false;
            // cbtacts.pas:1284-1300 CastSpellCombat: a delayed cast "Begins Casting"
            // and moves the caster back in the order
            // (ReorderCurrentAfterCastDelay), ending this action; the
            // spell resolves when the caster's turn comes up again
            // (ContinueUntilPlayer completes a queued spell). An
            // immediate cast ends the caster's actions.
            if (current.QueuedSpell is not null ||
                current.Initiative == 0)
            {
                FinishPlayerActions();
            }
        }
        catch (InvalidOperationException exception)
        {
            ReportFailedCast(exception);
        }
    }

    /// <summary>
    /// cbtacts.pas:1283-1300 CastSpellCombat for a spell with a cast
    /// delay: 'Begins Casting' with no aim; the aim menu opens when the
    /// spell resolves on the caster's next turn (OpenQueuedSpellAim).
    /// </summary>
    private void BeginDelayedCast()
    {
        var current = Current!;
        var selection = selectedCast!;
        try
        {
            var casterPrint = new CombatCreatureInfoEvent(
                CombatCreatureInfoSnapshot.Capture(current));
            AddAction(WithCasterPrint(
                coordinator!.BeginPlayerDelayedSpell(
                    combat!,
                    current,
                    selection.Spell,
                    selection.Source),
                casterPrint));
            Status =
                $"Casting {KnownSpellNames.Get(selection.Spell) ?? "spell"}.";
            CloseCastMenu();
            Mode = CombatScreenMode.Commands;
            Selection = 0;
            castEntries = [];
            selectedCast = null;
            FinishPlayerActions();
        }
        catch (InvalidOperationException exception)
        {
            ReportFailedCast(exception);
        }
    }

    /// <summary>
    /// CastSpell's castTargetMenu for a queued spell (magic.pas:946):
    /// SelectCombatTargets with the player's aim (cbtacts.pas:1114-1248),
    /// as the cast menu opens it for a spell with no delay.
    /// </summary>
    private void OpenQueuedSpellAim()
    {
        var selection = selectedCast!;
        spellPicks = null;
        clearedAimCell = null;
        var usedItem = selection.Source.Kind == SpellCastSourceKind.Item;
        OpenSpellAim(
            usedItem
                ? CombatScreenMode.UseTarget
                : CombatScreenMode.CastTarget);
    }

    /// <summary>
    /// cbtacts.pas:1069-1072 SelectSpellTarget for the player: CombatAimMenu
    /// with weaponMode 0, groundMode 1 for area types 8-14 (line 1199)
    /// and attackGate 0 only for Dimension Door (83, line 1070). The menu
    /// builds BuildAimTargets' list (lines 1752-1765: radius 127, line of
    /// sight, SortTargets order, CanTarget) and opens on its first entry,
    /// the aimer at distance 0 (lines 1807-1809), with ground True (line
    /// 1816). A ground spell opens this same menu: its Target on a
    /// creature aims at that creature's cell.
    /// </summary>
    private void OpenSpellAim(CombatScreenMode mode)
    {
        targets = combat!.GetAimTargets(
            Current!.Character.Identity.Id);
        Mode = mode;
        Selection = 0;
        targetSelection = 0;
        clearedAimCell = null;
        aimCellValid = true;
        Status = mode == CombatScreenMode.UseTarget
            ? "Choose an item target."
            : "Choose a spell target.";
    }

    /// <summary>
    /// magic.pas:982-988: leaving the aim of a queued spell (sel False)
    /// asks 'Abort Spell? ' (b is 0 for the player).
    /// </summary>
    private void AskAbortQueuedSpell()
    {
        spellPicks = null;
        Mode = CombatScreenMode.QueuedSpellAbort;
        Selection = YesNoDefault;
        Status = "Abort Spell?";
    }

    /// <summary>
    /// magic.pas:985-987: Yes prints 'Spell Aborted' and loses the spell;
    /// ManualControl's EndActions ends the turn.
    /// </summary>
    private void AbortQueuedSpell()
    {
        var current = Current!;
        // The 'Spell Aborted' bottom line comes with the action's events.
        AddAction(coordinator!.AbortQueuedPlayerSpell(combat!, current));
        selectedCast = null;
        resumingQueuedCast = false;
        Mode = CombatScreenMode.Commands;
        Selection = 0;
        Status = "The spell was aborted.";
        FinishPlayerActions();
    }

    /// <summary>
    /// A player cast the port refuses (a guard in CombatSpellCommand or
    /// the coordinator) prints its reason on the bottom line, as the
    /// original's refusals do (charhlp.pas:965-971 PrintBottomLine), and
    /// leaves the cast menus as they were. Status keeps the text for
    /// shells that show it.
    /// </summary>
    private void ReportFailedCast(InvalidOperationException exception)
    {
        Status = exception.Message;
        bottomLines.Enqueue(exception.Message);
    }

    private void EndPlayerTurn()
    {
        var current = Current!;
        current.EndActions();
        AddAction(new(
            combat!.Round,
            current.Character.Identity.Id,
            new(CombatAiIntent.Done)));
        FinishPlayerActions();
    }

    /// <summary>
    /// Also re-reads the readied weapon: the source attacks with
    /// equipped[0] directly (cbtacts.pas MakeAttack, ConfirmAttackTarget,
    /// AimTargetMenu), so readying another weapon from the item menu
    /// changes the next attack.
    /// </summary>
    private void RefreshPrimaryAttackBudget()
    {
        if (combat is not null &&
            Current is not null)
        {
            if (weapons is not null)
            {
                combat.ConfigurePrimaryWeapon(
                    Current.Character.Identity.Id,
                    weapons);
            }
            combat.RefreshPrimaryAttackBudget(
                Current.Character.Identity.Id);
        }
    }

    /// <summary>
    /// combat.pas:238-242: CastSpell resolves the queued Fire Shield with
    /// the player's answer (magic.pas:2171-2202), then EndActions ends the
    /// turn.
    /// </summary>
    private void CompleteFireShield(FireShieldChoice choice)
    {
        var current = Current!;
        AddAction(coordinator!.CompleteQueuedPlayerSpell(
            combat!,
            current,
            current,
            fireShieldChoice: choice));
        selectedCast = null;
        resumingQueuedCast = false;
        Mode = CombatScreenMode.Commands;
        Selection = 0;
        Status = choice == FireShieldChoice.Abort
            ? "The spell was aborted."
            : $"Fire Shield: {choice}.";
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

    /// <summary>
    /// The combat Cast spell list (MenuVertical's members and page) while
    /// SpellSelection runs; null otherwise.
    /// </summary>
    public LabeledVerticalMenu? CastSpellMenu =>
        Mode is CombatScreenMode.CastSpell or CombatScreenMode.UseItem
            ? castMenu
            : null;

    /// <summary>
    /// The 'Cast [Next] [Prev] Exit' command row after the
    /// <see cref="CastSpellQuery"/> prompt.
    /// </summary>
    public HorizontalMenuSession? CastSpellCommands =>
        Mode is CombatScreenMode.CastSpell or CombatScreenMode.UseItem
            ? castCommands
            : null;

    /// <summary>magic.pas:SpellSelection line 515.</summary>
    public const string CastSpellQuery = "Choose Spell: ";

    /// <summary>
    /// viewchar.pas:SpellMenu lines 1126-1146: the title after the
    /// caster's possessive name, menu type 0 for Cast and 2 for a
    /// scroll's Use. Null when no spell list is on screen.
    /// </summary>
    public string? SpellMenuTitle => Mode switch
    {
        CombatScreenMode.CastSpell => "Spells in Memory",
        CombatScreenMode.UseItem when castMenu is not null =>
            "Spells on Scroll",
        _ => null,
    };

    /// <summary>Left/Right on the command row (menucore.pas:253-263).</summary>
    public void MoveCastAction(int amount)
    {
        if (Mode is CombatScreenMode.CastSpell or CombatScreenMode.UseItem)
        {
            castCommands?.Move(amount);
        }
    }

    private void EndCastSpellMenu()
    {
        CloseCastMenu();
        Mode = CombatScreenMode.Commands;
        Selection = 0;
        castEntries = [];
        selectedCast = null;
        Status = string.Empty;
    }

    private static string CastSpellLabel(
        SpellCastSelection selection)
    {
        var name = KnownSpellNames.Get(selection.Spell) ??
            $"Spell {selection.Spell.ChampionsNumber}";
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
            // cbtacts.pas:1635-1670 ManualAimCursor in weapon mode: the
            // line from the aimer reaches the cursor through terrain,
            // within the aim range, onto passable terrain, and the
            // creature may be targeted (CanTarget, then the weapon
            // conditions).
            // Line 1666: a downed body is never a weapon target.
            var line = ManualWeaponLine();
            return target.IsInPlay &&
                line.Reached &&
                line.DoubledDistance / 2 <= AimRange(Current!) &&
                combat!.GetMovementCost(manualAimPosition) is not null &&
                combat.CanTarget(
                    Current!.Character.Identity.Id,
                    target.Character.Identity.Id,
                    allowSameSide: true) &&
                WeaponAimAllows(target);
        }
        return ReferenceEquals(target, ManualCursorCreature) &&
            SpellManualCellValid();
    }

    private bool IsManualGroundAllowed() =>
        SpellManualCellValid();

    /// <summary>
    /// cbtacts.pas:1635-1673 ManualAimCursor for a spell aim (weaponMode
    /// 0): the line from the aimer, walked through terrain from dist 255,
    /// reaches the cursor (lines 1635-1637) within the aim range (line
    /// 1660, <see cref="SpellAimRange"/>) onto terrain that is not
    /// impassable. A creature under the cursor, or a downed body on a
    /// corpse cell (lines 1645-1653), needs CanTarget and the creature
    /// gate, which only Dimension Door (83) closes (line 1070); a bare
    /// cell needs groundMode, set for area types 8-14 (line 1199).
    /// </summary>
    private bool SpellManualCellValid()
    {
        if (Mode != CombatScreenMode.ManualTarget ||
            selectedCast is not { } selection ||
            Current is not { } current ||
            combat is not { } activeCombat)
        {
            return false;
        }
        var line = ManualWeaponLine();
        if (!line.Reached ||
            line.DoubledDistance / 2 > SpellAimRange() ||
            activeCombat.GetMovementCost(manualAimPosition) is null)
        {
            return false;
        }
        if (ManualCursorCreature is { } underCursor)
        {
            return selection.Spell.ChampionsNumber != 83 &&
                activeCombat.CanTarget(
                    current.Character.Identity.Id,
                    underCursor.Character.Identity.Id,
                    allowSameSide: true,
                    allowDownedBody: true);
        }
        return manualAimAllowsGround;
    }

    /// <summary>
    /// cbtacts.pas:1128-1132 SelectCombatTargets: an area of 0 (low
    /// nibble) targets the caster without a pick.
    /// </summary>
    private static bool TargetsCaster(
        SpellId spell) =>
        KnownSpellDefinitions.All.Any(
                definition =>
                    definition.Id == spell &&
                    definition.Area % 16 == 0);

    private static bool UsesGroundTarget(
        SpellId spell) =>
        KnownSpellDefinitions.All.Any(
                definition =>
                    definition.Id == spell &&
                    definition.Area % 16 is >= 8 and <= 14);

    private readonly record struct MoveUndoState(
        CharacterId Actor,
        CombatPosition Position,
        GridDirection Facing,
        byte Movement,
        int ActionCount);
}
