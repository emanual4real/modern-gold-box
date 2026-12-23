using Krynn.Core.Characters;
namespace DeathKnightsOfKrynn.Core.Characters;

// types.pas (DKK), lines 132-210 (TCharacter). The values of Race,
// CharacterClass and CreatureStatus are those of includes/c_race.pas,
// c_class.pas and c_status.pas (DKK).

public sealed record Identity(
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
    byte ImmunityFlags);

public sealed record AbilityScore(byte Base, byte Current);

public sealed record Progression(
    IReadOnlyList<sbyte> ClassLevels,
    IReadOnlyList<sbyte> OldClassLevels,
    sbyte HighestLevel,
    int Experience,
    int OldExperience,
    ushort ExperienceAward,
    byte LevelUpReady);

public sealed record HitPoints(
    byte Current,
    byte Maximum,
    byte BaseMaximum,
    byte OldMaximum,
    byte Rolled);

/// <summary>DKK keeps only these three coin words (types.pas, lines 156-157).</summary>
public sealed record Money(ushort Steel, ushort Gems, ushort Jewelry);

public sealed record AttackProfile(byte Attacks, byte Rolls, byte Dice, sbyte Modifier);

public sealed record CombatStats(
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
    byte QuickFight);

public sealed record Appearance(
    byte IconDimensions,
    byte IconHead,
    byte IconBody,
    byte IconSize,
    byte PartyOrder,
    IReadOnlyList<byte> IconColors);

/// <summary>A filled memorized slot; <see cref="Pending"/> is bit 7 of the source's byte.</summary>
public sealed record MemorizedSpell(int Slot, byte Spell, bool Pending);

/// <summary>types.pas (DKK), lines 111-118 (TSpellBlock).</summary>
public sealed record SpellBlock(
    IReadOnlyList<MemorizedSpell> Memorized,
    IReadOnlyList<byte> Known,
    IReadOnlyList<IReadOnlyList<byte>> Slots)
{
    public const int MemorizedSlotCount = 74;
    public const int SpellCount = 114;
    public const int SpellClassCount = 4;
    public const int SpellLevelCount = 8;
}

public sealed record ScrollSpell(byte Spell, bool Pending);

/// <summary>
/// types.pas (DKK), lines 88-106 (TItem). A scroll has
/// <see cref="ScrollSpells"/>; any other item has the three bytes.
/// </summary>
public sealed record Item(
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
    IReadOnlyList<ScrollSpell>? ScrollSpells);

/// <summary>types.pas (DKK), lines 121-129 (TEffect).</summary>
public sealed record Effect(byte Id, ushort Duration, byte Strength, byte OnRemove);

public sealed record DeathKnightsCharacter(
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
    IReadOnlyList<Effect> Effects) : Krynn.Core.SavingThrows.ISavingThrower, Krynn.Core.Magic.ICasterLevelSubject
{
    int Krynn.Core.Magic.ICasterLevelSubject.CastingLevel(int classId) => Progression.ClassLevels[classId];

    int Krynn.Core.Magic.ICasterLevelSubject.CurrentLevel(int classId) => Progression.ClassLevels[classId];

    byte Krynn.Core.Magic.ICasterLevelSubject.RobeOrder => Identity.RobeOrder;

    sbyte Krynn.Core.SavingThrows.ISavingThrower.SaveBonus => Combat.SaveBonus;

    byte Krynn.Core.SavingThrows.ISavingThrower.RobeOrder => Identity.RobeOrder;

    bool Krynn.Core.SavingThrows.ISavingThrower.HasMageLevels => Progression.ClassLevels[(int)CharacterClass.Mage] > 0;

    byte Krynn.Core.SavingThrows.ISavingThrower.SaveValue(int saveType) =>
        DeathKnightsOfKrynn.Core.Combat.CombatRolls.SaveValue(this, (byte)saveType);
}
