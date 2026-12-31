using ModernGoldBox.Core.Combat.Spells;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Items;
using Krynn.Core.Combat.Spells;
using Krynn.Core.Combat;
using Krynn.Core.Combat.Effects;
using Krynn.Core.SavingThrows;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Moons;
using DeathKnightsOfKrynn.Core.Audio;
using ModernGoldBox.Core;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The services of <see cref="CombatAi"/> for a fight run by the script machine: what the ported routines can answer
/// (items, equipment, movement, morale and the team counts) and, for the rest, a stand-in that does nothing.
/// </summary>
// Unimplemented: the display is the screen's (CombatView). Also not ported: the spell table (PickCastableSpell, CastSpellCombat, CastSpell),
// turning undead (FindTurnUndeadTarget, TurnUndead), the rest of the effects engine (the MORALE_CHECK effects, the
// effects of items, the effect handlers), the keyboard (CheckKeystroke), the zone's antiMagic flag, Alt-M and the displays.
internal sealed class FightAiServices(
    IReadOnlyList<RoundCreature> creatures,
    CombatState state,
    BaseItemTable? table,
    int undeadCount,
    byte moraleBase,
    byte partyMoveModifier,
    ModernGoldBox.Core.IRandom random,
    sbyte partyThac0Modifier = 0,
    sbyte monsterThac0Modifier = 0,
    int mapFacing = 0,
    Func<byte, byte>? robeMoonPhase = null) : ICombatAiServices, ICreatureEquipmentHost, IAttackServices, ITerrainEffectServices<RoundCreature>,
    IEffectServices, IMoveReactionServices<RoundCreature>,
    IKrynnFightHost<RoundCreature>
{
    private readonly TargetFinder targetFinder = new(state.Arena, creatures, random, new NoTargetVeto()) { YellTarget = () => null };
    private readonly CombatRolls rolls = new(random);
    private EffectEngine? effects;
    private TerrainEffects<RoundCreature>? terrainEffects;

    /// <summary>The effect engine of the fight: what every condition fires and the handlers that answer.</summary>
    public EffectEngine Effects
    {
        get
        {
            if (effects is null)
            {
                effects = new EffectEngine(this, state, random) { Messages = Cues };
                targetFinder.Veto = new EffectVeto(effects);
                targetFinder.YellTarget = () => effects.State.YellTarget;
            }

            return effects;
        }
    }

    // Reading the engine first puts its veto effects into the target finder.
    private TargetFinder Targets
    {
        get
        {
            _ = Effects;
            return targetFinder;
        }
    }

    private TerrainEffects<RoundCreature> TerrainFx => terrainEffects ??= new TerrainEffects<RoundCreature>(this, Effects);
    private readonly CombatMovement movement = new(state.Arena, creatures);
    private CombatMap? map;

    /// <summary>The combat map rules (cbtmap.pas): slots, cells, clouds and bodies.</summary>
    public CombatMap Map => map ??= new CombatMap(state, creatures, movement, IsNotPcNpc)
    {
        // charhlp.pas:BandageDying: PrintCreatureMessage(member, 'is bandaged', 10, True).
        Bandaged = creature => Cues.CreatureMessage(creature, "is bandaged", true),
    };

    /// <summary>combat.notPcNpc = 1: a monster or ally that the party's roster does not hold.</summary>
    public bool IsNotPcNpc(RoundCreature creature) =>
        state.Combatants.Count == creatures.Count && creatures.ToList().IndexOf(creature) is var index and >= 0
            ? !state.Combatants[index].IsPartyMember
            : creature.Character.Combat.Side != PlayerSide;
    private AttackResolver? attackResolver;

    /// <summary>
    /// The <see cref="CombatAi"/> these services serve: it keeps the move's state (GDVars.lastMoveDirection and the rest), so
    /// AiMoveAttack runs on it. Set once, after both exist.
    /// </summary>
    public CombatAi? Ai { get; set; }

    /// <summary>GDVars.zone0^.inDungeon: Fireball shrinks and Lightning Bolt rebounds only there (set by the script machine).</summary>
    public bool InDungeon { get; set; }

    /// <summary>The ITEMS table, when it is loaded.</summary>
    public BaseItemTable? ItemTable => table;

    /// <summary>cbtmap.pas:CreatureDowned with no fight on (548-550): a member went out of play in camp or in a script.</summary>
    public Action? DownedOutsideFight { get; set; }

    /// <summary>cbtacts.pas:RecalcAttacksLeft.</summary>
    public void RecalcAttacksLeft(RoundCreature creature) => ((ICreatureEquipmentHost)this).RecalcAttacksLeft(creature);

    /// <summary>zone0^.columnOffset: columns the zone takes off the turning table's column (set by the script machine).</summary>
    public byte ColumnOffset { get; set; }

    private CombatSpecialActions? special;

    /// <summary>cbtacts.pas:CombatTurnUndead and FindTurnUndeadTarget.</summary>
    // Unimplemented: the leadership of this class is not used here.
    public CombatSpecialActions Special => special ??= new CombatSpecialActions(Targets, Attacks!, random)
    {
        ColumnOffset = ColumnOffset,
        PutOutOfPlay = Surrender,
        CreatureDowned = Fall,
        Center = creature => Cues.Focus(creature.X, creature.Y),
        ShowPanel = creature => Cues.Panel(creature),
        Message = (creature, text, pause) => Cues.Add(new CombatCue(creature, text, false, false, pause)),
    };

    private SpellCaster? spellCaster;
    private CombatSpellActions? spells;

    /// <summary>magic.pas:CastSpell and its handlers, as the fight runs them.</summary>
    public SpellCaster Caster => spellCaster ??= BuildCaster();

    private SpellCaster BuildCaster()
    {
        // fxengine.pas:AttackRoll against the defender's armor class (magic.pas:938): the raw value, 60 less the shown class.
        var created = new SpellCaster(
            Effects,
            (attacker, defender) => Attacks?.AttackRoll(attacker, defender, unchecked((byte)(60 - defender.Character.Combat.FrontArmorClass))) ?? true,
            creature => Targets.CountTargets(creature, 1, false) > 0)
        {
            Shapes = Shapes,
            Map = Map,
            // magic.pas:SpellStinkingCloud: FxEngine.ConsiderTerrainEffects(creature, 1) for each creature the cloud catches.
            ConsiderTerrainEffects = ConsiderTerrainEffectsAfterStep,
            InDungeon = InDungeon,
            Posed = Pose,
            Flew = Fly,
        };
        created.InitSpellFns();
        return created;
    }

    private SpellShapes? shapes;

    private SpellShapes Shapes => shapes ??= new SpellShapes(
        state.Arena,
        (x, y) => Map.GetArenaContents(x, y).CreatureSlot,
        (x, y, range) => [.. Targets.BuildTargetList(x, y, 1, range)
            .Select(entry => (byte)(creatures.ToList().IndexOf(entry.Target) + 1))])
    {
        Stretched = (from, to) =>
        {
            if (MissileFlight.PlanStretch(from.X, from.Y, to.X, to.Y) is { } stretch)
            {
                Fly(stretch);
            }
        },
    };

    /// <summary>cbtacts.pas:CastSpellCombat and its target selection (SelectCombatTargets), for the player or the computer.</summary>
    public CombatSpellActions Spells => spells ??= BuildSpells();

    private CombatSpellActions BuildSpells()
    {
        var rating = new SpellRating(Targets, spell => SpellRules.CalcSpellRange(spell, CasterLevel(spell), false),
            () => Effects.State.CurrentCreature) { Cure = CureTarget };
        return new CombatSpellActions(Effects, Caster, rating, Targets, Shapes, random) { CureTarget = CureTarget };
    }

    // Without the ITEMS table nothing can be attacked with: the resolver needs it.
    private AttackResolver? Attacks => table is null
        ? null
        : attackResolver ??= new AttackResolver(state, Targets, table, partyMoveModifier, random, this);

    private const int PlayerSide = 0;

    public int UndeadCount => undeadCount;

    /// <summary>zone0^.antiMagic (types.pas:338, $4BE5): no casting, no item use; the machine reads it when the fight is made.</summary>
    public bool AntiMagic { get; set; }

    /// <summary>The setting the machine keeps between fights (CS-6).</summary>
    // Alt-M turns it on and off (combat.pas:346-350, combatai.pas:510-514): the screen's CombatControl.ToggleMagic.
    public QuickFightMagic QuickFightMagic { get; set; } = new();

    public bool MagicOn => QuickFightMagic.IsOn;

    public byte HostileHpPercent => (byte)state.HostileHpPercent;

    public byte MoraleBase => moraleBase;

    // GDVars.teamCount[EnemyTeam(creature)]: the enabled creatures of the other side.
    public int EnemyTeamCount(RoundCreature creature) =>
        creatures.Count(other => other.Character.Enabled && Team(other) != Team(creature));

    public bool AcquireTarget(RoundCreature creature, byte range, bool anyReachable, bool dropCurrent, bool allies) =>
        Targets.AcquireTarget(creature, range, anyReachable, dropCurrent, allies);

    // combatai.pas:CheckKeystroke (501-532): the space bar, pressed while the computer plays, puts every player character (not an animated
    // one) back under the player's control; when the creature acting is one of them its turn is cut short with its initiative at 20, to be taken by hand.
    // The screen records the space bar as it is pressed (CombatState.ReleaseRequested), as the DOS keyboard buffer did, and the next check takes it.
    // The screen handles its '2' (magic on or off) key.
    // Unimplemented: its '-' (victory cheat) key.
    public bool CheckKeystroke(RoundCreature creature) => TakeRelease() && QuickFightRelease.CutsTurnShort(creature);

    /// <summary>Takes a recorded space bar, if there is one: every player character is the player's again.</summary>
    public bool TakeRelease()
    {
        if (!state.ReleaseRequested)
        {
            return false;
        }
        state.ReleaseRequested = false;
        QuickFightRelease.Apply(creatures);
        return true;
    }

    public void ClearMessages()
    {
    }

    // combatai.pas:64 and 553, and charhlp.pas:1460 (which the player's Guard command goes through too).
    public void PrintPanic(RoundCreature creature) => Cues.CreatureMessage(creature, CombatMessageText.Panics, true);

    public void PrintForcedToFlee(RoundCreature creature) => Cues.CreatureMessage(creature, CombatMessageText.ForcedToFlee, true);

    public void PrintGuarding() =>
        Cues.Add(new CombatCue(null, CombatMessageText.Guarding, false, false, true, BottomLine: true));

    public void CastSpell(RoundCreature creature) => Spells.CastBegun(creature);

    public bool FindTurnUndeadTarget(RoundCreature creature, sbyte best)
    {
        int levelCap = best;
        return Special.FindTurnUndeadTarget(creature, ref levelCap) is not null;
    }

    public void TurnUndead(RoundCreature creature) => Special.CombatTurnUndead(creature);

    // combatai.pas:PickCastableSpell: RateSpell above 0 as a ShortInt (cbtacts.pas:2054, see SpellRating.RateSpell).
    public byte PickCastableSpell(RoundCreature creature) =>
        creature.Character.Spells is { } block
            ? SpellPicker.Pick(block, spell => WorthCasting(creature, spell))
            : (byte)0;

    private bool WorthCasting(RoundCreature creature, byte spell) => ComputerSpells.WorthCasting(Spells.Rating, creature, spell);

    private RoundCreature? CureTarget(RoundCreature caster) => Map.FindCureTarget(caster, state.Downed);

    public bool AcceptsItemSpell(RoundCreature creature, byte spell, byte minimumPriority) =>
        SpellAiPriority(spell) >= minimumPriority && WorthCasting(creature, spell);

    // viewchar.pas:UseItem (781-830): the item is spent when the cast is done.
    public void UseItem(RoundCreature creature, int itemIndex)
    {
        var item = creature.Character.Items[itemIndex];
        var spell = ItemUseRules.EffectSpell(item);
        // viewchar.pas:UseItem, also for a creature the computer runs.
        Cues.CreatureMessage(creature, "uses an item", false);
        Cues.BottomLine("Item: " + DeathKnightsOfKrynn.Core.Items.ItemNames.Build(item, false, false));
        Spells.UseItem(creature, spell, () => ItemUseRules.Spend(creature.Character, itemIndex, spell));
    }

    public byte SpellAiPriority(byte spell) => SpellTable.Get(spell)?.AiPriority ?? 0;

    // cbtacts.pas:1227: 'Begins Casting' over a creature whose spell takes time.
    public bool CastSpellCombat(RoundCreature creature, byte spell)
    {
        var cast = Spells.CastSpellCombat(spell, true);
        if (cast && creature.SpellCast > 0)
        {
            Cues.CreatureMessage(creature, "Begins Casting", true);
        }

        return cast;
    }

    public void EquipWeaponAndArmor(RoundCreature creature)
    {
        // Without the ITEMS table nothing can be equipped.
        if (table is not null)
        {
            CreatureEquipment.Equip(creature, table, partyMoveModifier, this);
        }
    }

    // Without an Ai to run it the creature's turn ends at once, as the stand-in's does.
    public bool AiMoveAttack(RoundCreature creature) => Ai?.AiMoveAttack(creature) ?? CombatAi.EndActions(creature);

    // charhlp.pas:IsHelpless over the effect ids of gdconsts.pas:1550-1551.
    public bool IsHelpless(RoundCreature creature) => AttackResolver.IsHelpless(creature.Character);

    /// <summary>equipped[0]: the readied weapon, when the item table is loaded.</summary>
    public Item? ReadiedWeapon(RoundCreature creature) =>
        table is null ? null : DeathKnightsSlots.Of(creature.Character, table)[0];

    public bool HasRangedWeapon(RoundCreature creature) =>
        table is not null && RangedWeapons.HasRangedWeapon(creature.Character, table);

    public bool HasThrowableWeapon(RoundCreature creature) =>
        table is not null && RangedWeapons.HasThrowableWeapon(creature.Character, table);

    public bool FindDamagingRangedWeapon(RoundCreature creature) =>
        table is not null && RangedWeapons.FindDamagingRangedWeapon(creature.Character, table, out _);

    // fxengine.pas:744-749 RemoveAiEffects is an empty procedure in DKK ("no effects end with combat AI control"): nothing to do.
    public void RemoveAiEffects(RoundCreature creature)
    {
    }

    public byte AdjustMorale(RoundCreature creature, byte morale) => Effects.AdjustMorale(creature, morale);

    public byte HighestEnemyMovement(RoundCreature creature) => Reactions.HighestEnemyMovement(creature);

    // Without the ITEMS table the character's own movement is doubled, as the last line of RecalcMovement does.
    public byte RecalcMovement(RoundCreature creature) => table is null
        ? (byte)Math.Min(255, creature.Character.Combat.CurrentMovement * 2)
        : CharacterMovement.Recalculate(creature.Character, table, partyMoveModifier);

    // fxengine.pas:PutOutOfPlayWithStatus (704-722). Its two messages are combatai.pas:569 and cbtacts.pas:559.
    // PORT DEFECT: the screen draws the message after the creature is out of play, so its name is red, not its own color.
    public void Surrender(RoundCreature creature, CreatureStatus status)
    {
        if (!creature.Character.Enabled)
        {
            return;
        }

        // fxengine.pas:710: the view is centred on the creature.
        Cues.Focus(creature.X, creature.Y);
        // gdconsts.pas:1023 and 1083: "surrenders" and "got away".
        Cues.Add(new CombatCue(creature, status == CreatureStatus.Running ? "got away" : "surrenders", false, false, true));

        // fxengine.pas:717: arenaLoc[slot].size := 0, so the creature leaves the arena.
        creature.IconSize = 0;
        creature.Character.Enabled = false;
        creature.Character.Status = status;
        creature.Character.HitPoints = status == CreatureStatus.Running
                ? creature.Character.HitPoints
                : creature.Character.HitPoints.With(_w => { _w.Current = 0; });
        CombatAi.EndActions(creature);
        // fxengine.pas:719-720: the effects that end at 0 hit points come off.
        Effects.RemoveEffectsAtZeroHitPoints(creature);
    }

    // GDVars.mapState.facing: the party's facing on the map, 0, 2, 4 or 6 for north, east, south, west.
    public int MapFacing => mapFacing;

    public AiProbe Probe(RoundCreature creature, int direction) => movement.Probe(creature, direction);

    // fxengine.pas:RollSavingThrow(creature, 0, 0); the moon table is the machine's, or none (a mage of a robe order then reads 0).
    public bool RollSavingThrow(RoundCreature creature) => RollSavingThrow(creature, 0);

    // fxengine.pas:631-663: the effects of condition 12 (SAVING_THROW) change the total, on the creature the throw is for.
    public bool RollSavingThrow(RoundCreature creature, byte modifier) => RollSavingThrow(creature, 0, modifier);

    private bool RollSavingThrow(RoundCreature creature, byte saveType, byte modifier) =>
        ((IGoldBoxEffectHost<RoundCreature>)this).RollSavingThrow(creature, saveType, modifier);

    TargetFinder<RoundCreature> IGoldBoxFightHost<RoundCreature>.EffectTargets => Targets;

    EffectEngine<RoundCreature> IKrynnFightHost<RoundCreature>.EffectRules => Effects;

    Krynn.Core.Moons.IRobeMoonSource IKrynnFightHost<RoundCreature>.SaveMoons => this;

    Krynn.Core.SavingThrows.ISavingThrower IKrynnFightHost<RoundCreature>.SaveSubject(RoundCreature creature) => creature.Character;

    public void ShowMovePrompt(int steps)
    {
    }

    public bool HasEquipped(RoundCreature creature, int slot) =>
        table is not null && DeathKnightsSlots.Of(creature.Character, table)[slot] is not null;

    // DECIDED (user, 2026-12-23, Keep; the source's unset or out-of-range read gets a defined result in C#): charhlp.pas (DirTowardTarget) reads the cell of a nil target through CombatSlot, which finds no slot and
    // leaves arenaLoc[0], never set. C# has no such read; a missing target is taken to stand on cell (0, 0).
    public byte DirectionToward(RoundCreature creature, RoundCreature? target) =>
        target is null
            ? CombatDirections.DirTowardTarget(creature.X, creature.Y, 0, 0)
            : CombatDirections.DirTowardTarget(creature, target);

    public bool AttemptFlee(RoundCreature creature) => Reactions.AttemptFlee(creature);

    // combatai.pas:367-372: GDVars.showTurn, CbtMap.SetCreatureFacing (which always writes combat.direction) and
    // CbtActs.AttacksOfOpportunity in the new facing.
    public void BeginStep(RoundCreature creature, int direction, bool movementOption)
    {
        // combatai.pas:367-369: GDVars.showTurn, which decides whether the move is drawn.
        ShowTurn = movementOption || Map.CombatIconVisible(creature, false) || Team(creature) == 0;
        creature.Facing = (ModernGoldBox.Core.GridDirection)direction;
        Reactions.AttacksOfOpportunity(creature, direction);
    }

    private const byte EntangledEffect = 6;
    private const int SavingThrow = 12;
    private const int MonsterSpecial = 14;

    private CombatMoveReactions<RoundCreature>? reactions;

    // The free attacks, the guards, the step and the flight (CombatMoveReactions).
    private CombatMoveReactions<RoundCreature> Reactions => reactions ??= new(creatures, Targets, movement, this, random);

    public void MoveCreature(RoundCreature creature) => Reactions.MoveCreature(creature);

    bool IMoveReactionServices<RoundCreature>.IsEntangled(RoundCreature creature) =>
        creature.Character.Effects.Any(effect => effect.Id == EntangledEffect);

    bool IMoveReactionServices<RoundCreature>.HasNoFirstAttack(RoundCreature creature) => creature.Character.Combat.AttackRate == 0;

    // Without the ITEMS table nothing can be attacked with, so no free attack is made.
    void IMoveReactionServices<RoundCreature>.MeleeAttack(RoundCreature attacker, RoundCreature defender, bool fromBehind) =>
        Attacks?.MakeAttack(attacker, defender, fromBehind, null);

    void IMoveReactionServices<RoundCreature>.ReactionAttack(RoundCreature attacker)
    {
        ShowTurn = true;
        Cues.Panel(attacker);
    }

    void IMoveReactionServices<RoundCreature>.ReactionDone(RoundCreature mover) => Cues.Panel(mover);

    // cbtacts.pas:561, gdconsts.pas:1085.
    void IMoveReactionServices<RoundCreature>.EscapeBlocked() =>
        Cues.Add(new CombatCue(null, "escape is blocked", false, false, true, BottomLine: true));

    void IMoveReactionServices<RoundCreature>.GetAway(RoundCreature creature) => Surrender(creature, CreatureStatus.Running);

    void IMoveReactionServices<RoundCreature>.Stepped(RoundCreature creature, int fromX, int fromY)
    {
        // A step that is not drawn is still heard, so it is kept too.
        MoveSteps.Add(new MoveStep(creature, fromX, fromY, creature.X, creature.Y, creature.Character.Combat.QuickFight != 0, ShowTurn));
        Present?.Invoke();
    }

    // fxengine.pas:515-586 ConsiderTerrainEffects(creature, 1).
    /// <summary>FxEngine.ConsiderTerrainEffects(creature, terrain): 0 at the start of a turn's upkeep, 1 after a step.</summary>
    public void TerrainEffectsAt(RoundCreature creature, byte terrain) => TerrainFx.Consider(creature, terrain);

    public void ConsiderTerrainEffectsAfterStep(RoundCreature creature) => TerrainFx.Consider(creature, 1);

    // ITerrainEffectServices. Without the ITEMS table the statistics are not worked out again.
    public AiProbe ProbeOwnCells(RoundCreature creature) => movement.Probe(creature, 8);

    byte ITerrainEffectServices<RoundCreature>.UndeadLevel(RoundCreature creature) =>
        unchecked((byte)creature.Character.Combat.LevelUndead);

    void IGoldBoxEffectHost<RoundCreature>.RecalcStats(RoundCreature creature) => RecalcStats(creature);

    BaseItemTable? IEffectServices.ItemTable => table;

    IEnumerable<RoundCreature> IEffectServices.Creatures => creatures;

    byte IRobeMoonSource.RobeMoonPhase(byte robeOrder) => robeMoonPhase?.Invoke(robeOrder) ?? 0;

    public void RecalcStats(RoundCreature creature)
    {
        if (table is not null)
        {
            CharacterStats.Recalculate(creature.Character, table, partyMoveModifier);
        }
    }

    // CharHlp.RemoveSpell (charhlp.pas:111-): the spell is marked used in the creature's memory.
    public void RemoveSpell(RoundCreature creature, byte spell) =>
        CharacterRules.RemoveSpell(creature.Character, spell);

    // combatai.pas:410 FxEngine.TriggerEffectsWithCondition(MONSTER_SPECIAL, creature).
    public void TriggerMonsterSpecial(RoundCreature creature) => Effects.Trigger(MonsterSpecial, creature);

    // combatai.pas:411: CharHlp.BandageDying(True).
    public bool BandageDyingForAi() => Map.BandageDying(true);

    public byte WeaponRange(RoundCreature creature) => Attacks?.WeaponRange(creature) ?? 1;

    public bool CanTarget(RoundCreature creature, RoundCreature target) => Targets.CanTarget(creature, target, false);

    /// <summary>pathing.pas:WalkLine to a cell (the aim cursor).</summary>
    public bool WalkLine(RoundCreature creature, int x, int y, ref ushort distance) =>
        movement.WalkLine(creature, x, y, ref distance);

    /// <summary>cbtacts.pas:CanTarget(attacker, target, 1): allies may be targeted.</summary>
    public bool CanTargetAllowingAllies(RoundCreature creature, RoundCreature target) => Targets.CanTarget(creature, target, true);

    /// <summary>GDVars.downed: the creatures lying on the arena.</summary>
    public IReadOnlyList<DownedBody> Downed => state.Downed;

    public bool WalkLine(RoundCreature creature, RoundCreature target, ref ushort distance) =>
        movement.WalkLine(creature, target, ref distance);

    public int CountTargets(RoundCreature creature, byte range) => Targets.CountTargets(creature, range, false);

    public RoundCreature TargetAt(int pick) =>
        Targets.TargetIndices[pick - 1] ?? throw new InvalidOperationException("The target was struck out of the list.");

    public byte Distance(RoundCreature creature, RoundCreature target) => Targets.Distance(creature, target);

    // combatai.pas:461-463: the view is kept within two cells of the attacker's cell toward the target.
    public void ScrollViewToward(RoundCreature creature, RoundCreature target)
    {
        var toward = CombatGeometry.DirectionToward(creature.X, creature.Y, target.X, target.Y);
        var (x, y) = CombatScroll.Beside(creature.X, creature.Y, toward);
        Cues.Focus(x, y, 2, 2);
    }

    // DECIDED (user, 2026-12-23, Fix; CH-D2): DKK's cbtacts.pas never sets the sweep budget, so its SweepAttack never fired; the budget is now set at
    // the start of each turn as in CoK, and this runs the sweep.
    public bool SweepAttack(RoundCreature creature, RoundCreature target) => Attacks is not null && Special.SweepAttack(creature, target);

    public void NoteAttackDirection(RoundCreature creature, RoundCreature target) =>
        AttackFacing.Note(creature, target);

    // Without the ITEMS table the attack is not made and the creature's actions end.
    public bool MakeAttack(RoundCreature creature, RoundCreature target, bool ranged) =>
        Attacks?.MakeComputerAttack(creature, target, ranged) ?? CombatAi.EndActions(creature);

    public bool MakeManualAttack(RoundCreature creature, RoundCreature target) =>
        Attacks?.MakePlayerAttack(creature, target) ?? CombatAi.EndActions(creature);

    /// <summary>The creatures that took their second pose (an attack or a spell) since the screen last asked.</summary>
    public List<RoundCreature> Posed { get; } = [];

    private void Pose(RoundCreature creature)
    {
        Posed.Add(creature);
        Present?.Invoke();
    }

    void IAttackServices<RoundCreature, Item>.ShowPose(RoundCreature attacker) => Pose(attacker);

    void IAttackServices<RoundCreature, Item>.AttackReported() => Cues.ClearWindow();

    void IAttackServices<RoundCreature, Item>.SpellLost(RoundCreature defender) =>
        ((ICombatMessages<RoundCreature>)Cues).SpellLost(defender, DeathKnightsOfKrynn.Core.Combat.CombatMessageText.LostSpell);

    private Action? present;

    /// <summary>Set by a screen that shows each thing as it happens: called after each step, pose, missile and message.</summary>
    public Action? Present
    {
        get => present;
        set => Cues.Added = present = value;
    }

    private void Fly(MissileFlight flight)
    {
        Flights.Add(flight);
        Present?.Invoke();
    }

    // ICreatureEquipmentHost: the bottom line and the redraw are not ported.
    int ICreatureEquipmentHost.CountAdjacentTargets(RoundCreature creature) => Targets.CountTargets(creature, 1, false);

    void ICreatureEquipmentHost.ToggleItemEffect(RoundCreature creature, Item item, bool equipping) =>
        Effects.ToggleItemEffect(creature, item, equipping);

    void ICreatureEquipmentHost.PrintBottomLine(string message)
    {
    }

    bool ICreatureEquipmentHost.InCombat => state.InCombat;

    public byte AdjustMoveAttackRate(RoundCreature creature, byte rate) => Effects.AdjustMoveAttackRate(creature, rate);

    // cbtacts.pas:RecalcAttacksLeft.
    void ICreatureEquipmentHost.RecalcAttacksLeft(RoundCreature creature)
    {
        if (table is not null)
        {
            AttackRates.RecalcAttacksLeft(creature, table, state.RoundNumber, AdjustMoveAttackRate);
        }
    }

    void ICreatureEquipmentHost.PrintCreatureInfo(RoundCreature creature)
    {
    }

    // IAttackServices: the effects engine, the zone's modifiers and the displays are not ported.
    // The weapon damage conditions (4 and 5) work on the attack's damage, which the resolver keeps.
    void IAttackServices<RoundCreature, Item>.TriggerEffects(RoundCreature creature, int condition)
    {
        if (condition is 4 or 5 && attackResolver is { } resolver)
        {
            Effects.State.CurrentDamage = (byte)Math.Clamp(resolver.CurrentDamage, 0, 255);
            Effects.Trigger(condition, creature);
            resolver.CurrentDamage = Effects.State.CurrentDamage;
            return;
        }

        Effects.Trigger(condition, creature);
    }

    RoundCreature? IAttackServices<RoundCreature, Item>.SetCurrentCreature(RoundCreature? creature)
    {
        var previous = Effects.State.CurrentCreature;
        Effects.State.CurrentCreature = creature;
        return previous;
    }

    void IAttackServices<RoundCreature, Item>.RemoveInvisibility(RoundCreature creature) => Effects.RemoveInvisibility(creature);

    void IAttackServices<RoundCreature, Item>.RemoveEffectsAtZeroHitPoints(RoundCreature creature) => Effects.RemoveEffectsAtZeroHitPoints(creature);

    // IEffectServices.
    public IEnumerable<RoundCreature> Party => creatures;

    // CharHlp.GetCasterLevel for GDVars.currentCharacter. SOURCE DEFECT (C# requirement): with no current character the source
    // reads nil; 6 stands in, which it gives a character with no casting class.
    public byte CasterLevel(byte spell) => Effects.State.CurrentCreature is { } caster
        ? CharacterRules.GetCasterLevel(caster.Character, spell, robeMoonPhase?.Invoke(caster.Character.Identity.RobeOrder) ?? 0,
            Effects.State.UsingItem)
        : (byte)6;

    // SOURCE DEFECT (C# requirement): GDConsts.spellTable[spell].saveType for a spell outside the table (0 or past 114) reads
    // memory outside it; 0 stands in (it is not type 4).
    public byte SpellSaveType(byte spell) => SpellTable.Get(spell)?.SaveType ?? 0;

    public byte WeaponPlus(RoundCreature creature) =>
        table is not null && DeathKnightsSlots.Of(creature.Character, table)[0] is { } weapon ? unchecked((byte)weapon.Plus) : (byte)0;

    void IEffectHost<RoundCreature>.InflictDamage(RoundCreature creature, byte damage) =>
        AttackResolver.InflictDamage(creature, damage, state.InCombat, ((IAttackServices)this).TeamMemberDown);

    // The engine has printed the message; CbtMap.CreatureDowned prints nothing itself.
    // PORT DEFECT: outside a fight cbtmap.pas:CreatureDowned sounds the downed cue and pauses (548-550); the port sounds it without the
    // pause.
    void IEffectHost<RoundCreature>.CreatureDowned(RoundCreature creature)
    {
        if (!state.InCombat)
        {
            DownedOutsideFight?.Invoke();
            return;
        }
        Fall(creature);
    }

    void IEffectHost<RoundCreature>.RemoveSpell(RoundCreature creature, byte spell) => RemoveSpell(creature, spell);

    public DamagingWeaponInfo? FindDamagingWeapon(RoundCreature creature)
    {
        if (table is null || DeathKnightsSlots.Of(creature.Character, table)[0] is not { } held)
        {
            return null;
        }

        // effhndlr.pas:1087-1100: the ranged item when FindDamagingRangedWeapon finds one, else the readied weapon.
        var item = RangedWeapons.FindDamagingRangedWeapon(creature.Character, table, out var selected) && selected is not null
            ? selected
            : held;
        return new DamagingWeaponInfo(item.Plus, table[item.Type].WeaponClass);
    }

    void IAttackServices<RoundCreature, Item>.RemoveSpell(RoundCreature creature, byte spell) => RemoveSpell(creature, spell);

    sbyte IAttackServices<RoundCreature, Item>.PartyThac0Modifier => partyThac0Modifier;

    sbyte IAttackServices<RoundCreature, Item>.MonsterThac0Modifier => monsterThac0Modifier;

    // GDVars.teamCount: the loop counts the teams again at the end of every round (CombatLoop.CountTeams).
    // The count that falls during a turn is not kept: every reader here (EnemyTeamCount) counts the enabled creatures when it asks.
    void IAttackServices<RoundCreature, Item>.TeamMemberDown(int side)
    {
    }

    // cbtacts.pas:902-908 (DKK): CbtMap.CombatIconVisible(creature, 0).
    bool IAttackServices<RoundCreature, Item>.IconVisible(RoundCreature creature) => Map.CombatIconVisible(creature, false);

    // Immunity flag 8 hides the dying and killed lines (cbtacts.pas:381, DKK); the fall comes under them (392-393).
    void IAttackServices<RoundCreature, Item>.CreatureDowned(RoundCreature creature)
    {
        Report.GoesDown(creature, (creature.Character.Identity.ImmunityFlags & 0x08) != 0);
        Fall(creature);
    }

    private AttackReport<RoundCreature>? report;

    private AttackReport<RoundCreature> Report =>
        report ??= new(Cues, new AttackSounds(SoundCommands.Hit, SoundCommands.Damage, SoundCommands.Downed));

    private void Fall(RoundCreature creature) => Report.Fall(creature, Map);

    // cbtacts.pas:AnimateMissile: the flight is planned here and played by the screen.
    void IAttackServices<RoundCreature, Item>.AnimateMissile(RoundCreature attacker, RoundCreature defender, Item weapon)
    {
        if (MissileFlight.Plan(weapon.Type, attacker, defender) is { } flight)
        {
            Fly(flight);
        }
    }

    /// <summary>GDVars.showTurn; a move the player makes is drawn by its own menu, so the manual actions clear it.</summary>
    public bool ShowTurn { get; set; }

    /// <summary>The creature whose turn began and is shown (combat.pas:254, cursor True), until the screen takes it.</summary>
    public RoundCreature? TurnCursor { get; set; }

    /// <summary>The steps made, and to be shown (GDVars.showTurn), since the screen last asked.</summary>
    public List<MoveStep> MoveSteps { get; } = [];

    /// <summary>The messages and flashes of the effects, to be shown (charhlp.pas:PrintCreatureMessage, PrintNameStringAnim).</summary>
    public CombatCueLog Cues { get; } = new();

    /// <summary>The missile flights made since the screen last asked.</summary>
    public List<MissileFlight> Flights { get; } = [];

    void IGoldBoxEffectHost<RoundCreature>.ShowImmolation(RoundCreature creature) =>
        Fly(MissileFlight.PlanImmolation(creature.X, creature.Y));

    void IAttackServices<RoundCreature, Item>.ShowAttack(RoundCreature attacker, RoundCreature defender, int manner, byte shownDamage, bool hit) =>
        Report.Attack(attacker, defender, manner, shownDamage, hit);

    private static int Team(RoundCreature creature) => creature.Character.Combat.Side == PlayerSide ? 0 : 1;
}
