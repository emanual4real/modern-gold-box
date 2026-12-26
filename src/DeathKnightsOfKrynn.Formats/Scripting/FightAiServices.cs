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
    Func<byte, byte>? robeMoonPhase = null) : ICombatAiServices, ICreatureEquipmentHost, IAttackServices, ITerrainEffectServices,
    IEffectServices
{
    private readonly TargetFinder targetFinder = new(state.Arena, creatures, random, new NoTargetVeto()) { YellTarget = () => null };
    private readonly CombatRolls rolls = new(random);
    private EffectEngine? effects;
    private TerrainEffects? terrainEffects;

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

    private TerrainEffects TerrainFx => terrainEffects ??= new TerrainEffects(this, rolls, Effects);
    private readonly CombatMovement movement = new(state.Arena, creatures);
    private CombatMap? map;

    /// <summary>The combat map rules (cbtmap.pas): slots, cells, clouds and bodies.</summary>
    public CombatMap Map => map ??= new CombatMap(state, creatures, movement, IsNotPcNpc);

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
        Message = (creature, text, pause) => Cues.Cues.Add(new CombatCue(creature, text, false, false, pause)),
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
            Posed = Posed.Add,
            Flew = FlightPlanned,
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
        Flew = FlightPlanned,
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
    // PORT DEFECT: the source reads the keyboard at this moment; the screen records the space bar (CombatState.ReleaseRequested) and the next check takes it,
    // because the computer's turn is played in one piece and shown afterwards. The screen handles its '2' (magic on or off) key.
    // Unimplemented: its '-' (victory cheat) key.
    public bool CheckKeystroke(RoundCreature creature)
    {
        if (!TakeRelease())
        {
            return false;
        }
        if (creature.Character.Combat.QuickFight == 0)
        {
            creature.Initiative = 20;
            return true;
        }
        return false;
    }

    /// <summary>Takes a recorded space bar, if there is one: every player character is the player's again.</summary>
    public bool TakeRelease()
    {
        if (!state.ReleaseRequested)
        {
            return false;
        }
        state.ReleaseRequested = false;
        foreach (var other in creatures.Where(c => c.Character.Identity.Npc < 128 && c.Character.Status != CreatureStatus.Animated))
        {
            other.Character.Combat.QuickFight = 0;
        }
        return true;
    }

    public void ClearMessages()
    {
    }

    public void PrintPanic(RoundCreature creature)
    {
    }

    public void PrintForcedToFlee(RoundCreature creature)
    {
    }

    public void PrintGuarding()
    {
    }

    public void CastSpell(RoundCreature creature)
    {
    }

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

    // viewchar.pas:UseItem (781-830) for a computer creature: the spell is cast through the item, which is spent when the cast is done.
    // Unimplemented: the "Item:" line and the combat interface (viewchar.pas:785-787, 817-820).
    public void UseItem(RoundCreature creature, int itemIndex)
    {
        var spell = ItemUseRules.EffectSpell(creature.Character.Items[itemIndex]);
        Effects.State.CurrentCreature = creature;
        Effects.State.UsingItem = true;
        try
        {
            if (Caster.CastSpell(spell, true, true, () => Spells.SelectCombatTargets(spell, true), () => false, () => { }, () => false))
            {
                ItemUseRules.Spend(creature.Character, itemIndex, spell);
            }
        }
        finally
        {
            Effects.State.UsingItem = false;
        }
    }

    public byte SpellAiPriority(byte spell) => SpellTable.Get(spell)?.AiPriority ?? 0;

    public bool CastSpellCombat(RoundCreature creature, byte spell) => Spells.CastSpellCombat(spell, true);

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
        table is null ? null : EquippedSlots.Of(creature.Character, table)[0];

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

    // combatai.pas:555-562: GDVars.moraleValue is set, the MORALE_CHECK effects (Bless adds 5, Charm makes it 100) run on it, and
    // what is left is the morale.
    public byte AdjustMorale(RoundCreature creature, byte morale)
    {
        Effects.State.MoraleValue = morale;
        Effects.Trigger(MoraleCheck, creature);
        return Effects.State.MoraleValue;
    }

    // cbtacts.pas:1363-1380: the highest of the enabled enemies' movement, each RecalcMovement div 2.
    public byte HighestEnemyMovement(RoundCreature creature)
    {
        byte highest = 0;
        foreach (var other in creatures)
        {
            if (Team(other) != Team(creature) && other.Character.Enabled)
            {
                var movement = (byte)(RecalcMovement(other) / 2);
                if (movement > highest)
                {
                    highest = movement;
                }
            }
        }

        return highest;
    }

    // Without the ITEMS table the character's own movement is doubled, as the last line of RecalcMovement does.
    public byte RecalcMovement(RoundCreature creature) => table is null
        ? (byte)Math.Min(255, creature.Character.Combat.CurrentMovement * 2)
        : CharacterMovement.Recalculate(creature.Character, table, partyMoveModifier);

    // effhndlr/fxengine.pas:PutOutOfPlayWithStatus (704-722) without the display and the arena upkeep.
    // Unimplemented: the map view and FxEngine.RemoveEffectsHp0.
    public void Surrender(RoundCreature creature, CreatureStatus status)
    {
        if (!creature.Character.Enabled)
        {
            return;
        }

        // fxengine.pas:717: arenaLoc[slot].size := 0, so the creature leaves the arena.
        creature.IconSize = 0;
        creature.Character.Enabled = false;
        creature.Character.Status = status;
        creature.Character.HitPoints = status == CreatureStatus.Running
                ? creature.Character.HitPoints
                : creature.Character.HitPoints.With(_w => { _w.Current = 0; });
        CombatAi.EndActions(creature);
    }

    // GDVars.mapState.facing: the party's facing on the map, 0, 2, 4 or 6 for north, east, south, west.
    public int MapFacing => mapFacing;

    public AiProbe Probe(RoundCreature creature, int direction) => movement.Probe(creature, direction);

    // fxengine.pas:RollSavingThrow(creature, 0, 0); the moon table is the machine's, or none (a mage of a robe order then reads 0).
    public bool RollSavingThrow(RoundCreature creature) => RollSavingThrow(creature, 0);

    // fxengine.pas:631-663: the effects of condition 12 (SAVING_THROW) change the total, on the creature the throw is for.
    public bool RollSavingThrow(RoundCreature creature, byte modifier) => RollSavingThrow(creature, 0, modifier);

    bool IKrynnEffectHost<RoundCreature>.RollSavingThrow(RoundCreature creature, byte saveType, byte modifier) =>
        RollSavingThrow(creature, saveType, modifier);

    private bool RollSavingThrow(RoundCreature creature, byte saveType, byte modifier) =>
        EffectSavingThrows.Roll(Effects, creature, creature.Character, saveType, modifier, this);

    public void ShowMovePrompt(int steps)
    {
    }

    public bool HasEquipped(RoundCreature creature, int slot) =>
        table is not null && EquippedSlots.Of(creature.Character, table)[slot] is not null;

    // DECIDED (user, 2026-12-23, Keep; the source's unset or out-of-range read gets a defined result in C#): charhlp.pas (DirTowardTarget) reads the cell of a nil target through CombatSlot, which finds no slot and
    // leaves arenaLoc[0], never set. C# has no such read; a missing target is taken to stand on cell (0, 0).
    public byte DirectionToward(RoundCreature creature, RoundCreature? target) =>
        target is null
            ? CombatDirections.DirTowardTarget(creature.X, creature.Y, 0, 0)
            : CombatDirections.DirTowardTarget(creature, target);

    // cbtacts.pas:541-562 AttemptFlee: with no enemy in reach the creature gets away; otherwise when the fastest enemy is slower
    // than it, or as fast and a die of two comes up 1. Getting away puts it out of play as Running; either way its actions end.
    // Unimplemented: the "escape blocked" bottom line (CharHlp.PrintBottomLine).
    public bool AttemptFlee(RoundCreature creature)
    {
        var escaped = false;
        if (Targets.CountTargets(creature, 255, false) == 0)
        {
            escaped = true;
        }
        else
        {
            var own = (byte)(RecalcMovement(creature) / 2);
            var enemy = HighestEnemyMovement(creature);
            escaped = enemy < own || (enemy == own && new DiceRoller(random).Roll(1, 2) == 1);
        }

        if (escaped)
        {
            Surrender(creature, CreatureStatus.Running);
        }

        return CombatAi.EndActions(creature);
    }

    // combatai.pas:367-372: GDVars.showTurn, CbtMap.SetCreatureFacing (which always writes combat.direction) and
    // CbtActs.AttacksOfOpportunity in the new facing.
    public void BeginStep(RoundCreature creature, int direction, bool movementOption)
    {
        // combatai.pas:367-369: GDVars.showTurn, which decides whether the move is drawn.
        ShowTurn = movementOption || Map.CombatIconVisible(creature, false) || Team(creature) == 0;
        creature.Facing = (ModernGoldBox.Core.GridDirection)direction;
        AttacksOfOpportunity(creature, direction);
    }

    private const byte EntangledEffect = 6;
    private const int SavingThrow = 12;
    private const int MonsterSpecial = 14;
    private const int MoraleCheck = 17;

    // cbtacts.pas:474-558 AttacksOfOpportunity: each adjacent enemy that is neither helpless, panicked nor entangled and that
    // the step takes the creature out of reach of gets a free attack from behind on it.
    // Unimplemented: the display (combatInfoDirty, showTurn, CombatPrintCreatureInfo). Without the ITEMS table nothing can be
    // attacked with, so no free attack is made.
    private void AttacksOfOpportunity(RoundCreature creature, int direction)
    {
        var count = Targets.CountTargets(creature, 1, false);
        var candidates = new List<RoundCreature?>();
        for (var scan = 0; scan < count; scan++)
        {
            if (Targets.TargetIndices[scan] is { } foe && !IsHelpless(foe) && !foe.Panicked &&
                !foe.Character.Effects.Any(effect => effect.Id == EntangledEffect))
            {
                candidates.Add(foe);
            }
        }

        // A foe still adjacent from the cell the step reaches is not being left, so it gets no free attack.
        var (dx, dy) = CombatMovement.Delta(direction);
        creature.X += dx;
        creature.Y += dy;
        Targets.CountTargets(creature, 1, false);
        creature.X -= dx;
        creature.Y -= dy;
        for (var index = 0; index < candidates.Count; index++)
        {
            if (Targets.TargetIndices.Any(still => ReferenceEquals(still, candidates[index])))
            {
                candidates[index] = null;
            }
        }

        foreach (var attacker in candidates)
        {
            if (attacker is null || !creature.Character.Enabled)
            {
                continue;
            }

            if (!Targets.CanTarget(attacker, creature, false) ||
                (HasRangedWeapon(attacker) && !HasThrowableWeapon(attacker)))
            {
                continue;
            }

            for (var scan = (int)attacker.Facing + 6; scan <= (int)attacker.Facing + 10; scan++)
            {
                if (attacker.Initiative > 0 || attacker.AttacksTaken == 0 ||
                    GridDirectionPolicy.IsToward(
                        new GridPoint(attacker.X, attacker.Y),
                        new GridPoint(creature.X, creature.Y),
                        (ModernGoldBox.Core.GridDirection)(scan % 8)))
                {
                    FreeAttack(attacker, creature);
                    break;
                }
            }
        }
    }

    // cbtacts.pas:507-529: the attacker uses the attack form that has attacks left (the second when it has no attack rate
    // or both have), makes the attack from behind and gets its target back.
    private void FreeAttack(RoundCreature attacker, RoundCreature creature)
    {
        if (Attacks is not { } resolver)
        {
            return;
        }

        var phase = attacker.Character.Combat.AttackRate == 0 ? 2 : 1;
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
        resolver.MakeAttack(attacker, creature, true, null);
        attacker.Target = saved;
    }

    // cbtacts.pas:425-472 CombatMoveCreature in its facing: the step, then GuardersAttack, then the helpless end the move.
    public void MoveCreature(RoundCreature creature)
    {
        var (fromX, fromY) = (creature.X, creature.Y);
        movement.Step(creature, (int)creature.Facing);
        if (ShowTurn)
        {
            // cbtacts.pas:CombatMoveCreature draws a step when it is made, after the attacks and messages that came before it.
            EndPart();
            MoveSteps.Add(new MoveStep(creature, fromX, fromY, creature.X, creature.Y, creature.Character.Combat.QuickFight != 0));
        }
        GuardersAttack(creature);
        if (!creature.Character.Enabled || IsHelpless(creature))
        {
            creature.Movement = 0;
        }
    }

    // cbtacts.pas:402-423 GuardersAttack: each adjacent enemy that is guarding and not helpless spends its guard on a free
    // attack on the mover, while the mover stays up.
    // Unimplemented: the scroll of the view to the mover.
    private void GuardersAttack(RoundCreature creature)
    {
        var count = Targets.CountTargets(creature, 1, false);
        for (var index = 0; index < count; index++)
        {
            if (!creature.Character.Enabled)
            {
                continue;
            }

            if (Targets.TargetIndices[index] is not { } guarder || !guarder.Guarding || IsHelpless(guarder))
            {
                continue;
            }

            guarder.Guarding = false;
            NoteAttackDirection(guarder, creature);
            MakeAttack(guarder, creature, false);
        }
    }

    // fxengine.pas:515-586 ConsiderTerrainEffects(creature, 1).
    /// <summary>FxEngine.ConsiderTerrainEffects(creature, terrain): 0 at the start of a turn's upkeep, 1 after a step.</summary>
    public void TerrainEffectsAt(RoundCreature creature, byte terrain) => TerrainFx.Consider(creature, terrain);

    public void ConsiderTerrainEffectsAfterStep(RoundCreature creature) => TerrainFx.Consider(creature, 1);

    // ITerrainEffectServices. Without the ITEMS table the statistics are not worked out again.
    public AiProbe ProbeOwnCells(RoundCreature creature) => movement.Probe(creature, 8);

    void IKrynnEffectHost<RoundCreature>.RecalcStats(RoundCreature creature) => RecalcStats(creature);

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

    public byte WeaponRange(RoundCreature creature)
    {
        if (table is null || EquippedSlots.Of(creature.Character, table)[0] is not { } weapon)
        {
            return 1;
        }

        return table[weapon.Type].Range;
    }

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

    public void ScrollViewToward(RoundCreature creature, RoundCreature target)
    {
    }

    // DECIDED (user, 2026-12-23, Fix; CH-D2): DKK's cbtacts.pas never sets the sweep budget, so its SweepAttack never fired; the budget is now set at
    // the start of each turn as in CoK, and this runs the sweep.
    public bool SweepAttack(RoundCreature creature, RoundCreature target) => Attacks is not null && Special.SweepAttack(creature, target);

    public void NoteAttackDirection(RoundCreature creature, RoundCreature target) =>
        AttackFacing.Note(creature, target);

    // combatai.pas:468-474: a shooter passes the weapon FindDamagingRangedWeapon finds (weaponItem is absolute weapon, line 398), whose flight
    // is shown and whose quantity the attack uses up; <paramref name="ranged"/> is false for none, and for a thrown weapon at point-blank range.
    // Without the ITEMS table the attack is not made and the creature's actions end.
    public bool MakeAttack(RoundCreature creature, RoundCreature target, bool ranged)
    {
        Item? weapon = null;
        if (ranged && table is not null)
        {
            RangedWeapons.FindDamagingRangedWeapon(creature.Character, table, out weapon);
        }
        return MakeAttack(creature, target, weapon);
    }

    /// <summary>
    /// cbtacts.pas:1488-1493 (AimTargetMenu, attack mode): the attack a player makes. The ranged weapon FindDamagingRangedWeapon finds (the thrown
    /// weapon itself, or its arrows or quarrels) is passed to MakeAttack, unless a throwable weapon is used at point-blank range; it is the item
    /// whose flight is shown (AnimateMissile) and whose quantity the attack uses up.
    /// </summary>
    public bool MakeManualAttack(RoundCreature creature, RoundCreature target)
    {
        Item? selected = null;
        if (table is not null && RangedWeapons.HasRangedWeapon(creature.Character, table)
            && RangedWeapons.FindDamagingRangedWeapon(creature.Character, table, out selected)
            && RangedWeapons.HasThrowableWeapon(creature.Character, table)
            && Targets.Distance(creature, target) == 1)
        {
            selected = null;
        }
        return MakeAttack(creature, target, selected);
    }

    private bool MakeAttack(RoundCreature creature, RoundCreature target, Item? weapon)
    {
        var done = Attacks?.MakeAttack(creature, target, false, weapon) ?? CombatAi.EndActions(creature);
        // cbtacts.pas:911: the attacker takes its second pose (SetCreatureFacing(attacker, direction, 1, 0)); the screen shows it.
        if (Attacks is not null)
        {
            Posed.Add(creature);
        }

        return done;
    }

    /// <summary>The creatures that took their second pose (an attack or a spell) since the screen last asked.</summary>
    public List<RoundCreature> Posed { get; } = [];

    // ICreatureEquipmentHost: the bottom line and the redraw are not ported.
    int ICreatureEquipmentHost.CountAdjacentTargets(RoundCreature creature) => Targets.CountTargets(creature, 1, false);

    void ICreatureEquipmentHost.ToggleItemEffect(RoundCreature creature, Item item, bool equipping) =>
        Effects.ToggleItemEffect(creature, item, equipping);

    void ICreatureEquipmentHost.PrintBottomLine(string message)
    {
    }

    bool ICreatureEquipmentHost.InCombat => state.InCombat;

    // c_cond.pas: MOVE_ATTACK_RATE (SpellCaster.MoveAttackRate).
    private const int MoveAttackRateCondition = 18;

    /// <summary>cbtacts.pas:565-598: GDVars.adjustedAttackRate is the rate, the MOVE_ATTACK_RATE effects change it, and the result is read back.</summary>
    public byte AdjustMoveAttackRate(RoundCreature creature, byte rate)
    {
        Effects.State.AdjustedAttackRate = rate;
        Effects.Trigger(MoveAttackRateCondition, creature);
        return Effects.State.AdjustedAttackRate;
    }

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
    public IEnumerable<RoundCreature> Party =>
        state.Combatants.Count == creatures.Count
            ? creatures.Where((_, index) => state.Combatants[index].IsPartyMember)
            : creatures.Where(creature => creature.Character.Combat.Side == PlayerSide);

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
        table is not null && EquippedSlots.Of(creature.Character, table)[0] is { } weapon ? unchecked((byte)weapon.Plus) : (byte)0;

    public IReadOnlyList<RoundCreature> BuildTargetList(RoundCreature seeker, byte range) =>
        [.. Targets.BuildTargetList(seeker, range).Select(entry => entry.Target)];

    void IEffectHost<RoundCreature>.InflictDamage(RoundCreature creature, byte damage) =>
        AttackResolver.InflictDamage(creature, damage, state.InCombat, ((IAttackServices)this).TeamMemberDown);

    // The engine has printed the message; CbtMap.CreatureDowned prints nothing itself.
    void IEffectHost<RoundCreature>.CreatureDowned(RoundCreature creature) => Fall(creature);

    void IEffectHost<RoundCreature>.RemoveSpell(RoundCreature creature, byte spell) => RemoveSpell(creature, spell);

    public DamagingWeaponInfo? FindDamagingWeapon(RoundCreature creature)
    {
        if (table is null || EquippedSlots.Of(creature.Character, table)[0] is not { } held)
        {
            return null;
        }

        // effhndlr.pas:1087-1100: the ranged item when FindDamagingRangedWeapon finds one, else the readied weapon.
        var item = RangedWeapons.FindDamagingRangedWeapon(creature.Character, table, out var selected) && selected is not null
            ? selected
            : held;
        return new DamagingWeaponInfo(item.Plus, table[item.Type].WeaponClass);
    }

    byte IKrynnEffectHost<RoundCreature>.Distance(RoundCreature creature, RoundCreature? target) => Targets.Distance(creature, target);

    public bool InRange(RoundCreature carrier, byte range, RoundCreature creature) =>
        Targets.BuildTargetList(carrier, range).Any(entry => ReferenceEquals(entry.Target, creature));

    void IAttackServices<RoundCreature, Item>.RemoveSpell(RoundCreature creature, byte spell) => RemoveSpell(creature, spell);

    sbyte IAttackServices<RoundCreature, Item>.PartyThac0Modifier => partyThac0Modifier;

    sbyte IAttackServices<RoundCreature, Item>.MonsterThac0Modifier => monsterThac0Modifier;

    // GDVars.teamCount: the loop counts the teams again at the end of every round (CombatLoop.CountTeams).
    // The count that falls during a turn is not kept: every reader here (EnemyTeamCount) counts the enabled creatures when it asks.
    void IAttackServices<RoundCreature, Item>.TeamMemberDown(int side)
    {
    }

    // Unimplemented: CbtMap.CombatIconVisible; the view is not ported, so every icon counts as in view.
    bool IAttackServices<RoundCreature, Item>.IconVisible(RoundCreature creature) => true;

    // cbtmap.pas:549, 561: the fall of a creature sounds as it goes.
    void IAttackServices<RoundCreature, Item>.CreatureDowned(RoundCreature creature)
    {
        Fall(creature);
        // cbtacts.pas:378-388: "goes down" under the attack's message and, for one that is dead, stoned or gone, "is killed" two rows lower.
        // Unimplemented: the dying suffix (cbtacts.pas:383-384).
        Cues.Cues.Add(new CombatCue(creature, "goes down", false, false, false, 0, Row: (byte)Math.Min(attackMessageRow, 19)));
        if ((creature.Character.Identity.ImmunityFlags & 0x08) == 0
            && creature.Character.Status is CreatureStatus.Dead or CreatureStatus.Stoned or CreatureStatus.Gone)
        {
            Cues.Cues.Add(new CombatCue(creature, "is killed", false, false, false, 0, Row: (byte)Math.Min(attackMessageRow + 2, 20)));
        }
    }

    // cbtmap.pas:CreatureDowned (536-575): the sound, and the creature's cell flashing the falling picture; shown with the turn's cues.
    // PORT DEFECT: the source runs this as the creature falls, in the middle of the turn.
    private void Fall(RoundCreature creature)
    {
        var inFight = Map.IsInFight;
        var size = creature.IconSize;
        Map.CreatureDowned(creature);
        Cues.Cues.Add(new CombatCue(inFight ? creature : null, string.Empty, false, false, false, SoundCommands.Downed, Down: inFight, DownSize: size));
    }

    // cbtacts.pas:AnimateMissile: the flight is planned here and played by the screen, which asks for it with the poses.
    void IAttackServices<RoundCreature, Item>.AnimateMissile(RoundCreature attacker, RoundCreature defender, Item weapon)
    {
        if (MissileFlight.Plan(weapon.Type, attacker, defender) is { } flight)
        {
            Flights.Add(flight);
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

    /// <summary>The parts of turns closed by a later step, and to be shown before what the lists above hold.</summary>
    public List<TurnPart> EarlierParts { get; } = [];

    private void EndPart()
    {
        if (Cues.Cues.Count == 0 && Flights.Count == 0 && Posed.Count == 0)
        {
            return;
        }
        EarlierParts.Add(new TurnPart([.. MoveSteps], [.. Posed.Distinct()], [.. Flights], [.. Cues.Cues]));
        MoveSteps.Clear();
        Posed.Clear();
        Flights.Clear();
        Cues.Cues.Clear();
        lastFlight = null;
        cuesAtLastFlight = 0;
    }

    private MissileFlight? lastFlight;
    private int cuesAtLastFlight;

    // magic.pas:1990-1991 (LightningPath) shows each stretch and then strikes the creature it reached, so the cues made since the previous flight
    // belong after that flight, not after the whole spell.
    // PORT DEFECT: the spell is worked out in one step; the cues are grouped by the flight they follow so the screen can show them in the source's order.
    private void FlightPlanned(MissileFlight flight)
    {
        var made = Cues.Cues;
        var from = Math.Min(cuesAtLastFlight, made.Count);
        if (lastFlight is not null && Flights.Contains(lastFlight))
        {
            lastFlight.After.AddRange(made.Skip(from));
            made.RemoveRange(from, made.Count - from);
        }
        Flights.Add(flight);
        lastFlight = flight;
        cuesAtLastFlight = made.Count;
    }

    void IKrynnEffectHost<RoundCreature>.ShowImmolation(RoundCreature creature) =>
        FlightPlanned(MissileFlight.PlanImmolation(creature.X, creature.Y));

    // cbtacts.pas:803, 849 and 864: a hit sounds as it lands, and an attack that hit nothing sounds as damage.
    // cbtacts.pas:ProcessAttackResult (330-370): the attacker's name and what it does, the defender's name, and how the attack went.
    // PORT DEFECT: the source prints these as the attack resolves; they are shown with the turn's other messages once it is done.
    void IAttackServices<RoundCreature, Item>.ShowAttack(RoundCreature attacker, RoundCreature defender, int manner, byte shownDamage, bool hit)
    {
        Cues.Cues.Add(new CombatCue(null, string.Empty, false, false, false, hit ? SoundCommands.Hit : SoundCommands.Damage));
        Cues.Cues.Add(new CombatCue(attacker, manner switch { 2 => "-backstabs-", 3 => "slays helpless", _ => "attacks" }, false, false, false));
        var message = manner == 1 ? "(from behind)" : string.Empty;
        if (hit)
        {
            message = manner == 3
                ? "with one cruel blow"
                : $"{message}Hitting for {shownDamage}{(shownDamage == 1 ? " point " : " points ")} of damage";
        }
        else
        {
            message += "and misses";
        }
        // The defender's name is on row 12 and its message in the box under it, rows 13 to 16 (cbtacts.pas:350-362).
        Cues.Cues.Add(new CombatCue(defender, message, false, false, true, 0, Row: 12, LastRow: 16, ClearFirst: false));
        attackMessageRow = 13 + Math.Min(4, WrappedLines(message, 16));
    }

    // The row after the defender's message (GDVars.currentRow + 1, cbtacts.pas:365).
    private int attackMessageRow = 14;

    private static int WrappedLines(string message, int width)
    {
        var lines = 1;
        var used = 0;
        foreach (var word in message.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (used > 0 && used + 1 + word.Length > width)
            {
                lines++;
                used = word.Length;
            }
            else
            {
                used += (used > 0 ? 1 : 0) + word.Length;
            }
        }
        return lines;
    }

    private static int Team(RoundCreature creature) => creature.Character.Combat.Side == PlayerSide ? 0 : 1;
}
