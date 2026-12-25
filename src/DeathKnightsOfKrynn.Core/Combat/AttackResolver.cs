using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>What an attack needs from the rest of the game, each the source's call named beside it.</summary>
// FightAiServices answers the effects (TriggerEffectsWithCondition, RemoveInvisibility, RemoveEffectsHp0).
// Audited 2026-12-23: RemoveSpell and the zone's attack modifiers are ported (FightAiServices). Unimplemented: the displays and sounds of
// CbtActs.ProcessAttackResult, CbtMap.CombatIconVisible, CbtMap.CreatureDowned and CbtActs.AnimateMissile are the screen's (CombatView).
public interface IAttackServices
{
    /// <summary>FxEngine.TriggerEffectsWithCondition(condition, creature); the effects may change the attack state and the creature.</summary>
    void TriggerEffects(RoundCreature creature, int condition);

    /// <summary>
    /// GDVars.currentCharacter := creature, whom the effects consult (Invisible asks whether it sees invisible); returns the
    /// one it replaced, for the caller to put back.
    /// </summary>
    RoundCreature? SetCurrentCreature(RoundCreature? creature);

    /// <summary>FxEngine.RemoveInvisibility.</summary>
    void RemoveInvisibility(RoundCreature creature);

    /// <summary>FxEngine.RemoveEffectsHp0.</summary>
    void RemoveEffectsAtZeroHitPoints(RoundCreature creature);

    /// <summary>CharHlp.RemoveSpell(creature, spell): the spell it was casting is lost.</summary>
    void RemoveSpell(RoundCreature creature, byte spell);

    /// <summary>zone1^.modPartyThac0.</summary>
    sbyte PartyThac0Modifier { get; }

    /// <summary>zone1^.modMonThac0.</summary>
    sbyte MonsterThac0Modifier { get; }

    /// <summary>GDVars.teamCount[side] goes down by one.</summary>
    void TeamMemberDown(int side);

    /// <summary>CbtMap.CombatIconVisible(creature, 0).</summary>
    bool IconVisible(RoundCreature creature);

    /// <summary>CbtMap.CreatureDowned.</summary>
    void CreatureDowned(RoundCreature creature);

    /// <summary>CbtActs.AnimateMissile.</summary>
    void AnimateMissile(RoundCreature attacker, RoundCreature defender, Item weapon);

    /// <summary>The report of one attack (CbtActs.ProcessAttackResult's text) and its sound.</summary>
    void ShowAttack(RoundCreature attacker, RoundCreature defender, int manner, byte shownDamage, bool hit);
}

/// <summary>cbtacts.pas (DKK): attacks. MakeAttack, RollAttacks and what they call: IsBackstab, ApplyRangePenalty, CalcWeaponDamage, ProcessAttackResult, NoteAttackDirection and FxEngine.AttackRoll.</summary>
public sealed class AttackResolver(
    CombatState state,
    TargetFinder finder,
    BaseItemTable table,
    byte partyMoveModifier,
    IRandom random,
    IAttackServices services)
{
    private const int PlayerSide = 0;
    private const int ArmorClassOffset = 60;
    private const int AttackRollAttackerCondition = 10;
    private const int AttackRollDefenderCondition = 16;
    private const int WeaponDamageAttacker = 4;
    private const int WeaponDamageDefender = 5;
    private const int DefenderArmorClass = 11;
    private const int HitPointsZero = 13;
    private const byte Hoopak = 67;
    private const byte SpiritualHammer = 23;
    private const byte RemovedStatus = 10;

    private readonly DiceRoller dice = new(random);

    /// <summary>GDVars.currentDamage, an Integer: effects may raise or lower it.</summary>
    public int CurrentDamage { get; set; }

    /// <summary>GDVars.elementMask.</summary>
    public byte ElementMask { get; set; }

    /// <summary>GDVars.attacksMade[1..2] of the last <see cref="RollAttacks"/>.</summary>
    public byte[] AttacksMade { get; } = new byte[3];

    /// <summary>GDVars.hitsMade[1..2] of the last <see cref="RollAttacks"/>.</summary>
    public byte[] HitsMade { get; } = new byte[3];

    /// <summary>charhlp.pas:IsHelpless: a helpless effect (<see cref="HelplessRules"/>).</summary>
    public static bool IsHelpless(DeathKnightsCharacter character) =>
        character.Effects.Any(effect => HelplessRules.IsHelplessEffect((EffectKind)effect.Id));

    /// <summary>cbtacts.pas:NoteAttackDirection, lines 872-883: counts the attack on the defender and its angle for flanking.</summary>
    public static void NoteAttackDirection(RoundCreature attacker, RoundCreature defender)
    {
        unchecked
        {
            defender.AttacksTaken++;
            var direction = CombatDirections.DirTowardTarget(defender, attacker);
            var angle = (direction - (byte)defender.Facing + 8) % 8;
            if (angle > 4)
            {
                angle = 8 - angle;
            }

            defender.AttackAngles = (byte)((defender.AttackAngles + angle) % 8);
        }
    }

    /// <summary>
    /// cbtacts.pas:IsBackstab, lines 1255-1280: a thief with no weapon or a small blade (item types 3, 4, 17..19, 67), next
    /// to a defender of icon size 1 that has been attacked more than once, striking from behind it.
    /// </summary>
    public bool IsBackstab(RoundCreature attacker, RoundCreature defender)
    {
        var weapon = EquippedSlots.Of(attacker.Character, table)[0];
        var canBackstab = attacker.Character.Progression.ClassLevels[(int)CharacterClass.Thief] > 0 &&
            (weapon is null || weapon.Type is Hoopak or 3 or 4 || weapon.Type is > 16 and < 20);
        return canBackstab &&
            defender.AttacksTaken > 1 &&
            finder.Distance(attacker, defender) < 2 &&
            (defender.Character.Appearance.IconDimensions & 0x7F) <= 1 &&
            CombatDirections.DirTowardTarget(attacker, defender) == (byte)defender.Facing;
    }

    /// <summary>
    /// cbtacts.pas:ApplyRangePenalty, lines 967-990: raises the defense value for range. With a ranged weapon the band is
    /// (range - 1) div 3 steps; a defender more than one band away adds 2 and more than two bands away 3 more. Melee adds nothing.
    /// </summary>
    public byte ApplyRangePenalty(RoundCreature attacker, RoundCreature defender, byte armorClass)
    {
        unchecked
        {
            var distance = (sbyte)finder.Distance(attacker, defender);
            sbyte band;
            if (RangedWeapons.HasRangedWeapon(attacker.Character, table))
            {
                // The weapon is the one readied; HasRangedWeapon holds only when there is one.
                band = (sbyte)((table[EquippedSlots.Of(attacker.Character, table)[0]!.Type].Range - 1) / 3);
            }
            else
            {
                band = distance;
            }

            if (distance - band > 0)
            {
                distance = (sbyte)(distance - band);
                armorClass = (byte)(armorClass + 2);
            }

            if (distance - band > 0)
            {
                armorClass = (byte)(armorClass + 3);
            }

            return armorClass;
        }
    }

    /// <summary>
    /// fxengine.pas:AttackRoll, lines 604-629: a d20 where 1 misses and 20 counts as 100; the effects may change it. It hits
    /// when the roll plus the attacker's adjusted THAC0 and the zone's modifier reaches the defense value
    /// <paramref name="target"/>.
    /// </summary>
    // The source's ATTACK_STYLE is the constant 500 (fxengine.pas:602), so no case of its modifier adjustment applies.
    public bool AttackRoll(RoundCreature attacker, RoundCreature defender, byte target)
    {
        services.RemoveInvisibility(attacker);
        state.CurrentAttackRoll = dice.Roll(1, 20);
        if (state.CurrentAttackRoll <= 1)
        {
            return false;
        }

        if (state.CurrentAttackRoll == 20)
        {
            state.CurrentAttackRoll = 100;
        }

        services.TriggerEffects(attacker, AttackRollAttackerCondition);
        services.TriggerEffects(defender, AttackRollDefenderCondition);
        var modifier = attacker.Character.Combat.Side == PlayerSide
            ? services.PartyThac0Modifier
            : services.MonsterThac0Modifier;
        return state.CurrentAttackRoll >= 0 &&
            state.CurrentAttackRoll + attacker.Character.Combat.AdjustedThac0 + modifier >= target;
    }

    /// <summary>
    /// cbtacts.pas:CalcWeaponDamage, lines 307-321: rolls the damage of one hit in an attack form (1 or 2) into
    /// <see cref="CurrentDamage"/>: dice plus modifier (not below 0), after the attacker's and the defender's weapon-damage
    /// conditions; a backstab multiplies it by 2 + (thief level - 1) div 4.
    /// </summary>
    public void CalcWeaponDamage(RoundCreature attacker, RoundCreature defender, int phase)
    {
        var profile = attacker.Character.Combat.Current[phase - 1];
        CurrentDamage = profile.Modifier + dice.Roll(profile.Rolls, profile.Dice);
        if (CurrentDamage < 0)
        {
            CurrentDamage = 0;
        }

        services.TriggerEffects(attacker, WeaponDamageAttacker);
        services.TriggerEffects(defender, WeaponDamageDefender);
        if (IsBackstab(attacker, defender))
        {
            var thief = (byte)attacker.Character.Progression.ClassLevels[(int)CharacterClass.Thief];
            CurrentDamage *= ((thief - 1) / 2 / 2) + 2;
        }

        ElementMask = 0;
    }

    /// <summary>
    /// cbtacts.pas:ProcessAttackResult, lines 330-400. Reports one attack and applies its result. Damage interrupts a spell
    /// being cast. A creature that goes down has its hit-point effects run and is removed from the map.
    /// </summary>
    /// <param name="manner">0 a normal attack, 1 from behind, 2 a backstab, 3 slaying a helpless creature.</param>
    public void ProcessAttackResult(RoundCreature attacker, RoundCreature defender, int manner, byte damage, byte shownDamage, bool hit)
    {
        services.ShowAttack(attacker, defender, manner, shownDamage, hit);
        if (hit)
        {
            InflictDamage(defender, damage);
        }

        if (damage > 0)
        {
            defender.CanCast = false;
            if (defender.SpellCast > 0)
            {
                services.RemoveSpell(defender, defender.SpellCast);
                CombatAi.EndActions(defender);
            }
        }

        if (!defender.Character.Enabled)
        {
            services.RemoveEffectsAtZeroHitPoints(defender);
            services.TriggerEffects(defender, HitPointsZero);
            if (!defender.Character.Enabled && (byte)defender.Character.Status != RemovedStatus)
            {
                services.CreatureDowned(defender);
            }
        }
    }

    /// <summary>
    /// charhlp.pas:InflictDamage, lines 1323-1351, in combat: <see cref="CombatRolls.InflictDamage"/>, and for a creature
    /// that goes dying, the turns it has left; for one that goes out, its team's count and its initiative.
    /// </summary>
    public void InflictDamage(RoundCreature creature, byte damage) =>
        InflictDamage(creature, damage, state.InCombat, services.TeamMemberDown);

    /// <summary>charhlp.pas:InflictDamage as <see cref="InflictDamage(RoundCreature, byte)"/>, for a caller with no resolver.</summary>
    public static void InflictDamage(RoundCreature creature, byte damage, bool inCombat, Action<int> teamMemberDown)
    {
        var hitPoints = creature.Character.HitPoints.Current;
        var overkill = hitPoints >= damage ? 0 : damage - hitPoints;
        CombatRolls.InflictDamage(creature.Character, damage);
        var updated = creature.Character;
        if (overkill > 0 && updated.Status == CreatureStatus.Dying && inCombat)
        {
            creature.DyingTurns = (byte)overkill;
        }

        if (updated.Status is not (CreatureStatus.Okay or CreatureStatus.Animated) && inCombat)
        {
            teamMemberDown(updated.Combat.Side);
            creature.Initiative = 0;
        }
    }

    /// <summary>
    /// cbtacts.pas:RollAttacks, lines 781-870: rolls every attack the attacker has left, second form first, against the
    /// defender's armor class (the rear one less 4 for a backstab, the rear one from behind or when attacked from several
    /// sides) with the range penalty; each hit deals <see cref="CalcWeaponDamage"/>'s damage. A weapon uses its
    /// large-creature damage against a large defender, and a helpless defender is slain outright. Returns whether the
    /// attacker's turn is over.
    /// </summary>
    // SOURCE DEFECT: cbtacts.pas:799-801 steps attackForm down until the form has attacks left; with none left it reads
    // below the array. MakeAttack only comes here with an attack left, so it ends at the form that has one; C# throws if none.
    // The source clears combat.sweepTargets (870) after the attacks; so does the port (see RoundCreature.SweepTargets).
    public bool RollAttacks(RoundCreature attacker, RoundCreature defender, bool fromBehind)
    {
        var modeCopy = fromBehind;
        AttacksMade[1] = AttacksMade[2] = HitsMade[1] = HitsMade[2] = 0;
        var acted = false;
        var stopped = false;
        CurrentDamage = 0;
        attacker.Attacked = true;
        bool done;
        if (IsHelpless(defender.Character))
        {
            while (AttacksLeft(attacker, attacker.AttackForm) == 0)
            {
                attacker.AttackForm--;
            }

            AttacksMade[attacker.AttackForm]++;
            ProcessAttackResult(attacker, defender, 3, unchecked((byte)(defender.Character.HitPoints.Current + 5)), 1, true);
            services.RemoveInvisibility(attacker);
            attacker.AttacksLeft1 = 0;
            attacker.AttacksLeft2 = 0;
            done = true;
        }
        else
        {
            var held = EquippedSlots.Of(attacker.Character, table)[0];
            var dimensions = defender.Character.Appearance.IconDimensions;
            if (held is not null && (dimensions > 0x80 || (dimensions & 0x07) > 1))
            {
                var weapon = table[held.Type];
                var current = attacker.Character.Combat.Current.ToArray();
                current[0] = current[0].With(_w => {
                    _w.Rolls = weapon.DamageRollsLarge;
                    _w.Dice = weapon.DamageDiceLarge;
                    _w.Modifier = unchecked((sbyte)(current[0].Modifier - (sbyte)weapon.DamageModifier + (sbyte)weapon.DamageModifierLarge));
                 });
                attacker.Character.Combat.Current = current;
            }

            RecalcStats(defender);
            services.TriggerEffects(defender, DefenderArmorClass);
            var backstab = IsBackstab(attacker, defender);
            byte selected;
            if (backstab)
            {
                selected = unchecked((byte)(RawArmorClass(defender.Character.Combat.RearArmorClass) - 4));
            }
            else
            {
                if (defender.AttacksTaken > 1 &&
                    CombatDirections.DirTowardTarget(attacker, defender) == (byte)defender.Facing &&
                    defender.AttackAngles > 4)
                {
                    modeCopy = true;
                }

                selected = RawArmorClass(modeCopy
                    ? defender.Character.Combat.RearArmorClass
                    : defender.Character.Combat.FrontArmorClass);
            }

            selected = ApplyRangePenalty(attacker, defender, selected);
            var phase = backstab ? 2 : modeCopy ? 1 : 0;
            var count = attacker.AttackForm;
            for (var index = count; index >= 1; index--)
            {
                while (AttacksLeft(attacker, index) > 0 && !stopped)
                {
                    SetAttacksLeft(attacker, index, (byte)(AttacksLeft(attacker, index) - 1));
                    attacker.AttackForm = (byte)index;
                    AttacksMade[index]++;
                    if (AttackRoll(attacker, defender, selected) || IsHelpless(defender.Character))
                    {
                        HitsMade[index]++;
                        acted = true;
                        CalcWeaponDamage(attacker, defender, index);
                        if (defender.Character.Enabled)
                        {
                            ProcessAttackResult(attacker, defender, phase, unchecked((byte)CurrentDamage), unchecked((byte)CurrentDamage), true);
                        }

                        if (defender.Character.Enabled && CurrentDamage > 0)
                        {
                            services.TriggerEffects(attacker, index + 1);
                        }

                        if (!defender.Character.Enabled)
                        {
                            stopped = true;
                        }

                        if (!attacker.Character.Enabled)
                        {
                            SetAttacksLeft(attacker, index, 0);
                        }
                    }
                }
            }

            if (!acted)
            {
                ProcessAttackResult(attacker, defender, phase, 0, 0, false);
            }

            done = AttacksLeft(attacker, 1) == 0 && AttacksLeft(attacker, 2) == 0;
            attacker.SweepTargets = 0; // cbtacts.pas:870
        }

        if (!attacker.Character.Enabled)
        {
            done = true;
        }

        return done && CombatAi.EndActions(attacker);
    }

    /// <summary>
    /// cbtacts.pas:MakeAttack, lines 888-966: an attack, pushing the round limit 15 rounds on. The defender turns to face the
    /// attacker unless the attack is from behind or it has been attacked twice this round; the attacker turns toward the
    /// defender and takes it as its target. If attacks remain, <see cref="RollAttacks"/> runs; the weapon (a missile or
    /// thrown item) then loses the primary attacks made from its quantity (not while a hoopak is readied), and once it is used
    /// up it is removed, an expended throwable weapon (other than a Spiritual Hammer) dropping into the treasure pile.
    /// Returns whether the attacker's actions for the round are over.
    /// </summary>
    /// <param name="weapon">The missile or thrown item of the attacker's, or null for melee.</param>
    // SOURCE DEFECT: cbtacts.pas:916-917 reads the readied weapon's type without checking that there is one; an unarmed
    // attacker reads through nil. C# has nothing to read, so an unarmed attacker animates no missile.
    // The source's facing calls (CbtMap.SetCreatureFacing) always set combat.direction, and draw only when the icon shows;
    // the port sets the direction as the source does and leaves the drawing to the services.
    public bool MakeAttack(RoundCreature attacker, RoundCreature defender, bool fromBehind, Item? weapon)
    {
        state.RoundLimit = state.RoundNumber + 15;
        byte direction = 0;
        if (defender.AttacksTaken < 2 && !fromBehind)
        {
            direction = CombatDirections.DirTowardTarget(defender, attacker);
            defender.Facing = (GridDirection)((direction + 4) % 8);
        }
        else if (services.IconVisible(defender))
        {
            direction = (byte)defender.Facing;
            if (!fromBehind)
            {
                defender.Facing = (GridDirection)((direction + 4) % 8);
            }
        }

        if (services.IconVisible(defender))
        {
            defender.Facing = (GridDirection)direction;
        }

        direction = CombatDirections.DirTowardTarget(attacker, defender);
        attacker.Facing = (GridDirection)direction;
        attacker.Target = defender;
        if (weapon is not null)
        {
            services.AnimateMissile(attacker, defender, weapon);
        }

        if (EquippedSlots.Of(attacker.Character, table)[0] is { Type: 28 or 29 } readied)
        {
            services.AnimateMissile(attacker, defender, readied);
        }

        var done = true;
        if (attacker.AttacksLeft1 > 0 || attacker.AttacksLeft2 > 0)
        {
            // cbtacts.pas:923, 951: the attacker is the current character while its attacks are rolled.
            var savedCurrent = services.SetCurrentCreature(attacker);
            done = RollAttacks(attacker, defender, fromBehind);
            if (weapon is not null)
            {
                SpendWeapon(attacker, weapon);
            }

            RecalcStats(attacker);
            services.SetCurrentCreature(savedCurrent);
        }

        return done && CombatAi.EndActions(attacker);
    }

    // cbtacts.pas:926-957: the primary attacks made use up the weapon's quantity; one that is used up leaves the character.
    private void SpendWeapon(RoundCreature attacker, Item weapon)
    {
        var character = attacker.Character;
        var hoopak = EquippedSlots.Of(character, table)[0] is { Type: Hoopak };
        if (hoopak)
        {
            return;
        }

        var index = IndexOf(character, weapon);
        var current = character.Items[index];
        if (current.Quantity > 0)
        {
            current = current.With(_w => { _w.Quantity = unchecked((byte)(current.Quantity - AttacksMade[1])); });
            var items = character.Items.ToArray();
            items[index] = current;
            attacker.Character.Items = items;
            character = attacker.Character;
        }

        if (current.Quantity != 0)
        {
            return;
        }

        if (RangedWeapons.HasThrowableWeapon(character, table) && current.Effect != SpiritualHammer)
        {
            state.Treasure.Drop(current.With(_w => { _w.Equipped = false; }));
        }

        attacker.Character.Items = character.Items.Where((_, position) => position != index).ToArray();
    }

    private static int IndexOf(DeathKnightsCharacter character, Item item)
    {
        for (var index = 0; index < character.Items.Count; index++)
        {
            if (ReferenceEquals(character.Items[index], item) || character.Items[index] == item)
            {
                return index;
            }
        }

        throw new ArgumentException("The weapon is not one of the attacker's items.", nameof(item));
    }

    // charhlp.pas:RecalcStats on a creature in the fight.
    private void RecalcStats(RoundCreature creature) =>
        CharacterStats.Recalculate(creature.Character, table, partyMoveModifier);

    private static byte RawArmorClass(int shown) => unchecked((byte)(ArmorClassOffset - shown));

    // attacksLeft[1..2].
    private static byte AttacksLeft(RoundCreature creature, int form) => form switch
    {
        1 => creature.AttacksLeft1,
        2 => creature.AttacksLeft2,
        _ => throw new InvalidOperationException("An attack form is 1 or 2."),
    };

    private static void SetAttacksLeft(RoundCreature creature, int form, byte value)
    {
        if (form == 1)
        {
            creature.AttacksLeft1 = value;
        }
        else
        {
            creature.AttacksLeft2 = value;
        }
    }
}
