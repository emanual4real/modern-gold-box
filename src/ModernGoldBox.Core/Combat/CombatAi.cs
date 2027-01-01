using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Combat;

/// <summary>
/// What a turn under computer control needs from the rest of the game, each the source's call named beside it.
/// </summary>
// Audited 2026-12-23 (DKK): AiMoveAttack, EquipWeaponAndArmor, CalcWeaponPriority, PickCastableSpell (SpellPicker), target finding, turn undead
// and the effects engine are ported and wired in DKK's FightAiServices. Unimplemented: the keyboard (CheckKeystroke, combatai.pas:501-532),
// which is always false in a computer fight.
public interface ICombatAiServices<TCreature>
    where TCreature : CombatCreature
{
    // What the turn reads of a creature's character, which each game keeps its own way.

    bool HasEffect(TCreature creature, EffectKind kind);

    /// <summary>The npc byte: below $7F a player character; above $7F its low seven bits are half the morale.</summary>
    byte NpcByte(TCreature creature);

    /// <summary>A mage, who does not close in without a shield or weapon.</summary>
    bool IsMage(TCreature creature);

    int HighestLevel(TCreature creature);

    int Intelligence(TCreature creature);

    bool CanTurnUndead(TCreature creature);

    /// <summary>For each item carried, in order, the spell number it casts in a fight, or 0 when it cannot be used.</summary>
    IReadOnlyList<byte> ItemSpells(TCreature creature);

    bool HasSpells(TCreature creature);

    /// <summary>Whether the computer goes on to cast the spell it picked.</summary>
    bool ComputerCasts(TCreature creature, byte spell, IRandom random);

    /// <summary>GDVars.undeadCount.</summary>
    int UndeadCount { get; }

    /// <summary>GDVars.zone0^.antiMagic is set.</summary>
    bool AntiMagic { get; }

    /// <summary>GDVars.magicOn: quick-fight magic (Alt-M).</summary>
    bool MagicOn { get; }

    /// <summary>GDVars.hostileHpPercent.</summary>
    byte HostileHpPercent { get; }

    /// <summary>zone1^.moraleBase.</summary>
    byte MoraleBase { get; }

    /// <summary>GDVars.teamCount[CharHlp.EnemyTeam(creature)]: the enabled creatures of the other side.</summary>
    int EnemyTeamCount(TCreature creature);

    /// <summary>CbtActs.AcquireTarget; sets <see cref="TCreature.Target"/> and returns whether it has one.</summary>
    bool AcquireTarget(TCreature creature, byte range, bool anyReachable, bool dropCurrent, bool allies);

    /// <summary>CombatAi.CheckKeystroke: true when space put the creature back under manual control.</summary>
    bool CheckKeystroke(TCreature creature);

    /// <summary>MenuCore.ClearBottomLine and CharHlp.ClearMessageWindow.</summary>
    void ClearMessages();

    /// <summary>CharHlp.PrintCreatureMessage with the panic text (the creature flees but is not forced to).</summary>
    void PrintPanic(TCreature creature);

    /// <summary>CharHlp.PrintCreatureMessage with the forced-to-flee text.</summary>
    void PrintForcedToFlee(TCreature creature);

    /// <summary>CharHlp.PrintBottomLine with the guarding text.</summary>
    void PrintGuarding();

    /// <summary>Magic.CastSpell(creature's spell, 1, 1, ...): carries on the spell begun in an earlier round.</summary>
    void CastSpell(TCreature creature);

    /// <summary>CbtActs.FindTurnUndeadTarget(creature, target, best) with best starting at 13.</summary>
    bool FindTurnUndeadTarget(TCreature creature, sbyte best);

    /// <summary>CbtActs.CombatTurnUndead.</summary>
    void TurnUndead(TCreature creature);

    /// <summary>Whether a spell has at least this AI priority and would be worth casting now (combatai.pas:DecideCastSpell, CoK).</summary>
    bool AcceptsItemSpell(TCreature creature, byte spell, byte minimumPriority);

    /// <summary>
    /// The spell SelectItemToUse judges for an item that casts <paramref name="spell"/>: an effect above 56 is judged as the
    /// spell 23 lower. A game whose own spell numbers are not these overrides it.
    /// </summary>
    // SOURCE DEFECT: combatai.pas:236-240 (CoK) judges one spell and the item casts another (viewchar.pas:772).
    byte JudgedItemSpell(byte spell) => (byte)(spell > 56 ? spell - 23 : spell);

    /// <summary>ViewChar.UseItem: casts the item's spell under computer control and spends the item.</summary>
    void UseItem(TCreature creature, int itemIndex);

    /// <summary>CombatAi.PickCastableSpell: the spell chosen, or 0.</summary>
    byte PickCastableSpell(TCreature creature);

    /// <summary>GDConsts.spellTable[spell].aiPriority.</summary>
    byte SpellAiPriority(byte spell);

    /// <summary>CbtActs.CastSpellCombat(spell, 1, outcome): true when the spell was cast.</summary>
    bool CastSpellCombat(TCreature creature, byte spell);

    /// <summary>CombatAi.EquipWeaponAndArmor.</summary>
    void EquipWeaponAndArmor(TCreature creature);

    /// <summary>CombatAi.AiMoveAttack: true when the creature's turn is over.</summary>
    bool AiMoveAttack(TCreature creature);

    /// <summary>CharHlp.IsHelpless.</summary>
    bool IsHelpless(TCreature creature);

    /// <summary>CharHlp.HasRangedWeapon.</summary>
    bool HasRangedWeapon(TCreature creature);

    /// <summary>FxEngine.RemoveAiEffects.</summary>
    void RemoveAiEffects(TCreature creature);

    /// <summary>The MORALE_CHECK effects (condition 17) of the creature applied to a morale value.</summary>
    byte AdjustMorale(TCreature creature, byte morale);

    /// <summary>CbtActs.HighestEnemyMovement, in whole steps.</summary>
    byte HighestEnemyMovement(TCreature creature);

    /// <summary>CharHlp.RecalcMovement.</summary>
    byte RecalcMovement(TCreature creature);

    /// <summary>FxEngine.PutOutOfPlayWithStatus(creature, status, surrender text).</summary>
    void Surrender(TCreature creature, CreatureStatus status);

    // What the move and attack routines (AiCanStep, AiMoveStep, AiMoveAttack) ask of the arena and the rest.

    /// <summary>GDVars.mapState.facing, the way the party faces on the map (0 north, 2 east, 4 south, 6 west).</summary>
    int MapFacing { get; }

    /// <summary>CbtMap.ProbeDirection(creature, direction, ...).</summary>
    AiProbe Probe(TCreature creature, int direction);

    /// <summary>FxEngine.RollSavingThrow(creature, 0, 0).</summary>
    bool RollSavingThrow(TCreature creature);

    /// <summary>Displays the move-and-attack prompt with the whole steps left (TextRend.DisplayString).</summary>
    void ShowMovePrompt(int steps);

    /// <summary>The creature has something equipped in the slot (equipped[slot] &lt;&gt; nil).</summary>
    bool HasEquipped(TCreature creature, int slot);

    /// <summary>CharHlp.DirTowardTarget(creature, target): 0..7.</summary>
    byte DirectionToward(TCreature creature, TCreature? target);

    /// <summary>CbtActs.AttemptFlee: the creature gets away or is blocked; its actions end either way, so true.</summary>
    bool AttemptFlee(TCreature creature);

    /// <summary>CbtMap.SetCreatureFacing, CbtActs.AttacksOfOpportunity and the show-turn flag, as the step begins.</summary>
    void BeginStep(TCreature creature, int direction, bool movementOption);

    /// <summary>CbtActs.CombatMoveCreature(creature, its facing).</summary>
    void MoveCreature(TCreature creature);

    /// <summary>FxEngine.ConsiderTerrainEffects(creature, 1).</summary>
    void ConsiderTerrainEffectsAfterStep(TCreature creature);

    /// <summary>FxEngine.TriggerEffectsWithCondition(MONSTER_SPECIAL, creature).</summary>
    void TriggerMonsterSpecial(TCreature creature);

    /// <summary>CharHlp.BandageDying(True): true when a party member had someone to bandage.</summary>
    bool BandageDyingForAi();

    /// <summary>The range of the weapon in slot 0 (its base item's range), or 1 when it has none.</summary>
    byte WeaponRange(TCreature creature);

    /// <summary>CbtActs.CanTarget(creature, target, 0).</summary>
    bool CanTarget(TCreature creature, TCreature target);

    /// <summary>
    /// Pathing.WalkLine from the creature's cell to the target's, with GDVars.arena^.distMode 0 and the distance
    /// starting at <paramref name="distance"/>; returns whether the line is clear and the distance it leaves.
    /// </summary>
    bool WalkLine(TCreature creature, TCreature target, ref ushort distance);

    /// <summary>CharHlp.CountTargets(creature, range, False): fills the target list.</summary>
    int CountTargets(TCreature creature, byte range);

    /// <summary>GDVars.creatures[GDVars.targetIndices[pick]]: the pick'th target found by the last CountTargets.</summary>
    TCreature TargetAt(int pick);

    /// <summary>CharHlp.HasThrowableWeapon.</summary>
    bool HasThrowableWeapon(TCreature creature);

    /// <summary>CharHlp.CalcDistance(creature, target).</summary>
    byte Distance(TCreature creature, TCreature target);

    /// <summary>CbtMap.ScrollView to the creature, facing the target.</summary>
    void ScrollViewToward(TCreature creature, TCreature target);

    /// <summary>CbtActs.SweepAttack: true when it attacked.</summary>
    bool SweepAttack(TCreature creature, TCreature target);

    /// <summary>CbtActs.NoteAttackDirection.</summary>
    void NoteAttackDirection(TCreature creature, TCreature target);

    /// <summary>CharHlp.FindDamagingRangedWeapon: true when it found one.</summary>
    bool FindDamagingRangedWeapon(TCreature creature);

    /// <summary>CbtActs.MakeAttack; true when the turn is over. <paramref name="ranged"/> carries a ranged weapon.</summary>
    bool MakeAttack(TCreature creature, TCreature target, bool ranged);
}


/// <summary>combatai.pas (DKK line numbers): a turn under computer control, for monsters and for party members on quick-fight.</summary>
public class CombatAi<TCreature>(ICombatAiServices<TCreature> services, ICombatPolicy policy, IRandom random)
    where TCreature : CombatCreature
{
    private const int MoraleMask = 0x7F;
    private const int NonPlayerFlag = 0x80;
    private const byte Center = 8;
    private const byte ImpassableCost = 255;

    private readonly DiceRoller dice = new(random);

    // gdconsts.pas:134-142 (aiDirOffsets): the turn each attempt makes from the wanted direction,
    // by stance 1..6 and attempt 0..4, then the byte after the table.
    private static readonly byte[] DirectionOffsets =
    [
        0, 8, 7, 6, 1,
        2, 8, 1, 2, 7,
        6, 7, 1, 8, 6,
        2, 1, 7, 8, 2,
        6, 8, 7, 6, 5,
        4, 8, 1, 2, 3,
        4,
    ];

    /// <summary>GDVars.lastMoveDirection: the way the last step went (8, the center, for none).</summary>
    public byte LastMoveDirection { get; set; } = Center;

    /// <summary>GDVars.stuckCount.</summary>
    public byte StuckCount { get; set; }

    /// <summary>GDVars.movementOption: set when the creature can attack.</summary>
    public bool MovementOption { get; set; }

    /// <summary>GDVars.moraleValue: what the last morale check left, which AiMoveStep reads.</summary>
    public byte MoraleValue { get; set; }

    /// <summary>charhlp.pas:1446-1453. Ends a creature's actions for the round; always true.</summary>
    public static bool EndActions(TCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        creature.Initiative = 0;
        creature.SpellCast = 0;
        creature.Guarding = false;
        creature.Movement = 0;
        return true;
    }

    /// <summary>charhlp.pas:1455-1462. Ends the actions and, unless panicked, guards; always true.</summary>
    public static bool Guard(TCreature creature, ICombatAiServices<TCreature> services)
    {
        var result = EndActions(creature);
        if (!creature.Panicked)
        {
            creature.Guarding = true;
            services.PrintGuarding();
        }

        return result;
    }

    /// <summary>combatai.pas:CombatAiControl, lines 41-82.</summary>
    public void Control(TCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (creature.Target is null)
        {
            services.AcquireTarget(creature, 255, true, false, false);
        }

        var done = services.CheckKeystroke(creature);
        services.ClearMessages();
        if (!creature.Character.InPlay)
        {
            done = EndActions(creature);
        }

        // The stance is kept while it is 1..4, except for one turn in four.
        var stance = creature.AiStance;
        if (stance == 0 || stance > 4 || dice.Roll(1, 4) == 1)
        {
            stance = dice.Roll(1, 8);
            stance = stance == 8 ? (byte)(dice.Roll(1, 2) + 4) : dice.Roll(1, 4);
        }

        creature.AiStance = stance;
        if (!done)
        {
            done = CheckMorale(creature);
        }

        if (creature.Fleeing && !creature.Panicked)
        {
            services.PrintPanic(creature);
        }

        if (done)
        {
            return;
        }

        if (SelectItemToUse(creature))
        {
            EndActions(creature);
        }
        else if (creature.SpellCast > 0)
        {
            if (creature.Target is null)
            {
                services.AcquireTarget(creature, 255, true, true, false);
            }

            services.CastSpell(creature);
            EndActions(creature);
        }
        else if (TurnUndeadAi(creature))
        {
            EndActions(creature);
        }
        else if (!SelectSpellToCast(creature))
        {
            services.EquipWeaponAndArmor(creature);
            done = services.CheckKeystroke(creature);
            while (!done)
            {
                done = services.AcquireTarget(creature, 255, true, false, false) &&
                    creature.Initiative > 0 &&
                    creature.Character.InPlay
                    ? services.AiMoveAttack(creature)
                    : FinishRound(creature);
            }
        }
    }

    /// <summary>combatai.pas:TurnUndeadAi, lines 87-99.</summary>
    public bool TurnUndeadAi(TCreature creature)
    {
        if (creature.TurnAttempts < services.UndeadCount &&
            services.CanTurnUndead(creature) &&
            services.FindTurnUndeadTarget(creature, 13))
        {
            services.TurnUndead(creature);
            return true;
        }

        return false;
    }

    /// <summary>
    /// combatai.pas:SelectItemToUse, lines 104-141.
    /// </summary>
    // SOURCE DEFECT: combatai.pas:104-141 meant to pick an equipped magic item to use, but nothing ever sets
    // <c>chosen</c>, so it always returns False. The die is still rolled, which moves the random sequence.
    // DECIDED (user, 2026-12-24, CB-8a): the computer uses items, with CoK's SelectItemToUse (combatai.pas:193-243). DKK's
    // (combatai.pas:104-141) never records an item, so it never used one.
    public bool SelectItemToUse(TCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var passes = dice.Roll(1, 7);
        if (!creature.CanUseItem || services.EnemyTeamCount(creature) == 0 || services.AntiMagic)
        {
            return false;
        }

        var minimumPriority = 7;
        for (var pass = 1; pass <= passes; pass++)
        {
            var items = services.ItemSpells(creature);
            for (var index = 0; index < items.Count; index++)
            {
                var effect = items[index];
                if (effect == 0)
                {
                    continue;
                }

                if (services.AcceptsItemSpell(creature, services.JudgedItemSpell(effect), (byte)minimumPriority))
                {
                    services.UseItem(creature, index);
                    return true;
                }
            }

            minimumPriority = Math.Max(0, minimumPriority - 1);
        }

        return false;
    }

    /// <summary>combatai.pas:SelectSpellToCast, lines 224-249.</summary>
    public bool SelectSpellToCast(TCreature creature)
    {
        if (services.AntiMagic || !services.HasSpells(creature) || !creature.CanCast ||
            (services.NpcByte(creature) < 0x7F && !services.MagicOn))
        {
            return false;
        }

        var outcome = false;
        var spell = services.PickCastableSpell(creature);
        if (services.ComputerCasts(creature, spell, random))
        {
            outcome = services.CastSpellCombat(creature, spell);
        }

        return outcome;
    }

    /// <summary>combatai.pas:FinishRound, lines 487-493.</summary>
    public bool FinishRound(TCreature creature)
    {
        services.ClearMessages();
        return services.IsHelpless(creature) || services.HasRangedWeapon(creature) || creature.Initiative == 0
            ? EndActions(creature)
            : Guard(creature, services);
    }

    /// <summary>
    /// combatai.pas:AiCanStep, lines 261-304: whether the creature can step one way, trying the direction the stance's
    /// pattern gives for <paramref name="attempt"/>. <paramref name="edge"/> is set when the step leaves the arena.
    /// </summary>
    public virtual bool AiCanStep(TCreature creature, int attempt, int baseDirection, out bool edge)
    {
        edge = false;
        var ok = false;
        var direction = (baseDirection + Offset(creature.AiStance, attempt)) % 8;
        var probe = services.Probe(creature, direction);
        if (probe.Terrain == 0)
        {
            edge = true;
            return false;
        }

        var cost = policy.GetTerrain(probe.Terrain).MovementCost;
        if (cost == ImpassableCost)
        {
            return false;
        }

        var stepCost = unchecked((byte)(cost * (direction % 2 == 1 ? 3 : 2)));
        if (probe.CreatureIndex == 0 && stepCost < creature.Movement)
        {
            if (probe.StinkingCloud &&
                !services.HasEffect(creature, EffectKind.InvisibleByFlag) &&
                !services.HasEffect(creature, EffectKind.StinkingCough) &&
                !services.HasEffect(creature, EffectKind.ImmunePoisonHold) &&
                !services.HasEffect(creature, EffectKind.MinorGlobe) &&
                !creature.Panicked &&
                !services.RollSavingThrow(creature))
            {
                stepCost = (byte)(creature.Movement + 1);
            }

            if (probe.Cloudkill &&
                services.HighestLevel(creature) < 7 &&
                !services.HasEffect(creature, EffectKind.ImmunePoisonHold) &&
                !creature.Panicked)
            {
                stepCost = (byte)(creature.Movement + 1);
            }

            if (creature.Movement >= stepCost)
            {
                ok = true;
            }
        }

        return ok;
    }

    // SOURCE DEFECT: combatai.pas:275, 350 read aiDirOffsets[stance, attempt] with attempt up to 5, but the table's
    // columns are 0..4 (gdconsts.pas:134). Range checks are off, so the read runs on into the next row's first byte,
    // and for stance 6 into the byte declared after the table (aiDirOffsetsTail = 4, which the source calls "never
    // read"). C# has no such overrun, so the table is kept flat in that order, and the read gives the same byte.
    protected static int Offset(int stance, int attempt) => DirectionOffsets[(stance - 1) * 5 + attempt];

    /// <summary>A player character, a non-player one whose side is hurt enough, or a monster closes in.</summary>
    protected virtual bool MayClose(TCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var npc = services.NpcByte(creature);
        return npc < NonPlayerFlag ||
            (npc > MoraleMask && services.HostileHpPercent <= MoraleValue + dice.Roll(1, 100)) ||
            creature.Side == CombatSide.Enemy;
    }

    /// <summary>The way a fleeing creature heads, from the way the party faces on the map.</summary>
    protected virtual int FleeDirection(TCreature creature, int mapFacing)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var direction = mapFacing - (mapFacing + 2) % 4 / 2 + 1;
        if (creature.Side == CombatSide.Player)
        {
            direction += 4;
        }

        return direction % 8;
    }

    /// <summary>combatai.pas:AiMoveStep, lines 311-382: one step toward the target or, fleeing, away from the fight.</summary>
    public void AiMoveStep(TCreature creature)
    {
        services.ShowMovePrompt(creature.Movement >> 1);
        if (services.CheckKeystroke(creature))
        {
            return;
        }

        // A creature moves with whole steps and initiative left, if the game lets it; and, unless it flees, if it is not
        // a mage without a shield or weapon.
        if (creature.Movement / 2 > 0 && creature.Initiative > 0 &&
            MayClose(creature) &&
            (creature.Fleeing || services.HasEquipped(creature, 2) ||
             !services.IsMage(creature)))
        {
            int direction;
            if (!creature.Fleeing)
            {
                direction = services.DirectionToward(creature, (TCreature?)creature.Target);
            }
            else
            {
                creature.AiStance = dice.Roll(1, 2);
                direction = FleeDirection(creature, services.MapFacing);
            }

            var edge = false;
            var done = false;
            var attempt = 1;
            while (attempt < 6 && !done && !AiCanStep(creature, attempt, direction, out edge))
            {
                if (creature.Fleeing && edge)
                {
                    done = services.AttemptFlee(creature);
                }
                else
                {
                    attempt++;
                }
            }

            // adjustedDirection is a local the source never starts; it is read only after being set here.
            var adjustedDirection = 0;
            if (done)
            {
                creature.Movement = 0;
                creature.Fleeing = false;
                EndActions(creature);
            }
            else
            {
                if (attempt < 6 && creature.AiStance < 7)
                {
                    adjustedDirection = (direction + Offset(creature.AiStance, attempt)) % 8;
                }

                if (attempt == 6 || LastMoveDirection == (adjustedDirection + 4) % 8)
                {
                    StuckCount++;
                    creature.AiStance = (byte)(creature.AiStance % 6 + 1);
                    if (StuckCount > 1)
                    {
                        creature.Target = null;
                        if (StuckCount > 2)
                        {
                            creature.Movement = 0;
                            done = true;
                        }
                        else if (!services.AcquireTarget(creature, 255, true, false, false))
                        {
                            done = FinishRound(creature);
                        }
                    }
                }

                if (attempt < 6)
                {
                    LastMoveDirection = (byte)adjustedDirection;
                }
                else
                {
                    done = true;
                }
            }

            if (!done)
            {
                // SOURCE DEFECT: possible, not yet reviewed. DKK combatai.pas:371-376, CoK combatai.pas:448-455: as in the player's move, a
                // creature paralyzed by a free attack still takes the step. The port does the same.
                services.BeginStep(creature, adjustedDirection, MovementOption);
                if (!creature.Character.InPlay)
                {
                    EndActions(creature);
                }
                else
                {
                    if (creature.Movement > 0)
                    {
                        services.MoveCreature(creature);
                    }

                    if (!creature.Character.InPlay || services.IsHelpless(creature))
                    {
                        EndActions(creature);
                    }

                    services.ConsiderTerrainEffectsAfterStep(creature);
                }
            }
        }
        else
        {
            FinishRound(creature);
        }
    }

    /// <summary>combatai.pas:AiMoveAttack, lines 389-482. True when the turn is over.</summary>
    public bool AiMoveAttack(TCreature creature)
    {
        LastMoveDirection = Center;
        StuckCount = 0;
        var loopCount = 0;
        var canAct = true;
        var done = false;
        services.TriggerMonsterSpecial(creature);
        if (creature.Side == CombatSide.Player && services.BandageDyingForAi())
        {
            creature.Initiative = 0;
        }

        if (creature.Initiative == 0)
        {
            canAct = false;
        }

        while (!done && canAct)
        {
            if (creature.Fleeing)
            {
                while (creature.Movement > 0 && creature.Initiative > 0 && creature.Initiative < 20)
                {
                    AiMoveStep(creature);
                }
            }

            if (creature.Initiative == 0 || creature.Initiative == 20)
            {
                canAct = false;
            }
            else
            {
                done = false;
            }

            if (done || !canAct)
            {
                continue;
            }

            loopCount++;
            if (loopCount > 20)
            {
                done = true;
                canAct = !FinishRound(creature);
            }

            MovementOption = false;
            int weaponRange = services.WeaponRange(creature);
            if (weaponRange is 0 or 255)
            {
                weaponRange = 1;
            }

            // SOURCE DEFECT: combatai.pas:432 reads target^.enabled without checking the target for nil, which a
            // creature can have after AiMoveStep dropped it. The source reads whatever sits at address 0; C# has no
            // such read, so a missing target counts as one that is not enabled.
            var target = (TCreature?)creature.Target;
            if (target is null || !target.Character.InPlay || target.Side == CombatSide.Player)
            {
                target = null;
            }

            if (target is not null && services.CanTarget(creature, target))
            {
                ushort distance = (ushort)weaponRange;
                if (services.WalkLine(creature, target, ref distance) && distance / 2 <= weaponRange)
                {
                    MovementOption = true;
                }
            }

            if (!MovementOption)
            {
                var count = services.CountTargets(creature, (byte)weaponRange);
                if (count == 0)
                {
                    if (services.AcquireTarget(creature, 255, false, false, false))
                    {
                        AiMoveStep(creature);
                    }
                    else
                    {
                        done = FinishRound(creature);
                    }
                }
                else
                {
                    var pick = dice.Roll(1, (byte)count);
                    target = services.TargetAt(pick);
                    if (services.HasRangedWeapon(creature) && !services.HasThrowableWeapon(creature) &&
                        services.CountTargets(creature, 1) > 0)
                    {
                        services.EquipWeaponAndArmor(creature);
                        done = true;
                    }
                    else if (services.Distance(creature, target) == 1 || services.CanTarget(creature, target))
                    {
                        MovementOption = true;
                    }
                }
            }

            if (MovementOption)
            {
                services.ScrollViewToward(creature, target!);
                if (services.SweepAttack(creature, target!))
                {
                    done = EndActions(creature);
                }
                else
                {
                    services.NoteAttackDirection(creature, target!);
                    var ranged = false;
                    if (services.HasRangedWeapon(creature))
                    {
                        ranged = MovementOption = services.FindDamagingRangedWeapon(creature);
                        if (services.HasThrowableWeapon(creature) && services.Distance(creature, target!) == 1)
                        {
                            ranged = false;
                        }
                    }

                    done = services.MakeAttack(creature, target!, ranged);
                    if (done)
                    {
                        canAct = false;
                    }
                    else if (!target!.Character.InPlay)
                    {
                        done = true;
                    }
                }
            }
        }

        return !canAct;
    }

    /// <summary>combatai.pas:CheckMorale, lines 542-575. True on surrender.</summary>
    public bool CheckMorale(TCreature creature)
    {
        creature.Fleeing = false;
        services.RemoveAiEffects(creature);
        var npc = services.NpcByte(creature);
        if (creature.Panicked)
        {
            creature.Fleeing = true;
            services.PrintForcedToFlee(creature);
        }
        else if (npc > MoraleMask)
        {
            // Twice the low 7 bits; a value above 102 counts as none.
            var morale = (byte)((npc & MoraleMask) << 1);
            if (morale > 102)
            {
                morale = 0;
            }

            morale = MoraleValue = services.AdjustMorale(creature, morale);
            // SOURCE DEFECT: combatai.pas:558 divides by maxHitPoints, which is 0 for a creature with none; the
            // source stops with a divide error, and so does this.
            var remaining = creature.Character.CurrentHitPoints * 100 / creature.Character.MaximumHitPoints;
            if (morale < 100 - remaining || morale == 0)
            {
                morale = MoraleValue = services.AdjustMorale(creature, services.HostileHpPercent);
                if (morale < 100 - services.MoraleBase || morale == 0 || creature.Side == CombatSide.Player)
                {
                    if (services.HighestEnemyMovement(creature) <= services.RecalcMovement(creature) / 2)
                    {
                        creature.Fleeing = true;
                    }
                    else if (services.Intelligence(creature) > 5)
                    {
                        services.Surrender(creature, CreatureStatus.Unconscious);
                        return EndActions(creature);
                    }
                }
            }
        }

        return false;
    }
}
