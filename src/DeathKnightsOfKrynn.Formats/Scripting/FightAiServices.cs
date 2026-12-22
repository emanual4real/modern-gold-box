using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The services of <see cref="CombatAi"/> for a fight run by the script machine: what the ported routines can answer
/// (items, equipment, movement, morale and the team counts) and, for the rest, a stand-in that does nothing.
/// </summary>
// Unimplemented: the arena part of a turn. AcquireTarget (cbtacts.pas) finds no target, so a creature never moves or
// attacks and its turn ends by guarding (combatai.pas:487-493, FinishRound); Probe, CanTarget, WalkLine, CountTargets,
// Distance, DirectionToward, BeginStep, MoveCreature, SweepAttack, NoteAttackDirection and MakeAttack (all arena and
// CbtActs routines) are never reached. Also not ported: the spell table (PickCastableSpell, CastSpellCombat, CastSpell),
// turning undead (FindTurnUndeadTarget, TurnUndead), the effects engine (RemoveAiEffects, the MORALE_CHECK effects, the
// effects of items), the keyboard (CheckKeystroke), AttemptFlee, the zone's antiMagic flag, Alt-M and the displays.
// PORT DEFECT: the source's monster acts on the map (combatai.pas:389-482) and attacks; here it only equips itself,
// takes its morale check and guards. This keeps the fight ending in the party's first turn, as the stand-in does.
internal sealed class FightAiServices(
    IReadOnlyList<RoundCreature> creatures,
    CombatState state,
    BaseItemTable? table,
    int undeadCount,
    byte moraleBase,
    byte partyMoveModifier) : ICombatAiServices, ICreatureEquipmentHost
{
    private const int PlayerSide = 0;
    private static readonly byte[] HelplessEffects = [31, 52, 53];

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

    // Unimplemented: CbtActs.AcquireTarget. No target is ever found.
    public bool AcquireTarget(RoundCreature creature, byte range, bool anyReachable, bool dropCurrent, bool allies) => false;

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

    public bool AiMoveAttack(RoundCreature creature) => CombatAi.EndActions(creature);

    // charhlp.pas:IsHelpless over the effect ids of gdconsts.pas:1550-1551.
    public bool IsHelpless(RoundCreature creature) =>
        creature.Character.Effects.Any(effect => HelplessEffects.Contains(effect.Id));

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

    public int MapFacing => 0;

    public AiProbe Probe(RoundCreature creature, int direction) => default;

    public bool RollSavingThrow(RoundCreature creature) => false;

    public void ShowMovePrompt(int steps)
    {
    }

    public bool HasEquipped(RoundCreature creature, int slot) =>
        table is not null && EquippedSlots.Of(creature.Character, table)[slot] is not null;

    public byte DirectionToward(RoundCreature creature, RoundCreature? target) => 0;

    public bool AttemptFlee(RoundCreature creature) => false;

    public void BeginStep(RoundCreature creature, int direction, bool movementOption)
    {
    }

    public void MoveCreature(RoundCreature creature)
    {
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

    public bool CanTarget(RoundCreature creature, RoundCreature target) => false;

    public bool WalkLine(RoundCreature creature, RoundCreature target, ref ushort distance) => false;

    public int CountTargets(RoundCreature creature, byte range) => 0;

    public RoundCreature TargetAt(int pick) => throw new InvalidOperationException("No target list is built.");

    public byte Distance(RoundCreature creature, RoundCreature target) => 0;

    public void ScrollViewToward(RoundCreature creature, RoundCreature target)
    {
    }

    public bool SweepAttack(RoundCreature creature, RoundCreature target) => false;

    public void NoteAttackDirection(RoundCreature creature, RoundCreature target)
    {
    }

    public bool MakeAttack(RoundCreature creature, RoundCreature target, bool ranged) => CombatAi.EndActions(creature);

    // ICreatureEquipmentHost: CharHlp.CountTargets, the item effects, the messages and the redraw are not ported.
    int ICreatureEquipmentHost.CountAdjacentTargets(RoundCreature creature) => 0;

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

    private static int Team(RoundCreature creature) => creature.Character.Combat.Side == PlayerSide ? 0 : 1;
}
