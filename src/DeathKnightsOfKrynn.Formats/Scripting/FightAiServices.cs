using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The services of <see cref="CombatAi"/> for a fight run by the script machine: what the ported routines can answer
/// (items, equipment, movement, morale and the team counts) and, for the rest, a stand-in that does nothing.
/// </summary>
// Unimplemented: AttacksOfOpportunity (cbtacts.pas:474 on) when a creature steps away from a foe, and the display of the
// move (the view, its scrolling, the step sound). Also not ported: the spell table (PickCastableSpell, CastSpellCombat, CastSpell),
// turning undead (FindTurnUndeadTarget, TurnUndead), the effects engine (RemoveAiEffects, the MORALE_CHECK effects, the
// effects of items), the keyboard (CheckKeystroke), AttemptFlee, the zone's antiMagic flag, Alt-M and the displays.
internal sealed class FightAiServices(
    IReadOnlyList<RoundCreature> creatures,
    CombatState state,
    BaseItemTable? table,
    int undeadCount,
    byte moraleBase,
    byte partyMoveModifier,
    ModernGoldBox.Engine.IRandom random,
    sbyte partyThac0Modifier = 0,
    sbyte monsterThac0Modifier = 0,
    int mapFacing = 0) : ICombatAiServices, ICreatureEquipmentHost, IAttackServices
{
    private readonly TargetFinder targets = new(state.Arena, creatures, random, new NoTargetVeto());
    private readonly CombatMovement movement = new(state.Arena, creatures);
    private AttackResolver? attackResolver;

    /// <summary>
    /// The <see cref="CombatAi"/> these services serve: it keeps the move's state (GDVars.lastMoveDirection and the rest), so
    /// AiMoveAttack runs on it. Set once, after both exist.
    /// </summary>
    public CombatAi? Ai { get; set; }

    // Without the ITEMS table nothing can be attacked with: the resolver needs it.
    private AttackResolver? Attacks => table is null
        ? null
        : attackResolver ??= new AttackResolver(state, targets, table, partyMoveModifier, random, this);

    private const int PlayerSide = 0;

    public int UndeadCount => undeadCount;

    // Unimplemented: zone0^.antiMagic.
    public bool AntiMagic => false;

    // Unimplemented: GDVars.magicOn, which only the Alt-M key sets.
    public bool MagicOn => false;

    public byte HostileHpPercent => (byte)state.HostileHpPercent;

    public byte MoraleBase => moraleBase;

    // GDVars.teamCount[EnemyTeam(creature)]: the enabled creatures of the other side.
    public int EnemyTeamCount(RoundCreature creature) =>
        creatures.Count(other => other.Character.Enabled && Team(other) != Team(creature));

    public bool AcquireTarget(RoundCreature creature, byte range, bool anyReachable, bool dropCurrent, bool allies) =>
        targets.AcquireTarget(creature, range, anyReachable, dropCurrent, allies);

    // Unimplemented: CombatAi.CheckKeystroke; no key is ever pressed.
    public bool CheckKeystroke(RoundCreature creature) => false;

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

    public bool FindTurnUndeadTarget(RoundCreature creature, sbyte best) => false;

    public void TurnUndead(RoundCreature creature)
    {
    }

    public byte PickCastableSpell(RoundCreature creature) => 0;

    public byte SpellAiPriority(byte spell) => 0;

    public bool CastSpellCombat(RoundCreature creature, byte spell) => false;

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

    public bool HasRangedWeapon(RoundCreature creature) =>
        table is not null && RangedWeapons.HasRangedWeapon(creature.Character, table);

    public bool HasThrowableWeapon(RoundCreature creature) =>
        table is not null && RangedWeapons.HasThrowableWeapon(creature.Character, table);

    public bool FindDamagingRangedWeapon(RoundCreature creature) =>
        table is not null && RangedWeapons.FindDamagingRangedWeapon(creature.Character, table, out _);

    // Unimplemented: FxEngine.RemoveAiEffects.
    public void RemoveAiEffects(RoundCreature creature)
    {
    }

    // Unimplemented: the MORALE_CHECK effects (condition 17); the morale is left as it is.
    public byte AdjustMorale(RoundCreature creature, byte morale) => morale;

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
        : CharacterMovement.Recalculate(creature.Character, table, partyMoveModifier).Rate;

    // effhndlr/fxengine.pas:PutOutOfPlayWithStatus (704-722) without the display and the arena upkeep.
    // Unimplemented: the map view, the arena tile and FxEngine.RemoveEffectsHp0.
    public void Surrender(RoundCreature creature, CreatureStatus status)
    {
        if (!creature.Character.Enabled)
        {
            return;
        }

        creature.Character = creature.Character with
        {
            Enabled = false,
            Status = status,
            HitPoints = status == CreatureStatus.Running
                ? creature.Character.HitPoints
                : creature.Character.HitPoints with { Current = 0 },
        };
        CombatAi.EndActions(creature);
    }

    // GDVars.mapState.facing: the party's facing on the map, 0, 2, 4 or 6 for north, east, south, west.
    public int MapFacing => mapFacing;

    public AiProbe Probe(RoundCreature creature, int direction) => movement.Probe(creature, direction);

    public bool RollSavingThrow(RoundCreature creature) => false;

    public void ShowMovePrompt(int steps)
    {
    }

    public bool HasEquipped(RoundCreature creature, int slot) =>
        table is not null && EquippedSlots.Of(creature.Character, table)[slot] is not null;

    // SOURCE DEFECT: charhlp.pas (DirTowardTarget) reads the cell of a nil target through CombatSlot, which finds no slot and
    // leaves arenaLoc[0], never set. C# has no such read; a missing target is taken to stand on cell (0, 0).
    public byte DirectionToward(RoundCreature creature, RoundCreature? target) =>
        target is null
            ? CombatGeometry.DirTowardTarget(creature.X, creature.Y, 0, 0)
            : CombatGeometry.DirTowardTarget(creature, target);

    public bool AttemptFlee(RoundCreature creature) => false;

    // combatai.pas:367-371: GDVars.showTurn, CbtMap.SetCreatureFacing (which always writes combat.direction) and
    // CbtActs.AttacksOfOpportunity.
    // Unimplemented: AttacksOfOpportunity (cbtacts.pas:474 on), so a creature that steps away from a foe is not struck at;
    // showTurn and the scroll of the view.
    public void BeginStep(RoundCreature creature, int direction, bool movementOption) =>
        creature.Facing = (ModernGoldBox.Engine.GridDirection)direction;

    // cbtacts.pas:425-472 CombatMoveCreature in its facing: the step, then GuardersAttack, then the helpless end the move.
    public void MoveCreature(RoundCreature creature)
    {
        movement.Step(creature, (int)creature.Facing);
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
        var count = targets.CountTargets(creature, 1, false);
        for (var index = 0; index < count; index++)
        {
            if (!creature.Character.Enabled)
            {
                continue;
            }

            if (targets.TargetIndices[index] is not { } guarder || !guarder.Guarding || IsHelpless(guarder))
            {
                continue;
            }

            guarder.Guarding = false;
            NoteAttackDirection(guarder, creature);
            MakeAttack(guarder, creature, false);
        }
    }

    public void ConsiderTerrainEffectsAfterStep(RoundCreature creature)
    {
    }

    public void TriggerMonsterSpecial(RoundCreature creature)
    {
    }

    public bool BandageDyingForAi() => false;

    public byte WeaponRange(RoundCreature creature)
    {
        if (table is null || EquippedSlots.Of(creature.Character, table)[0] is not { } weapon)
        {
            return 1;
        }

        return table[weapon.Type].Range;
    }

    public bool CanTarget(RoundCreature creature, RoundCreature target) => targets.CanTarget(creature, target, false);

    public bool WalkLine(RoundCreature creature, RoundCreature target, ref ushort distance) =>
        movement.WalkLine(creature, target, ref distance);

    public int CountTargets(RoundCreature creature, byte range) => targets.CountTargets(creature, range, false);

    public RoundCreature TargetAt(int pick) =>
        targets.TargetIndices[pick - 1] ?? throw new InvalidOperationException("The target was struck out of the list.");

    public byte Distance(RoundCreature creature, RoundCreature target) => targets.Distance(creature, target);

    public void ScrollViewToward(RoundCreature creature, RoundCreature target)
    {
    }

    // SOURCE DEFECT: cbtacts.pas (DKK) SweepAttack needs attacksLeft[1] < combat.sweepTargets, and nothing sets sweepTargets
    // above 0 (cbtacts.pas:870), so no creature ever sweeps (docs/krynn/dkk/charhlp.md).
    public bool SweepAttack(RoundCreature creature, RoundCreature target) => false;

    public void NoteAttackDirection(RoundCreature creature, RoundCreature target) =>
        AttackResolver.NoteAttackDirection(creature, target);

    // SOURCE DEFECT: combatai.pas:468-470 sets weapon to nil after looking for the ranged weapon and so always passes nil, which
    // leaves a shooter's ammunition as it was; the port passes nil as well and ignores <paramref name="ranged"/>.
    // Without the ITEMS table the attack is not made and the creature's actions end.
    public bool MakeAttack(RoundCreature creature, RoundCreature target, bool ranged) =>
        Attacks?.MakeAttack(creature, target, false, null) ?? CombatAi.EndActions(creature);

    // ICreatureEquipmentHost: CharHlp.CountTargets, the item effects, the messages and the redraw are not ported.
    int ICreatureEquipmentHost.CountAdjacentTargets(RoundCreature creature) => targets.CountTargets(creature, 1, false);

    void ICreatureEquipmentHost.ToggleItemEffect(RoundCreature creature, Item item, bool equipping)
    {
    }

    void ICreatureEquipmentHost.PrintBottomLine(string message)
    {
    }

    bool ICreatureEquipmentHost.InCombat => state.InCombat;

    // cbtacts.pas:RecalcAttacksLeft; the MOVE_ATTACK_RATE effects are not ported, so the rate is not adjusted.
    void ICreatureEquipmentHost.RecalcAttacksLeft(RoundCreature creature)
    {
        if (table is not null)
        {
            AttackRates.RecalcAttacksLeft(creature, table, state.RoundNumber, (_, rate) => rate);
        }
    }

    void ICreatureEquipmentHost.PrintCreatureInfo(RoundCreature creature)
    {
    }

    // IAttackServices: the effects engine, the zone's modifiers and the displays are not ported.
    void IAttackServices.TriggerEffects(RoundCreature creature, int condition)
    {
    }

    void IAttackServices.RemoveInvisibility(RoundCreature creature)
    {
    }

    void IAttackServices.RemoveEffectsAtZeroHitPoints(RoundCreature creature)
    {
    }

    void IAttackServices.RemoveSpell(RoundCreature creature, byte spell)
    {
    }

    sbyte IAttackServices.PartyThac0Modifier => partyThac0Modifier;

    sbyte IAttackServices.MonsterThac0Modifier => monsterThac0Modifier;

    // GDVars.teamCount: the loop counts the teams again at the end of every round (CombatLoop.CountTeams).
    // Unimplemented: the count that falls during a turn.
    void IAttackServices.TeamMemberDown(int side)
    {
    }

    // Unimplemented: CbtMap.CombatIconVisible; the view is not ported, so every icon counts as in view.
    bool IAttackServices.IconVisible(RoundCreature creature) => true;

    void IAttackServices.CreatureDowned(RoundCreature creature)
    {
    }

    void IAttackServices.AnimateMissile(RoundCreature attacker, RoundCreature defender, Item weapon)
    {
    }

    void IAttackServices.ShowAttack(RoundCreature attacker, RoundCreature defender, int manner, byte shownDamage, bool hit)
    {
    }

    private static int Team(RoundCreature creature) => creature.Character.Combat.Side == PlayerSide ? 0 : 1;
}
