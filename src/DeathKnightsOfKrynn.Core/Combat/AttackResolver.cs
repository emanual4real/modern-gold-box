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

/// <summary>
/// cbtacts.pas (DKK): attacks. The rolls, damage and flanking are the shared <see cref="AttackRules{TCreature}"/>; this type answers what
/// they ask of DKK, and holds MakeAttack and ProcessAttackResult.
/// </summary>
public sealed class AttackResolver : IAttackHost<RoundCreature>
{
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

    private readonly CombatState state;
    private readonly TargetFinder finder;
    private readonly BaseItemTable table;
    private readonly byte partyMoveModifier;
    private readonly IAttackServices services;
    private readonly AttackRules<RoundCreature> rules;
    private int currentDamage;

    public AttackResolver(
        CombatState state,
        TargetFinder finder,
        BaseItemTable table,
        byte partyMoveModifier,
        IRandom random,
        IAttackServices services)
    {
        this.state = state;
        this.finder = finder;
        this.table = table;
        this.partyMoveModifier = partyMoveModifier;
        this.services = services;
        rules = new(this, random);
    }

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

    /// <summary>charhlp.pas:IsHelpless: a helpless effect (<see cref="HelplessRules"/>).</summary>
    public static bool IsHelpless(DeathKnightsCharacter character) =>
        character.Effects.Any(effect => HelplessRules.IsHelplessEffect((EffectKind)effect.Id));

    /// <summary>cbtacts.pas:IsBackstab, lines 1255-1280.</summary>
    public bool IsBackstab(RoundCreature attacker, RoundCreature defender) => rules.IsBackstab(attacker, defender);

    /// <summary>cbtacts.pas:ApplyRangePenalty, lines 967-990.</summary>
    public byte ApplyRangePenalty(RoundCreature attacker, RoundCreature defender, byte armorClass) =>
        rules.AddRangePenalty(attacker, defender, armorClass);

    /// <summary>fxengine.pas:AttackRoll, lines 604-629, against the defense value <paramref name="target"/>.</summary>
    public bool AttackRoll(RoundCreature attacker, RoundCreature defender, byte target) =>
        rules.RollToHit(attacker, defender, target);

    /// <summary>cbtacts.pas:CalcWeaponDamage, lines 307-321, into <see cref="CurrentDamage"/>.</summary>
    public void CalcWeaponDamage(RoundCreature attacker, RoundCreature defender, int phase)
    {
        rules.RollDamage(attacker, defender, phase);
        ElementMask = 0;
    }

    /// <summary>cbtacts.pas:RollAttacks, lines 781-870. Returns whether the attacker's turn is over.</summary>
    public bool RollAttacks(RoundCreature attacker, RoundCreature defender, bool fromBehind)
    {
        LastOutcome = rules.RollAttacks(attacker, defender, fromBehind);
        ElementMask = 0;
        return LastOutcome.Done;
    }

    int IAttackHost<RoundCreature>.AttackRoll
    {
        get => state.CurrentAttackRoll;
        set => state.CurrentAttackRoll = value;
    }

    int IAttackHost<RoundCreature>.Damage
    {
        get => CurrentDamage;
        set => CurrentDamage = value;
    }

    bool IAttackHost<RoundCreature>.IsHelpless(RoundCreature creature) => IsHelpless(creature.Character);

    int IAttackHost<RoundCreature>.Distance(RoundCreature from, RoundCreature to) => finder.Distance(from, to);

    byte? IAttackHost<RoundCreature>.ReadiedRange(RoundCreature creature) =>
        Readied(creature) is { } weapon ? table[weapon.Type].Range : null;

    // cbtacts.pas:1262-1268: no weapon, or a small blade (item types 3, 4, 17..19) or the hoopak.
    int IAttackHost<RoundCreature>.BackstabLevel(RoundCreature attacker) =>
        Readied(attacker) is null or { Type: Hoopak or 3 or 4 or (> 16 and < 20) }
            ? Math.Max(0, (int)attacker.Character.Progression.ClassLevels[(int)CharacterClass.Thief])
            : 0;

    void IAttackHost<RoundCreature>.PrepareAttack(RoundCreature attacker, RoundCreature defender)
    {
        var dimensions = defender.Character.Appearance.IconDimensions;
        if (Readied(attacker) is { } held && (dimensions > 0x80 || (dimensions & 0x07) > 1))
        {
            var weapon = table[held.Type];
            var current = attacker.Character.Combat.Current.ToArray();
            current[0] = current[0].With(profile =>
            {
                profile.Rolls = weapon.DamageRollsLarge;
                profile.Dice = weapon.DamageDiceLarge;
                profile.Modifier = unchecked((sbyte)(current[0].Modifier - (sbyte)weapon.DamageModifier + (sbyte)weapon.DamageModifierLarge));
            });
            attacker.Character.Combat.Current = current;
        }

        RecalcStats(defender);
        services.TriggerEffects(defender, DefenderArmorClass);
    }

    byte IAttackHost<RoundCreature>.FrontDefense(RoundCreature defender) => RawArmorClass(defender.Character.Combat.FrontArmorClass);

    byte IAttackHost<RoundCreature>.RearDefense(RoundCreature defender) => RawArmorClass(defender.Character.Combat.RearArmorClass);

    void IAttackHost<RoundCreature>.RemoveInvisibility(RoundCreature creature) => services.RemoveInvisibility(creature);

    void IAttackHost<RoundCreature>.ApplyAttackRollEffects(RoundCreature attacker, RoundCreature defender)
    {
        services.TriggerEffects(attacker, AttackRollAttackerCondition);
        services.TriggerEffects(defender, AttackRollDefenderCondition);
    }

    int IAttackHost<RoundCreature>.AttackBonus(RoundCreature attacker) =>
        attacker.Character.Combat.AdjustedThac0 +
        (attacker.Side == CombatSide.Player ? services.PartyThac0Modifier : services.MonsterThac0Modifier);

    AttackDice IAttackHost<RoundCreature>.Dice(RoundCreature attacker, RoundCreature defender, int form)
    {
        var profile = attacker.Character.Combat.Current[form - 1];
        return new(profile.Rolls, profile.Dice, profile.Modifier);
    }

    void IAttackHost<RoundCreature>.ApplyDamageEffects(RoundCreature attacker, RoundCreature defender)
    {
        services.TriggerEffects(attacker, WeaponDamageAttacker);
        services.TriggerEffects(defender, WeaponDamageDefender);
    }

    // The hit's sound goes out with its message (ShowAttack).
    void IAttackHost<RoundCreature>.HitLanded(RoundCreature attacker, RoundCreature defender)
    {
    }

    void IAttackHost<RoundCreature>.ProcessResult(
        RoundCreature attacker, RoundCreature defender, AttackManner manner, byte damage, byte shownDamage, bool hit) =>
        ProcessAttackResult(attacker, defender, (int)manner, damage, shownDamage, hit);

    void IAttackHost<RoundCreature>.TriggerHitEffects(RoundCreature attacker, RoundCreature defender, int form) =>
        services.TriggerEffects(attacker, form + 1);

    void IAttackHost<RoundCreature>.EndActions(RoundCreature creature) => CombatAi.EndActions(creature);

    private Item? Readied(RoundCreature creature) => EquippedSlots.Of(creature.Character, table)[0];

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
        AttackFacing.Turn(attacker, defender, fromBehind, services.IconVisible(defender));
        attacker.Target = defender;
        if (weapon is not null)
        {
            services.AnimateMissile(attacker, defender, weapon);
        }

        if (Readied(attacker) is { Type: 28 or 29 } readied)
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
            current = current.With(_w => { _w.Quantity = unchecked((byte)(current.Quantity - LastOutcome.PrimaryAttacks)); });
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
}
