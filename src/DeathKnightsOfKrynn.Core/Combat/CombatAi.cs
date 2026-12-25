using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// What a turn under computer control needs from the rest of the game, each the source's call named beside it.
/// </summary>
// Audited 2026-12-23: AiMoveAttack, EquipWeaponAndArmor, CalcWeaponPriority, PickCastableSpell (SpellPicker), target finding, turn undead
// and the effects engine are ported and wired in FightAiServices. Unimplemented: the keyboard (CheckKeystroke, combatai.pas:501-532),
// which is always false in a computer fight.
public interface ICombatAiServices
{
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
    int EnemyTeamCount(RoundCreature creature);

    /// <summary>CbtActs.AcquireTarget; sets <see cref="RoundCreature.Target"/> and returns whether it has one.</summary>
    bool AcquireTarget(RoundCreature creature, byte range, bool anyReachable, bool dropCurrent, bool allies);

    /// <summary>CombatAi.CheckKeystroke: true when space put the creature back under manual control.</summary>
    bool CheckKeystroke(RoundCreature creature);

    /// <summary>MenuCore.ClearBottomLine and CharHlp.ClearMessageWindow.</summary>
    void ClearMessages();

    /// <summary>CharHlp.PrintCreatureMessage with the panic text (the creature flees but is not forced to).</summary>
    void PrintPanic(RoundCreature creature);

    /// <summary>CharHlp.PrintCreatureMessage with the forced-to-flee text.</summary>
    void PrintForcedToFlee(RoundCreature creature);

    /// <summary>CharHlp.PrintBottomLine with the guarding text.</summary>
    void PrintGuarding();

    /// <summary>Magic.CastSpell(creature's spell, 1, 1, ...): carries on the spell begun in an earlier round.</summary>
    void CastSpell(RoundCreature creature);

    /// <summary>CbtActs.FindTurnUndeadTarget(creature, target, best) with best starting at 13.</summary>
    bool FindTurnUndeadTarget(RoundCreature creature, sbyte best);

    /// <summary>CbtActs.CombatTurnUndead.</summary>
    void TurnUndead(RoundCreature creature);

    /// <summary>Whether a spell has at least this AI priority and would be worth casting now (combatai.pas:DecideCastSpell, CoK).</summary>
    bool AcceptsItemSpell(RoundCreature creature, byte spell, byte minimumPriority);

    /// <summary>ViewChar.UseItem: casts the item's spell under computer control and spends the item.</summary>
    void UseItem(RoundCreature creature, int itemIndex);

    /// <summary>CombatAi.PickCastableSpell: the spell chosen, or 0.</summary>
    byte PickCastableSpell(RoundCreature creature);

    /// <summary>GDConsts.spellTable[spell].aiPriority.</summary>
    byte SpellAiPriority(byte spell);

    /// <summary>CbtActs.CastSpellCombat(spell, 1, outcome): true when the spell was cast.</summary>
    bool CastSpellCombat(RoundCreature creature, byte spell);

    /// <summary>CombatAi.EquipWeaponAndArmor.</summary>
    void EquipWeaponAndArmor(RoundCreature creature);

    /// <summary>CombatAi.AiMoveAttack: true when the creature's turn is over.</summary>
    bool AiMoveAttack(RoundCreature creature);

    /// <summary>CharHlp.IsHelpless.</summary>
    bool IsHelpless(RoundCreature creature);

    /// <summary>CharHlp.HasRangedWeapon.</summary>
    bool HasRangedWeapon(RoundCreature creature);

    /// <summary>FxEngine.RemoveAiEffects.</summary>
    void RemoveAiEffects(RoundCreature creature);

    /// <summary>The MORALE_CHECK effects (condition 17) of the creature applied to a morale value.</summary>
    byte AdjustMorale(RoundCreature creature, byte morale);

    /// <summary>CbtActs.HighestEnemyMovement, in whole steps.</summary>
    byte HighestEnemyMovement(RoundCreature creature);

    /// <summary>CharHlp.RecalcMovement.</summary>
    byte RecalcMovement(RoundCreature creature);

    /// <summary>FxEngine.PutOutOfPlayWithStatus(creature, status, surrender text).</summary>
    void Surrender(RoundCreature creature, CreatureStatus status);

    // What the move and attack routines (AiCanStep, AiMoveStep, AiMoveAttack) ask of the arena and the rest.

    /// <summary>GDVars.mapState.facing, the way the party faces on the map (0 north, 2 east, 4 south, 6 west).</summary>
    int MapFacing { get; }

    /// <summary>CbtMap.ProbeDirection(creature, direction, ...).</summary>
    AiProbe Probe(RoundCreature creature, int direction);

    /// <summary>FxEngine.RollSavingThrow(creature, 0, 0).</summary>
    bool RollSavingThrow(RoundCreature creature);

    /// <summary>Displays the move-and-attack prompt with the whole steps left (TextRend.DisplayString).</summary>
    void ShowMovePrompt(int steps);

    /// <summary>The creature has something equipped in the slot (equipped[slot] &lt;&gt; nil).</summary>
    bool HasEquipped(RoundCreature creature, int slot);

    /// <summary>CharHlp.DirTowardTarget(creature, target): 0..7.</summary>
    byte DirectionToward(RoundCreature creature, RoundCreature? target);

    /// <summary>CbtActs.AttemptFlee: the creature gets away or is blocked; its actions end either way, so true.</summary>
    bool AttemptFlee(RoundCreature creature);

    /// <summary>CbtMap.SetCreatureFacing, CbtActs.AttacksOfOpportunity and the show-turn flag, as the step begins.</summary>
    void BeginStep(RoundCreature creature, int direction, bool movementOption);

    /// <summary>CbtActs.CombatMoveCreature(creature, its facing).</summary>
    void MoveCreature(RoundCreature creature);

    /// <summary>FxEngine.ConsiderTerrainEffects(creature, 1).</summary>
    void ConsiderTerrainEffectsAfterStep(RoundCreature creature);

    /// <summary>FxEngine.TriggerEffectsWithCondition(MONSTER_SPECIAL, creature).</summary>
    void TriggerMonsterSpecial(RoundCreature creature);

    /// <summary>CharHlp.BandageDying(True): true when a party member had someone to bandage.</summary>
    bool BandageDyingForAi();

    /// <summary>The range of the weapon in slot 0 (its base item's range), or 1 when it has none.</summary>
    byte WeaponRange(RoundCreature creature);

    /// <summary>CbtActs.CanTarget(creature, target, 0).</summary>
    bool CanTarget(RoundCreature creature, RoundCreature target);

    /// <summary>
    /// Pathing.WalkLine from the creature's cell to the target's, with GDVars.arena^.distMode 0 and the distance
    /// starting at <paramref name="distance"/>; returns whether the line is clear and the distance it leaves.
    /// </summary>
    bool WalkLine(RoundCreature creature, RoundCreature target, ref ushort distance);

    /// <summary>CharHlp.CountTargets(creature, range, False): fills the target list.</summary>
    int CountTargets(RoundCreature creature, byte range);

    /// <summary>GDVars.creatures[GDVars.targetIndices[pick]]: the pick'th target found by the last CountTargets.</summary>
    RoundCreature TargetAt(int pick);

    /// <summary>CharHlp.HasThrowableWeapon.</summary>
    bool HasThrowableWeapon(RoundCreature creature);

    /// <summary>CharHlp.CalcDistance(creature, target).</summary>
    byte Distance(RoundCreature creature, RoundCreature target);

    /// <summary>CbtMap.ScrollView to the creature, facing the target.</summary>
    void ScrollViewToward(RoundCreature creature, RoundCreature target);

    /// <summary>CbtActs.SweepAttack: true when it attacked.</summary>
    bool SweepAttack(RoundCreature creature, RoundCreature target);

    /// <summary>CbtActs.NoteAttackDirection.</summary>
    void NoteAttackDirection(RoundCreature creature, RoundCreature target);

    /// <summary>CharHlp.FindDamagingRangedWeapon: true when it found one.</summary>
    bool FindDamagingRangedWeapon(RoundCreature creature);

    /// <summary>CbtActs.MakeAttack; true when the turn is over. <paramref name="ranged"/> carries a ranged weapon.</summary>
    bool MakeAttack(RoundCreature creature, RoundCreature target, bool ranged);
}

/// <summary>What CbtMap.ProbeDirection finds one step from a creature: who stands there and what the ground is.</summary>
/// <param name="CreatureIndex">The combat slot of the creature there; 0 for none.</param>
/// <param name="Terrain">The cell's terrain; 0 outside the arena.</param>
/// <param name="StinkingCloud">A cell of the icon holds a stinking cloud.</param>
/// <param name="Cloudkill">A cell of the icon holds a cloudkill.</param>
public readonly record struct AiProbe(byte CreatureIndex, byte Terrain, bool StinkingCloud, bool Cloudkill);

/// <summary>combatai.pas (DKK): a turn under computer control, for monsters and for party members on quick-fight.</summary>
public sealed class CombatAi(ICombatAiServices services, IRandom random)
{
    private const int PlayerSide = 0;
    private const int MoraleMask = 0x7F;
    private const int IntelligenceIndex = 1;
    private const int NonPlayerFlag = 0x80;
    private const byte Center = 8;
    private const int EnemySide = 1;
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
    public static bool EndActions(RoundCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        creature.Initiative = 0;
        creature.SpellCast = 0;
        creature.Guarding = false;
        creature.Movement = 0;
        return true;
    }

    /// <summary>charhlp.pas:1455-1462. Ends the actions and, unless panicked, guards; always true.</summary>
    public static bool Guard(RoundCreature creature, ICombatAiServices services)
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
    public void Control(RoundCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (creature.Target is null)
        {
            services.AcquireTarget(creature, 255, true, false, false);
        }

        var done = services.CheckKeystroke(creature);
        services.ClearMessages();
        if (!creature.Character.Enabled)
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
                    creature.Character.Enabled
                    ? services.AiMoveAttack(creature)
                    : FinishRound(creature);
            }
        }
    }

    /// <summary>combatai.pas:TurnUndeadAi, lines 87-99.</summary>
    public bool TurnUndeadAi(RoundCreature creature)
    {
        if (creature.TurnAttempts < services.UndeadCount &&
            Krynn.Core.Combat.TurnUndeadRules.CanTurn(creature.Character) &&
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
    public bool SelectItemToUse(RoundCreature creature)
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
            var items = creature.Character.Items;
            for (var index = 0; index < items.Count; index++)
            {
                var item = items[index];
                if (ItemRules.ItemReadable(item) || !item.Equipped || item.Special >= 0x80 || item.Effect == 0)
                {
                    continue;
                }

                // SOURCE DEFECT: combatai.pas:236-240 judges an effect above 56 as the spell 23 lower, but the item casts effect and
                // $7F (viewchar.pas:772).
                var judged = (byte)(item.Effect > 56 ? item.Effect - 23 : item.Effect);
                if (services.AcceptsItemSpell(creature, judged, (byte)minimumPriority))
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
    public bool SelectSpellToCast(RoundCreature creature)
    {
        var character = creature.Character;
        if (services.AntiMagic || character.Spells is null || !creature.CanCast ||
            (character.Identity.Npc < 0x7F && !services.MagicOn))
        {
            return false;
        }

        var outcome = false;
        var spell = services.PickCastableSpell(creature);
        var levels = character.Progression.ClassLevels;
        // The sum and the product are Bytes (range checks are off), so they wrap.
        var score = unchecked((byte)((byte)levels[(int)CharacterClass.Fighter] + (byte)levels[(int)CharacterClass.Knight] +
            (byte)levels[(int)CharacterClass.Paladin] + (byte)levels[(int)CharacterClass.Ranger]));
        score = unchecked((byte)(score * 4));
        if (spell != 0 && dice.Roll(1, 100) > score && services.SpellAiPriority(spell) >= dice.Roll(1, 5))
        {
            outcome = services.CastSpellCombat(creature, spell);
        }

        return outcome;
    }

    /// <summary>combatai.pas:FinishRound, lines 487-493.</summary>
    public bool FinishRound(RoundCreature creature)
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
    public bool AiCanStep(RoundCreature creature, int attempt, int baseDirection, out bool edge)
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

        var cost = CombatTerrainTable.Get(probe.Terrain).MovementCost;
        if (cost == ImpassableCost)
        {
            return false;
        }

        var stepCost = unchecked((byte)(cost * (direction % 2 == 1 ? 3 : 2)));
        if (probe.CreatureIndex == 0 && stepCost < creature.Movement)
        {
            var character = creature.Character;
            if (probe.StinkingCloud &&
                !Has(character, EffectKind.InvisibleByFlag) &&
                !Has(character, EffectKind.StinkingCough) &&
                !Has(character, EffectKind.ImmunePoisonHold) &&
                !Has(character, EffectKind.MinorGlobe) &&
                !creature.Panicked &&
                !services.RollSavingThrow(creature))
            {
                stepCost = (byte)(creature.Movement + 1);
            }

            if (probe.Cloudkill &&
                character.Progression.HighestLevel < 7 &&
                !Has(character, EffectKind.ImmunePoisonHold) &&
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

    private static bool Has(DeathKnightsCharacter character, EffectKind kind) =>
        character.Effects.Any(e => e.Id == (byte)kind);

    // SOURCE DEFECT: combatai.pas:275, 350 read aiDirOffsets[stance, attempt] with attempt up to 5, but the table's
    // columns are 0..4 (gdconsts.pas:134). Range checks are off, so the read runs on into the next row's first byte,
    // and for stance 6 into the byte declared after the table (aiDirOffsetsTail = 4, which the source calls "never
    // read"). C# has no such overrun, so the table is kept flat in that order, and the read gives the same byte.
    private static int Offset(int stance, int attempt) => DirectionOffsets[(stance - 1) * 5 + attempt];

    /// <summary>combatai.pas:AiMoveStep, lines 311-382: one step toward the target or, fleeing, away from the fight.</summary>
    public void AiMoveStep(RoundCreature creature)
    {
        services.ShowMovePrompt(creature.Movement >> 1);
        if (services.CheckKeystroke(creature))
        {
            return;
        }

        var character = creature.Character;
        // A creature moves with whole steps and initiative left, if it is a player character, a non-player one whose
        // side is hurt enough, or a monster; and, unless it flees, if it is not a mage without a shield or weapon.
        if (creature.Movement / 2 > 0 && creature.Initiative > 0 &&
            (character.Identity.Npc < NonPlayerFlag ||
             (character.Identity.Npc > MoraleMask &&
              services.HostileHpPercent <= MoraleValue + dice.Roll(1, 100)) ||
             character.Combat.Side == EnemySide) &&
            (creature.Fleeing || services.HasEquipped(creature, 2) ||
             character.Identity.CharacterClass != CharacterClass.Mage))
        {
            int direction;
            if (!creature.Fleeing)
            {
                direction = services.DirectionToward(creature, creature.Target);
            }
            else
            {
                creature.AiStance = dice.Roll(1, 2);
                var facing = services.MapFacing;
                direction = facing - (facing + 2) % 4 / 2 + 1;
                if (character.Combat.Side == PlayerSide)
                {
                    direction += 4;
                }

                direction %= 8;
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
                services.BeginStep(creature, adjustedDirection, MovementOption);
                if (!creature.Character.Enabled)
                {
                    EndActions(creature);
                }
                else
                {
                    if (creature.Movement > 0)
                    {
                        services.MoveCreature(creature);
                    }

                    if (!creature.Character.Enabled || services.IsHelpless(creature))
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
    public bool AiMoveAttack(RoundCreature creature)
    {
        LastMoveDirection = Center;
        StuckCount = 0;
        var loopCount = 0;
        var canAct = true;
        var done = false;
        services.TriggerMonsterSpecial(creature);
        if (creature.Character.Combat.Side == PlayerSide && services.BandageDyingForAi())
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
            var target = creature.Target;
            if (target is null || !target.Character.Enabled || target.Character.Combat.Side == PlayerSide)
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
                    else if (!target!.Character.Enabled)
                    {
                        done = true;
                    }
                }
            }
        }

        return !canAct;
    }

    /// <summary>combatai.pas:CheckMorale, lines 542-575. True on surrender.</summary>
    public bool CheckMorale(RoundCreature creature)
    {
        creature.Fleeing = false;
        services.RemoveAiEffects(creature);
        var character = creature.Character;
        if (creature.Panicked)
        {
            creature.Fleeing = true;
            services.PrintForcedToFlee(creature);
        }
        else if (character.Identity.Npc > MoraleMask)
        {
            // Twice the low 7 bits; a value above 102 counts as none.
            var morale = (byte)((character.Identity.Npc & MoraleMask) << 1);
            if (morale > 102)
            {
                morale = 0;
            }

            morale = MoraleValue = services.AdjustMorale(creature, morale);
            // SOURCE DEFECT: combatai.pas:558 divides by maxHitPoints, which is 0 for a creature with none; the
            // source stops with a divide error, and so does this.
            var remaining = character.HitPoints.Current * 100 / character.HitPoints.Maximum;
            if (morale < 100 - remaining || morale == 0)
            {
                morale = MoraleValue = services.AdjustMorale(creature, services.HostileHpPercent);
                if (morale < 100 - services.MoraleBase || morale == 0 || character.Combat.Side == PlayerSide)
                {
                    if (services.HighestEnemyMovement(creature) <= services.RecalcMovement(creature) / 2)
                    {
                        creature.Fleeing = true;
                    }
                    else if (character.Abilities[IntelligenceIndex].Current > 5)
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
