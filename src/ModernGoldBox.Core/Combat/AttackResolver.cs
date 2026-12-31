namespace ModernGoldBox.Core.Combat;

/// <summary>What an attack needs from the rest of the game, each the source's call named beside it.</summary>
public interface IAttackServices<TCreature, in TWeapon>
    where TCreature : CombatCreature
    where TWeapon : class
{
    /// <summary>FxEngine.TriggerEffectsWithCondition(condition, creature); the effects may change the attack state and the creature.</summary>
    void TriggerEffects(TCreature creature, int condition);

    /// <summary>
    /// GDVars.currentCharacter := creature, whom the effects consult (Invisible asks whether it sees invisible); returns the
    /// one it replaced, for the caller to put back.
    /// </summary>
    TCreature? SetCurrentCreature(TCreature? creature);

    /// <summary>FxEngine.RemoveInvisibility.</summary>
    void RemoveInvisibility(TCreature creature);

    /// <summary>FxEngine.RemoveEffectsHp0.</summary>
    void RemoveEffectsAtZeroHitPoints(TCreature creature);

    /// <summary>CharHlp.RemoveSpell(creature, spell): the spell it was casting is lost.</summary>
    void RemoveSpell(TCreature creature, byte spell);

    /// <summary>cbtacts.pas (CoK 338-343, DKK 369-375), PoR OVL13.PAS:291-297: "lost a spell" over an interrupted caster.</summary>
    void SpellLost(TCreature defender)
    {
    }

    /// <summary>The Krynn games end an interrupted caster's turn; PoR leaves it to come.</summary>
    void EndTurnOfHurtCaster(TCreature defender) => CombatAi<TCreature>.EndActions(defender);

    /// <summary>zone1^.modPartyThac0.</summary>
    sbyte PartyThac0Modifier { get; }

    /// <summary>zone1^.modMonThac0.</summary>
    sbyte MonsterThac0Modifier { get; }

    /// <summary>GDVars.teamCount[side] goes down by one.</summary>
    void TeamMemberDown(int side);

    /// <summary>CbtMap.CombatIconVisible(creature, 0).</summary>
    bool IconVisible(TCreature creature);

    /// <summary>CbtMap.CreatureDowned.</summary>
    void CreatureDowned(TCreature creature);

    /// <summary>CbtActs.AnimateMissile.</summary>
    void AnimateMissile(TCreature attacker, TCreature defender, TWeapon weapon);

    /// <summary>cbtacts.pas:911: the attacker takes its second pose as the attack starts.</summary>
    void ShowPose(TCreature attacker)
    {
    }

    /// <summary>cbtacts.pas:397: ProcessAttackResult is over, and its messages are cleared.</summary>
    void AttackReported()
    {
    }

    /// <summary>The report of one attack (CbtActs.ProcessAttackResult's text) and its sound.</summary>
    void ShowAttack(TCreature attacker, TCreature defender, int manner, byte shownDamage, bool hit);
}

/// <summary>
/// cbtacts.pas (DKK line numbers): attacks. The rolls, damage and flanking are <see cref="AttackRules{TCreature}"/>; this type holds
/// MakeAttack and ProcessAttackResult. A game derives from it to answer what they ask of its characters and items.
/// </summary>
/// <typeparam name="TWeapon">The game's item.</typeparam>
public abstract class AttackResolver<TCreature, TWeapon> : IAttackHost<TCreature>
    where TCreature : CombatCreature
    where TWeapon : class
{
    private const int DefenderArmorClass = 11;
    private const int AttackRollAttackerCondition = 10;
    private const int AttackRollDefenderCondition = 16;
    private const int WeaponDamageAttacker = 4;
    private const int WeaponDamageDefender = 5;
    private const int HitPointsZero = 13;
    private const byte RemovedStatus = 10;

    private readonly ICombatRoundState state;
    private readonly TargetFinder<TCreature> finder;
    private readonly IAttackServices<TCreature, TWeapon> services;
    private readonly AttackRules<TCreature> rules;
    private int currentDamage;

    protected AttackResolver(
        ICombatRoundState state, TargetFinder<TCreature> finder, IRandom random, IAttackServices<TCreature, TWeapon> services)
    {
        this.state = state;
        this.finder = finder;
        this.services = services;
        rules = new(this, random);
    }

    // What the game answers.

    /// <summary>GDVars.gAttackRoll.</summary>
    protected abstract int CurrentAttackRoll { get; set; }

    /// <summary>charhlp.pas:IsHelpless.</summary>
    protected abstract bool IsHelpless(TCreature creature);

    /// <summary>The weapon in the weapon slot, or null.</summary>
    protected abstract TWeapon? Readied(TCreature creature);

    /// <summary>The table range of the readied weapon, or null when nothing is readied.</summary>
    protected abstract byte? ReadiedRange(TCreature creature);

    /// <summary>CharHlp.HasRangedWeapon.</summary>
    protected abstract bool HasRangedWeapon(TCreature creature);

    /// <summary>CharHlp.HasThrowableWeapon.</summary>
    protected abstract bool HasThrowableWeapon(TCreature creature);

    /// <summary>CharHlp.FindDamagingRangedWeapon: the thrown weapon itself, or its arrows or quarrels.</summary>
    protected abstract bool FindDamagingRangedWeapon(TCreature creature, out TWeapon? weapon);

    /// <summary>How far the creature attacks: the readied weapon's table range (decision CB-11), 1 with nothing readied.</summary>
    public byte WeaponRange(TCreature creature) => ReadiedRange(creature) ?? 1;

    /// <summary>
    /// The attack the computer makes (combatai.pas:468-474, DKK): a shooter passes the weapon FindDamagingRangedWeapon finds, whose
    /// flight is shown and whose quantity the attack uses up; <paramref name="ranged"/> is false for none, and for a thrown weapon at
    /// point-blank range.
    /// </summary>
    public bool MakeComputerAttack(TCreature attacker, TCreature target, bool ranged)
    {
        TWeapon? weapon = null;
        if (ranged)
        {
            FindDamagingRangedWeapon(attacker, out weapon);
        }

        return MakeAttack(attacker, target, false, weapon);
    }

    /// <summary>
    /// The attack a player makes (cbtacts.pas:1488-1493, AimTargetMenu's attack mode): the ranged weapon FindDamagingRangedWeapon
    /// finds is passed to MakeAttack, unless a throwable weapon is used at point-blank range.
    /// </summary>
    public bool MakePlayerAttack(TCreature attacker, TCreature target)
    {
        TWeapon? weapon = null;
        if (HasRangedWeapon(attacker) && FindDamagingRangedWeapon(attacker, out weapon)
            && HasThrowableWeapon(attacker) && finder.Distance(attacker, target) == 1)
        {
            weapon = null;
        }

        return MakeAttack(attacker, target, false, weapon);
    }

    /// <summary>The thief level the creature backstabs with, or 0.</summary>
    protected abstract int BackstabLevel(TCreature attacker);

    /// <summary>The backstab test; the default is <see cref="IAttackHost{TCreature}.IsBackstab"/>'s.</summary>
    protected virtual bool CanBackstab(TCreature attacker, TCreature defender) =>
        AttackRules<TCreature>.SharedBackstab(BackstabLevel(attacker), finder.Distance(attacker, defender), attacker, defender);

    /// <summary>What a backstab takes off the rear defense value.</summary>
    protected virtual int BackstabDefenseBonus => 4;

    protected virtual int BackstabMultiplier(int thiefLevel) => AttackRules<TCreature>.BackstabMultiplier(thiefLevel);

    /// <summary>The defender turns to its attacker while it has been attacked fewer times than this.</summary>
    protected virtual int DefenderTurnLimit => 2;

    /// <summary>The first attack form takes the weapon's dice against a large target.</summary>
    protected abstract void UseLargeTargetDice(TCreature attacker, TWeapon weapon);

    /// <summary>charhlp.pas:RecalcStats on a creature in the fight.</summary>
    protected abstract void RecalcStats(TCreature creature);

    /// <summary>The stored front armor class (60 less the shown one).</summary>
    protected abstract byte FrontDefense(TCreature defender);

    /// <summary>The stored rear armor class.</summary>
    protected abstract byte RearDefense(TCreature defender);

    protected abstract int AdjustedThac0(TCreature attacker);

    protected abstract AttackDice Dice(TCreature attacker, int form);

    /// <summary>A readied weapon that shows its own missile as it attacks.</summary>
    protected abstract bool FiresOwnShot(TWeapon readied);

    /// <summary>cbtacts.pas:926-957: the attacks made use up the weapon's quantity; one that is used up leaves the character.</summary>
    protected abstract void SpendWeapon(TCreature attacker, TWeapon weapon);

    /// <summary>charhlp.pas:InflictDamage on a creature in the fight.</summary>
    public abstract void InflictDamage(TCreature creature, byte damage);

    /// <summary>GDVars.currentDamage.</summary>
    // DECIDED (user, 2026-12-25): damage below 0 is 0, in both games. The source's currentDamage is a Byte (gdvars.pas:415), so dice
    // plus a negative modifier below 0 wrap to about 250 before its ineffective test against 0 (cbtacts.pas:309-312).
    public int CurrentDamage
    {
        get => currentDamage;
        set => currentDamage = Math.Max(0, value);
    }

    /// <summary>GDVars.elementMask.</summary>
    public byte ElementMask { get; set; }

    /// <summary>What the last <see cref="RollAttacks"/> did (GDVars.attacksMade and hitsMade).</summary>
    public AttackSummary LastOutcome { get; private set; }

    /// <summary>cbtacts.pas:IsBackstab, lines 1255-1280.</summary>
    public bool IsBackstab(TCreature attacker, TCreature defender) => rules.IsBackstab(attacker, defender);

    /// <summary>cbtacts.pas:ApplyRangePenalty, lines 967-990.</summary>
    public byte ApplyRangePenalty(TCreature attacker, TCreature defender, byte armorClass) =>
        rules.AddRangePenalty(attacker, defender, armorClass);

    /// <summary>fxengine.pas:AttackRoll, lines 604-629, against the defense value <paramref name="target"/>.</summary>
    public bool AttackRoll(TCreature attacker, TCreature defender, byte target) =>
        rules.RollToHit(attacker, defender, target);

    /// <summary>cbtacts.pas:CalcWeaponDamage, lines 307-321, into <see cref="CurrentDamage"/>.</summary>
    public void CalcWeaponDamage(TCreature attacker, TCreature defender, int phase)
    {
        rules.RollDamage(attacker, defender, phase);
        ElementMask = 0;
    }

    /// <summary>cbtacts.pas:RollAttacks, lines 781-870. Returns whether the attacker's turn is over.</summary>
    public bool RollAttacks(TCreature attacker, TCreature defender, bool fromBehind)
    {
        LastOutcome = rules.RollAttacks(attacker, defender, fromBehind);
        ElementMask = 0;
        return LastOutcome.Done;
    }

    int IAttackHost<TCreature>.AttackRoll
    {
        get => CurrentAttackRoll;
        set => CurrentAttackRoll = value;
    }

    int IAttackHost<TCreature>.Damage
    {
        get => CurrentDamage;
        set => CurrentDamage = value;
    }

    bool IAttackHost<TCreature>.IsHelpless(TCreature creature) => IsHelpless(creature);

    int IAttackHost<TCreature>.Distance(TCreature from, TCreature to) => finder.Distance(from, to);

    byte? IAttackHost<TCreature>.ReadiedRange(TCreature creature) => ReadiedRange(creature);

    int IAttackHost<TCreature>.BackstabLevel(TCreature attacker) => BackstabLevel(attacker);

    bool IAttackHost<TCreature>.IsBackstab(TCreature attacker, TCreature defender) => CanBackstab(attacker, defender);

    int IAttackHost<TCreature>.BackstabDefenseBonus => BackstabDefenseBonus;

    int IAttackHost<TCreature>.BackstabMultiplier(int thiefLevel) => BackstabMultiplier(thiefLevel);

    void IAttackHost<TCreature>.PrepareAttack(TCreature attacker, TCreature defender)
    {
        var dimensions = defender.Character.IconDimensions;
        if (Readied(attacker) is { } held && (dimensions > 0x80 || (dimensions & 0x07) > 1))
        {
            UseLargeTargetDice(attacker, held);
        }

        RecalcStats(defender);
        services.TriggerEffects(defender, DefenderArmorClass);
    }

    byte IAttackHost<TCreature>.FrontDefense(TCreature defender) => FrontDefense(defender);

    byte IAttackHost<TCreature>.RearDefense(TCreature defender) => RearDefense(defender);

    void IAttackHost<TCreature>.RemoveInvisibility(TCreature creature) => services.RemoveInvisibility(creature);

    void IAttackHost<TCreature>.ApplyAttackRollEffects(TCreature attacker, TCreature defender)
    {
        services.TriggerEffects(attacker, AttackRollAttackerCondition);
        services.TriggerEffects(defender, AttackRollDefenderCondition);
    }

    int IAttackHost<TCreature>.AttackBonus(TCreature attacker) =>
        AdjustedThac0(attacker) +
        (attacker.Side == CombatSide.Player ? services.PartyThac0Modifier : services.MonsterThac0Modifier);

    AttackDice IAttackHost<TCreature>.Dice(TCreature attacker, TCreature defender, int form) => Dice(attacker, form);

    void IAttackHost<TCreature>.ApplyDamageEffects(TCreature attacker, TCreature defender)
    {
        services.TriggerEffects(attacker, WeaponDamageAttacker);
        services.TriggerEffects(defender, WeaponDamageDefender);
    }

    // The hit's sound goes out with its message (ShowAttack).
    void IAttackHost<TCreature>.HitLanded(TCreature attacker, TCreature defender)
    {
    }

    void IAttackHost<TCreature>.ProcessResult(
        TCreature attacker, TCreature defender, AttackManner manner, byte damage, byte shownDamage, bool hit) =>
        ProcessAttackResult(attacker, defender, (int)manner, damage, shownDamage, hit);

    void IAttackHost<TCreature>.TriggerHitEffects(TCreature attacker, TCreature defender, int form) =>
        services.TriggerEffects(attacker, form + 1);

    void IAttackHost<TCreature>.EndActions(TCreature creature) => CombatAi<TCreature>.EndActions(creature);

    /// <summary>
    /// cbtacts.pas:ProcessAttackResult, lines 330-400. Reports one attack and applies its result. Damage interrupts a spell
    /// being cast. A creature that goes down has its hit-point effects run and is removed from the map.
    /// </summary>
    /// <param name="manner">0 a normal attack, 1 from behind, 2 a backstab, 3 slaying a helpless creature.</param>
    public void ProcessAttackResult(TCreature attacker, TCreature defender, int manner, byte damage, byte shownDamage, bool hit)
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
                services.SpellLost(defender);
                services.RemoveSpell(defender, defender.SpellCast);
                services.EndTurnOfHurtCaster(defender);
            }
        }

        if (!defender.Character.InPlay)
        {
            services.RemoveEffectsAtZeroHitPoints(defender);
            services.TriggerEffects(defender, HitPointsZero);
            if (!defender.Character.InPlay && (byte)defender.Character.Status != RemovedStatus)
            {
                services.CreatureDowned(defender);
            }
        }

        services.AttackReported();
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
    public bool MakeAttack(TCreature attacker, TCreature defender, bool fromBehind, TWeapon? weapon)
    {
        state.RoundLimit = state.RoundNumber + 15;
        AttackFacing.Turn(attacker, defender, fromBehind, services.IconVisible(defender), DefenderTurnLimit);
        attacker.Target = defender;
        services.ShowPose(attacker);
        if (weapon is not null)
        {
            services.AnimateMissile(attacker, defender, weapon);
        }

        if (Readied(attacker) is { } readied && FiresOwnShot(readied))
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

        return done && CombatAi<TCreature>.EndActions(attacker);
    }
}
