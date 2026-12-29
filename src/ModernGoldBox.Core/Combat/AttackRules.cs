namespace ModernGoldBox.Core.Combat;

/// <summary>How an attack is made, as ProcessAttackResult takes it.</summary>
public enum AttackManner : byte
{
    Normal = 0,
    FromBehind = 1,
    Backstab = 2,
    SlayHelpless = 3,
}

/// <summary>The dice of one attack form.</summary>
public readonly record struct AttackDice(byte Rolls, byte Sides, sbyte Modifier);

/// <summary>What <see cref="AttackRules{TCreature}.RollAttacks"/> did.</summary>
/// <param name="Done">No attacks are left, or the attacker is out of play: its actions have ended.</param>
/// <param name="PrimaryAttacks">attacksMade[1].</param>
/// <param name="SecondaryAttacks">attacksMade[2].</param>
/// <param name="PrimaryHits">hitsMade[1].</param>
/// <param name="SecondaryHits">hitsMade[2].</param>
public readonly record struct AttackSummary(
    bool Done, AttackManner Manner, byte PrimaryAttacks, byte SecondaryAttacks, byte PrimaryHits, byte SecondaryHits);

/// <summary>What the attack rules need from the game: its item tables, armor classes, effects and displays.</summary>
public interface IAttackHost<in TCreature>
    where TCreature : CombatCreature
{
    /// <summary>GDVars.gAttackRoll, which the attack-roll effects change.</summary>
    int AttackRoll { get; set; }

    /// <summary>GDVars.currentDamage, which the damage effects change. The game stores what is set in its own range.</summary>
    int Damage { get; set; }

    bool IsHelpless(TCreature creature);

    /// <summary>CharHlp.CalcDistance: cells between the nearest cells of the two icons, ignoring terrain.</summary>
    int Distance(TCreature from, TCreature to);

    /// <summary>The table range of the readied weapon, or null when nothing is readied.</summary>
    byte? ReadiedRange(TCreature creature);

    /// <summary>The thief level the creature backstabs with, or 0 when it is no thief or its weapon does not allow it.</summary>
    int BackstabLevel(TCreature attacker);

    /// <summary>The weapon's large-target dice against a large defender, then RecalcStats and condition 11 on the defender.</summary>
    void PrepareAttack(TCreature attacker, TCreature defender);

    /// <summary>The stored front armor class (60 less the shown one).</summary>
    byte FrontDefense(TCreature defender);

    /// <summary>The stored rear armor class.</summary>
    byte RearDefense(TCreature defender);

    void RemoveInvisibility(TCreature creature);

    /// <summary>The attacker's condition 10, then the defender's condition 16, on <see cref="AttackRoll"/>.</summary>
    void ApplyAttackRollEffects(TCreature attacker, TCreature defender);

    /// <summary>The adjusted THAC0 plus the zone's modifier for the attacker's side.</summary>
    int AttackBonus(TCreature attacker);

    AttackDice Dice(TCreature attacker, TCreature defender, int form);

    /// <summary>The attacker's condition 4, then the defender's condition 5, on <see cref="Damage"/>.</summary>
    void ApplyDamageEffects(TCreature attacker, TCreature defender);

    /// <summary>A swing hit, before its damage is rolled.</summary>
    void HitLanded(TCreature attacker, TCreature defender);

    /// <summary>ProcessAttackResult: reports the attack and applies its damage.</summary>
    void ProcessResult(TCreature attacker, TCreature defender, AttackManner manner, byte damage, byte shownDamage, bool hit);

    /// <summary>The attacker's on-hit effects: condition 2 for the first form, 3 for the second.</summary>
    void TriggerHitEffects(TCreature attacker, TCreature defender, int form);

    /// <summary>CharHlp.EndActions.</summary>
    void EndActions(TCreature creature);

    // What the backstab rules differ in between games. The defaults are the Krynn games'.

    /// <summary>
    /// A thief next to a small defender that has been attacked more than once this round, striking the way it faces.
    /// </summary>
    bool IsBackstab(TCreature attacker, TCreature defender) =>
        AttackRules<CombatCreature>.SharedBackstab(BackstabLevel(attacker), Distance(attacker, defender), attacker, defender);

    /// <summary>What a backstab takes off the defender's rear defense value.</summary>
    int BackstabDefenseBonus => 4;

    /// <summary>What a backstab multiplies the damage by, for a thief of this level.</summary>
    int BackstabMultiplier(int thiefLevel) => AttackRules<CombatCreature>.BackstabMultiplier(thiefLevel);
}

/// <summary>
/// cbtacts.pas RollAttacks and what it calls: IsBackstab, ApplyRangePenalty, CalcWeaponDamage, NoteAttackDirection, and
/// fxengine.pas AttackRoll. Both Pascal sources agree (CoK cbtacts.pas:272-287, 773-888, 967-985, 1319-1345 and
/// fxengine.pas:562-587; DKK cbtacts.pas:307-321, 781-883, 967-990, 1255-1280 and fxengine.pas:604-629), apart from the
/// earlier class levels CoK's backstab counts (CB-7).
/// </summary>
public sealed class AttackRules<TCreature>(IAttackHost<TCreature> host, IRandom random)
    where TCreature : CombatCreature
{
    private const int SlayingDamage = 5;
    private const int WideAngle = 4;

    private readonly DiceRoller dice = new(random);

    /// <summary>The Krynn games' backstab test.</summary>
    public static bool SharedBackstab(int thiefLevel, int distance, CombatCreature attacker, CombatCreature defender)
    {
        ArgumentNullException.ThrowIfNull(defender);
        return thiefLevel > 0 &&
            defender.AttacksTaken > 1 &&
            distance < 2 &&
            (defender.Character.IconDimensions & 0x7F) <= 1 &&
            AttackFacing.Toward(attacker, defender) == defender.Facing;
    }

    /// <summary>The game's backstab test (<see cref="IAttackHost{TCreature}.IsBackstab"/>).</summary>
    public bool IsBackstab(TCreature attacker, TCreature defender) => host.IsBackstab(attacker, defender);

    /// <summary>
    /// The defense value raised for range. A ranged weapon's band is (range - 1) div 3 cells: past one band adds 2, past two
    /// adds 3 more. Melee adds nothing.
    /// </summary>
    public byte AddRangePenalty(TCreature attacker, TCreature defender, byte defense) =>
        host.ReadiedRange(attacker) is { } range and > 1
            ? unchecked((byte)(defense + RangePenalty(host.Distance(attacker, defender), range)))
            : defense;

    /// <summary>The range penalty of a ranged weapon over a distance in cells.</summary>
    public static int RangePenalty(int distance, byte range)
    {
        var band = (range - 1) / 3;
        if (distance <= band)
        {
            return 0;
        }
        return distance - band > band ? 5 : 2;
    }

    /// <summary>A d20 where 1 misses and 20 counts as 100; it hits when it is not negative and, with the attacker's bonus, reaches the defense.</summary>
    // The sources also adjust for a light level, a constant no case matches (CoK fxengine.pas:575-580, DKK 602).
    public bool RollToHit(TCreature attacker, TCreature defender, byte defense)
    {
        host.RemoveInvisibility(attacker);
        var roll = dice.Roll(1, 20);
        host.AttackRoll = roll == 20 ? 100 : roll;
        if (roll <= 1)
        {
            return false;
        }

        host.ApplyAttackRollEffects(attacker, defender);
        return host.AttackRoll >= 0 && host.AttackRoll + host.AttackBonus(attacker) >= defense;
    }

    /// <summary>One hit's damage into <see cref="IAttackHost{TCreature}.Damage"/>; a backstab multiplies it by 2 + (thief level - 1) div 4.</summary>
    public void RollDamage(TCreature attacker, TCreature defender, int form)
    {
        var weapon = host.Dice(attacker, defender, form);
        // RollDice adds Random(sides) + 1, and Random(0) draws and gives 0, so a die without sides counts 1.
        host.Damage = dice.Roll(weapon.Rolls, Math.Max(weapon.Sides, (byte)1)) + weapon.Modifier;
        host.ApplyDamageEffects(attacker, defender);
        if (IsBackstab(attacker, defender))
        {
            host.Damage *= host.BackstabMultiplier(host.BackstabLevel(attacker));
        }
    }

    public static int BackstabMultiplier(int thiefLevel) => ((thiefLevel - 1) / 4) + 2;

    /// <summary>
    /// Rolls every attack left, from the current form down to the first, until the defender drops. A helpless defender is
    /// slain outright. A miss is reported once, when nothing hit.
    /// </summary>
    // SOURCE DEFECT: CoK cbtacts.pas:799, DKK 805: with no attack left the form steps below the array against a helpless
    // defender. MakeAttack comes here only with an attack left; C# throws if there is none.
    // SOURCE DEFECT: CoK cbtacts.pas:830-856, DKK 844-861: an attacker that goes down loses the rest of that form's attacks but
    // still makes the next form's, because the loop's bounds are fixed on entry.
    public AttackSummary RollAttacks(TCreature attacker, TCreature defender, bool fromBehind)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        var made = new byte[3];
        var hits = new byte[3];
        host.Damage = 0;
        attacker.Attacked = true;
        AttackManner manner;
        bool done;
        if (host.IsHelpless(defender))
        {
            manner = AttackManner.SlayHelpless;
            while (attacker.AttacksLeft(attacker.AttackForm) == 0)
            {
                attacker.AttackForm--;
            }

            made[attacker.AttackForm]++;
            host.HitLanded(attacker, defender);
            // SOURCE DEFECT: the damage is a Byte (CoK cbtacts.pas:802, DKK 808), so 251 or more hit points wrap to 0 to 4.
            var damage = unchecked((byte)(defender.Character.CurrentHitPoints + SlayingDamage));
            host.ProcessResult(attacker, defender, manner, damage, 1, true);
            host.RemoveInvisibility(attacker);
            attacker.AttacksLeft1 = 0;
            attacker.AttacksLeft2 = 0;
            done = true;
        }
        else
        {
            host.PrepareAttack(attacker, defender);
            (manner, var defense) = ChooseDefense(attacker, defender, fromBehind);
            defense = AddRangePenalty(attacker, defender, defense);
            for (var form = attacker.AttackForm; form >= 1; form--)
            {
                while (attacker.AttacksLeft(form) > 0 && defender.Character.InPlay)
                {
                    attacker.SetAttacksLeft(form, (byte)(attacker.AttacksLeft(form) - 1));
                    attacker.AttackForm = form;
                    made[form]++;
                    if (RollToHit(attacker, defender, defense) || host.IsHelpless(defender))
                    {
                        hits[form]++;
                        Strike(attacker, defender, form, manner);
                    }
                }
            }

            if (hits[1] == 0 && hits[2] == 0)
            {
                host.ProcessResult(attacker, defender, manner, 0, 0, false);
            }

            done = attacker.AttacksLeft1 == 0 && attacker.AttacksLeft2 == 0;
            attacker.SweepTargets = 0;
        }

        done |= !attacker.Character.InPlay;
        if (done)
        {
            host.EndActions(attacker);
        }

        return new(done, manner, made[1], made[2], hits[1], hits[2]);
    }

    private void Strike(TCreature attacker, TCreature defender, int form, AttackManner manner)
    {
        host.HitLanded(attacker, defender);
        RollDamage(attacker, defender, form);
        if (defender.Character.InPlay)
        {
            var damage = unchecked((byte)host.Damage);
            host.ProcessResult(attacker, defender, manner, damage, damage, true);
        }

        if (defender.Character.InPlay && host.Damage > 0)
        {
            host.TriggerHitEffects(attacker, defender, form);
        }

        if (!attacker.Character.InPlay)
        {
            attacker.SetAttacksLeft(form, 0);
        }
    }

    private (AttackManner Manner, byte Defense) ChooseDefense(TCreature attacker, TCreature defender, bool fromBehind)
    {
        if (IsBackstab(attacker, defender))
        {
            return (AttackManner.Backstab, unchecked((byte)(host.RearDefense(defender) - host.BackstabDefenseBonus)));
        }

        return fromBehind || IsFlanked(attacker, defender)
            ? (AttackManner.FromBehind, host.RearDefense(defender))
            : (AttackManner.Normal, host.FrontDefense(defender));
    }

    /// <summary>The defender was attacked more than once, from wide angles, and faces away from the attacker.</summary>
    public static bool IsFlanked(TCreature attacker, TCreature defender) =>
        defender.AttacksTaken > 1 &&
        defender.AttackAngles > WideAngle &&
        AttackFacing.Toward(attacker, defender) == defender.Facing;
}

/// <summary>The facing and flanking bookkeeping around an attack (cbtacts.pas NoteAttackDirection and the start of MakeAttack).</summary>
public static class AttackFacing
{
    /// <summary>CharHlp.DirTowardTarget.</summary>
    public static GridDirection Toward(CombatCreature from, CombatCreature to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        return CombatGeometry.DirectionToward(from.X, from.Y, to.X, to.Y);
    }

    /// <summary>NoteAttackDirection: counts the attack on the defender and its angle for flanking. The counts are Bytes.</summary>
    public static void Note(CombatCreature attacker, CombatCreature defender)
    {
        var angle = CombatGeometry.FacingAngle(defender.Facing, Toward(defender, attacker));
        unchecked
        {
            defender.AttacksTaken++;
            defender.AttackAngles = (byte)((byte)(defender.AttackAngles + angle) % 8);
        }
    }

    /// <summary>
    /// MakeAttack: the attacker faces the defender. The defender turns to its first attacker of the round, unless the attack
    /// is from behind; one out of the view is left facing away from it.
    /// </summary>
    /// <param name="turnLimit">The defender turns while it has been attacked fewer times than this.</param>
    public static void Turn(
        CombatCreature attacker, CombatCreature defender, bool fromBehind, bool defenderVisible, int turnLimit = 2)
    {
        if (!fromBehind && defender.AttacksTaken < turnLimit)
        {
            var toward = Toward(defender, attacker);
            defender.Facing = defenderVisible ? toward : CombatGeometry.Opposite(toward);
        }

        attacker.Facing = Toward(attacker, defender);
    }
}
