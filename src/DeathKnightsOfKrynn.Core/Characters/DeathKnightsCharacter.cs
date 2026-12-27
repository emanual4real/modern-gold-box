using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
namespace DeathKnightsOfKrynn.Core.Characters;

// types.pas (DKK), lines 132-210 (TCharacter). The values of Race,
// CharacterClass and CreatureStatus are those of includes/c_race.pas,
// c_class.pas and c_status.pas (DKK).

public sealed partial class Identity(
    string Name,
    Race Race,
    CharacterClass CharacterClass,
    sbyte Gender,
    sbyte Alignment,
    byte KnightOrder,
    sbyte Deity,
    byte RobeOrder,
    byte CureAbility,
    ushort Age,
    byte Npc,
    byte CreatureId,
    byte TypeFlags,
    byte ImmunityFlags) { public string Name { get; set; } = Name; public Race Race { get; set; } = Race; public CharacterClass CharacterClass { get; set; } = CharacterClass; public sbyte Gender { get; set; } = Gender; public sbyte Alignment { get; set; } = Alignment; public byte KnightOrder { get; set; } = KnightOrder; public sbyte Deity { get; set; } = Deity; public byte RobeOrder { get; set; } = RobeOrder; public byte CureAbility { get; set; } = CureAbility; public ushort Age { get; set; } = Age; public byte Npc { get; set; } = Npc; public byte CreatureId { get; set; } = CreatureId; public byte TypeFlags { get; set; } = TypeFlags; public byte ImmunityFlags { get; set; } = ImmunityFlags; }

public sealed partial class Progression(
    IReadOnlyList<sbyte> ClassLevels,
    IReadOnlyList<sbyte> OldClassLevels,
    sbyte HighestLevel,
    int Experience,
    int OldExperience,
    ushort ExperienceAward,
    byte LevelUpReady) { public IReadOnlyList<sbyte> ClassLevels { get; set; } = ClassLevels; public IReadOnlyList<sbyte> OldClassLevels { get; set; } = OldClassLevels; public sbyte HighestLevel { get; set; } = HighestLevel; public int Experience { get; set; } = Experience; public int OldExperience { get; set; } = OldExperience; public ushort ExperienceAward { get; set; } = ExperienceAward; public byte LevelUpReady { get; set; } = LevelUpReady; }

public sealed partial class HitPoints(
    byte Current,
    byte Maximum,
    byte BaseMaximum,
    byte OldMaximum,
    byte Rolled) { public byte Current { get; set; } = Current; public byte Maximum { get; set; } = Maximum; public byte BaseMaximum { get; set; } = BaseMaximum; public byte OldMaximum { get; set; } = OldMaximum; public byte Rolled { get; set; } = Rolled; }

/// <summary>DKK keeps only these three coin words (types.pas, lines 156-157).</summary>
public sealed partial class Money(ushort Steel, ushort Gems, ushort Jewelry) { public ushort Steel { get; set; } = Steel; public ushort Gems { get; set; } = Gems; public ushort Jewelry { get; set; } = Jewelry; }

public sealed partial class AttackProfile(byte Attacks, byte Rolls, byte Dice, sbyte Modifier) { public byte Attacks { get; set; } = Attacks; public byte Rolls { get; set; } = Rolls; public byte Dice { get; set; } = Dice; public sbyte Modifier { get; set; } = Modifier; }

public sealed partial class CombatStats(
    byte BaseThac0,
    byte AdjustedThac0,
    int BaseArmorClass,
    int FrontArmorClass,
    int RearArmorClass,
    byte BaseMovement,
    byte CurrentMovement,
    byte AttackRate,
    byte SecondaryAttackRate,
    IReadOnlyList<AttackProfile> Unarmed,
    IReadOnlyList<AttackProfile> Current,
    IReadOnlyList<byte> SavingThrows,
    sbyte SaveBonus,
    IReadOnlyList<byte> ThiefSkills,
    sbyte LevelUndead,
    byte ClassMask,
    byte HandsEquipped,
    bool UsesStrength,
    byte SpellResistance,
    sbyte Side,
    byte QuickFight) { public byte BaseThac0 { get; set; } = BaseThac0; public byte AdjustedThac0 { get; set; } = AdjustedThac0; public int BaseArmorClass { get; set; } = BaseArmorClass; public int FrontArmorClass { get; set; } = FrontArmorClass; public int RearArmorClass { get; set; } = RearArmorClass; public byte BaseMovement { get; set; } = BaseMovement; public byte CurrentMovement { get; set; } = CurrentMovement; public byte AttackRate { get; set; } = AttackRate; public byte SecondaryAttackRate { get; set; } = SecondaryAttackRate; public IReadOnlyList<AttackProfile> Unarmed { get; set; } = Unarmed; public IReadOnlyList<AttackProfile> Current { get; set; } = Current; public IReadOnlyList<byte> SavingThrows { get; set; } = SavingThrows; public sbyte SaveBonus { get; set; } = SaveBonus; public IReadOnlyList<byte> ThiefSkills { get; set; } = ThiefSkills; public sbyte LevelUndead { get; set; } = LevelUndead; public byte ClassMask { get; set; } = ClassMask; public byte HandsEquipped { get; set; } = HandsEquipped; public bool UsesStrength { get; set; } = UsesStrength; public byte SpellResistance { get; set; } = SpellResistance; public sbyte Side { get; set; } = Side; public byte QuickFight { get; set; } = QuickFight; }

public sealed partial class Appearance(
    byte IconDimensions,
    byte IconHead,
    byte IconBody,
    byte IconSize,
    byte PartyOrder,
    IReadOnlyList<byte> IconColors) { public byte IconDimensions { get; set; } = IconDimensions; public byte IconHead { get; set; } = IconHead; public byte IconBody { get; set; } = IconBody; public byte IconSize { get; set; } = IconSize; public byte PartyOrder { get; set; } = PartyOrder; public IReadOnlyList<byte> IconColors { get; set; } = IconColors; }

/// <summary>A filled memorized slot; <see cref="Pending"/> is bit 7 of the source's byte.</summary>
public sealed partial class MemorizedSpell(int Slot, byte Spell, bool Pending) { public int Slot { get; set; } = Slot; public byte Spell { get; set; } = Spell; public bool Pending { get; set; } = Pending; }

/// <summary>types.pas (DKK), lines 111-118 (TSpellBlock).</summary>
public sealed partial class SpellBlock(
    IReadOnlyList<MemorizedSpell> Memorized,
    IReadOnlyList<byte> Known,
    IReadOnlyList<IReadOnlyList<byte>> Slots)
{
    public IReadOnlyList<MemorizedSpell> Memorized { get; set; } = Memorized;
    public IReadOnlyList<byte> Known { get; set; } = Known;
    public IReadOnlyList<IReadOnlyList<byte>> Slots { get; set; } = Slots;

    public const int MemorizedSlotCount = 74;
    public const int SpellCount = 114;
    public const int SpellClassCount = 4;
    public const int SpellLevelCount = 8;
}

public sealed partial class ScrollSpell(byte Spell, bool Pending) { public byte Spell { get; set; } = Spell; public bool Pending { get; set; } = Pending; }

/// <summary>
/// types.pas (DKK), lines 88-106 (TItem). A scroll has
/// <see cref="ScrollSpells"/>; any other item has the three bytes.
/// </summary>
public sealed partial class Item(
    string Name,
    byte Type,
    IReadOnlyList<byte> NameIds,
    sbyte Plus,
    sbyte SaveBonus,
    bool Equipped,
    byte UnidentifiedMask,
    bool Cursed,
    ushort Weight,
    byte Quantity,
    ushort Value,
    byte Charges,
    byte Effect,
    byte Special,
    IReadOnlyList<ScrollSpell>? ScrollSpells) { public string Name { get; set; } = Name; public byte Type { get; set; } = Type; public IReadOnlyList<byte> NameIds { get; set; } = NameIds; public sbyte Plus { get; set; } = Plus; public sbyte SaveBonus { get; set; } = SaveBonus; public bool Equipped { get; set; } = Equipped; public byte UnidentifiedMask { get; set; } = UnidentifiedMask; public bool Cursed { get; set; } = Cursed; public ushort Weight { get; set; } = Weight; public byte Quantity { get; set; } = Quantity; public ushort Value { get; set; } = Value; public byte Charges { get; set; } = Charges; public byte Effect { get; set; } = Effect; public byte Special { get; set; } = Special; public IReadOnlyList<ScrollSpell>? ScrollSpells { get; set; } = ScrollSpells; }

/// <summary>types.pas (DKK), lines 121-129 (TEffect).</summary>

public sealed partial class DeathKnightsCharacter(
    Identity Identity,
    CreatureStatus Status,
    bool Enabled,
    IReadOnlyList<AbilityScore> Abilities,
    byte ExceptionalStrength,
    byte BaseExceptionalStrength,
    HitPoints HitPoints,
    Progression Progression,
    Money Money,
    short SpellPreparation,
    SpellBlock? Spells,
    CombatStats Combat,
    Appearance Appearance,
    ushort Encumbrance,
    byte ItemCount,
    IReadOnlyList<Item> Items,
    IReadOnlyList<Effect> Effects) : Krynn.Core.SavingThrows.ISavingThrower, Krynn.Core.Combat.ILeadershipSubject, ModernGoldBox.Core.Characters.IPartyMember, ModernGoldBox.Core.Combat.ICombatCharacter
{
    // ICombatCharacter: what shared combat rules read (combat.pas side, enabled and hit points).
    string ModernGoldBox.Core.Combat.ICombatCharacter.Name => Identity.Name;
    bool ModernGoldBox.Core.Combat.ICombatCharacter.InPlay => Enabled;
    int ModernGoldBox.Core.Combat.ICombatCharacter.CurrentHitPoints => HitPoints.Current;
    int ModernGoldBox.Core.Combat.ICombatCharacter.MaximumHitPoints => HitPoints.Maximum;
    byte ModernGoldBox.Core.Combat.ICombatCharacter.Dexterity => Abilities[(int)DeathKnightsOfKrynn.Core.Combat.AbilityIndex.Dexterity].Current;
    byte ModernGoldBox.Core.Combat.ICombatCharacter.SecondaryAttackRate => Combat.SecondaryAttackRate;
    byte ModernGoldBox.Core.Combat.ICombatCharacter.AttackLevel => Krynn.Core.Combat.AttackLevelRules.Calculate(Progression.ClassLevels, Identity.Race);
    byte ModernGoldBox.Core.Combat.ICombatCharacter.IconDimensions => Appearance.IconDimensions;

    // IPartyMember, as charhlp.pas:DisplayCreatureName (1040-1053), PrintArmorClass and PrintHitPoints read the record.
    string ModernGoldBox.Core.Characters.IPartyMember.Name => Identity.Name;
    bool ModernGoldBox.Core.Characters.IPartyMember.InPlay => Enabled;
    bool ModernGoldBox.Core.Characters.IPartyMember.ReadyToTrain => Progression.LevelUpReady != 0;
    bool ModernGoldBox.Core.Characters.IPartyMember.IsOpponent => Combat.Side == 1;
    int ModernGoldBox.Core.Characters.IPartyMember.CurrentHitPoints => HitPoints.Current;
    int ModernGoldBox.Core.Characters.IPartyMember.MaximumHitPoints => HitPoints.Maximum;
    int ModernGoldBox.Core.Characters.IPartyMember.ArmorClass => Combat.FrontArmorClass;

    public Identity Identity { get; set; } = Identity;
    public CreatureStatus Status { get; set; } = Status;
    public bool Enabled { get; set; } = Enabled;
    public IReadOnlyList<AbilityScore> Abilities { get; set; } = Abilities;
    public byte ExceptionalStrength { get; set; } = ExceptionalStrength;
    public byte BaseExceptionalStrength { get; set; } = BaseExceptionalStrength;
    public HitPoints HitPoints { get; set; } = HitPoints;
    public Progression Progression { get; set; } = Progression;
    public Money Money { get; set; } = Money;
    public short SpellPreparation { get; set; } = SpellPreparation;
    public SpellBlock? Spells { get; set; } = Spells;
    public CombatStats Combat { get; set; } = Combat;
    public Appearance Appearance { get; set; } = Appearance;
    public ushort Encumbrance { get; set; } = Encumbrance;
    public byte ItemCount { get; set; } = ItemCount;
    public IReadOnlyList<Item> Items { get; set; } = Items;
    public IReadOnlyList<Effect> Effects { get; set; } = Effects;

    /// <summary>A copy for a save, undo or before/after comparison; every part is copied, so editing one copy leaves the other as it was.</summary>
    /// <summary>
    /// Haste aged this character a year since the last fight (DKK GDVars.agePassFlag, effhndlr.pas:1057): the next fight ends with the
    /// aging deaths. Not saved, as the source clears its flag on load (gameinit.pas:212, 322).
    /// </summary>
    public bool AgedSinceFight { get; set; }

    public DeathKnightsCharacter Clone() => new(
        Identity.Clone(),
        Status,
        Enabled,
        [.. Abilities.Select(a => a.Clone())],
        ExceptionalStrength,
        BaseExceptionalStrength,
        HitPoints.Clone(),
        Progression.Clone(),
        Money.Clone(),
        SpellPreparation,
        Spells?.Clone(),
        Combat.Clone(),
        Appearance.Clone(),
        Encumbrance,
        ItemCount,
        [.. Items.Select(i => i.Clone())],
        [.. Effects.Select(e => e.Clone())])
    {
        AgedSinceFight = AgedSinceFight,
    };

    int Krynn.Core.Magic.ICasterLevelSubject.ClassLevel(int classId) => Progression.ClassLevels[classId];

    byte Krynn.Core.Magic.ICasterLevelSubject.RobeOrder => Identity.RobeOrder;

    // ILeadershipSubject: what a knight's leadership reads (DKK cbtacts.pas:2179-2246).
    bool Krynn.Core.Combat.ILeadershipSubject.IsOkay => Status == CreatureStatus.Okay;
    bool Krynn.Core.Combat.ILeadershipSubject.IsNpc => Identity.Npc > 0x7F;
    byte Krynn.Core.Combat.ILeadershipSubject.KnightOrder => (byte)Identity.KnightOrder;
    byte Krynn.Core.Combat.ILeadershipSubject.Charisma => Abilities[(int)DeathKnightsOfKrynn.Core.Combat.AbilityIndex.Charisma].Current;
    byte Krynn.Core.Combat.ILeadershipSubject.Intelligence => Abilities[(int)DeathKnightsOfKrynn.Core.Combat.AbilityIndex.Intelligence].Current;
    bool Krynn.Core.Combat.ILeadershipSubject.QuickFight
    {
        get => Combat.QuickFight != 0;
        set => Combat.QuickFight = value ? (byte)1 : (byte)0;
    }

    sbyte Krynn.Core.SavingThrows.ISavingThrower.SaveBonus => Combat.SaveBonus;

    byte Krynn.Core.SavingThrows.ISavingThrower.RobeOrder => Identity.RobeOrder;

    bool Krynn.Core.SavingThrows.ISavingThrower.HasMageLevels => Progression.ClassLevels[(int)CharacterClass.Mage] > 0;

    byte Krynn.Core.SavingThrows.ISavingThrower.SaveValue(int saveType) =>
        DeathKnightsOfKrynn.Core.Combat.CombatRolls.SaveValue(this, (byte)saveType);
}
