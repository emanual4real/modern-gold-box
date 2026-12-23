using Krynn.Core.Characters;
namespace ChampionsOfKrynn.Formats.Characters;

/// <summary>
/// One Champions of Krynn character in the JSON save format, as named
/// fields of the domain <c>Character</c>. It carries the same values the
/// original 409-byte record carried (the record's pointer fields and the
/// values the game recomputes on load are not saved).
/// </summary>
public sealed record KrynnCharacterSave(
    KrynnCharacterIdentitySave Identity,
    string Status,
    bool InPlay,
    byte CurrentHitPoints,
    byte MaximumHitPoints,
    IReadOnlyList<KrynnAbilitySave> Abilities,
    KrynnSpellbookSave Spells,
    IReadOnlyList<IReadOnlyList<byte>> SpellSlots,
    KrynnMoneySave Money,
    KrynnProgressionSave Progression,
    KrynnAppearanceSave Appearance,
    KrynnSavingThrowsSave SavingThrows,
    KrynnRuntimeSave Runtime,
    IReadOnlyList<KrynnItemSave> Items,
    IReadOnlyList<KrynnEffectSave> Effects);

public sealed record KrynnCharacterIdentitySave(
    string Name,
    string Race,
    string CharacterClass,
    sbyte Gender,
    sbyte Alignment,
    byte KnightOrder,
    sbyte Deity,
    byte RobeOrder,
    ushort Age,
    byte Npc,
    byte CreatureId,
    byte CharacterType);

/// <summary>An ability score, in the order Strength, Intelligence, Wisdom, Dexterity, Constitution, Charisma.</summary>
public sealed record KrynnAbilitySave(
    string Ability,
    byte Base,
    byte Current);

/// <summary>
/// The spells a character knows and has memorized. Spells and effects are
/// saved by the name of the shared <c>SpellKind</c> and <c>EffectKind</c>
/// lists (docs/krynn/dkk/unified-ids.md), never by number.
/// </summary>
public sealed record KrynnSpellbookSave(
    short SpellPreparation,
    IReadOnlyList<KrynnMemorizedSpellSave> Memorized,
    IReadOnlyList<string> Known);

/// <summary>A spell in one of the 58 memorized slots; empty slots are not listed.</summary>
public sealed record KrynnMemorizedSpellSave(
    int Slot,
    string Spell,
    bool Pending);

public sealed record KrynnMoneySave(
    long Silver,
    long Copper,
    long Bronze,
    long Platinum,
    long Steel,
    long Gems,
    long Jewelry);

public sealed record KrynnProgressionSave(
    byte ExceptionalStrength,
    byte BaseExceptionalStrength,
    byte LevelBucket,
    byte BaseThac0,
    sbyte HighestLevel,
    sbyte DualClassThreshold,
    byte DrainedLevels,
    byte DrainedHitPoints,
    byte MovementBase,
    int BaseArmorClass,
    bool UsesStrength,
    byte RolledHitPoints,
    int Experience,
    ushort ExperienceAward,
    byte ExperienceBonusPerHitPoint,
    IReadOnlyList<sbyte> ClassLevels,
    IReadOnlyList<sbyte> EarlierClassLevels);

public sealed record KrynnAppearanceSave(
    byte IconDimensions,
    byte IconHead,
    byte IconBody,
    byte IconSize,
    byte PartyOrder,
    IReadOnlyList<byte> IconColors);

public sealed record KrynnSavingThrowsSave(
    IReadOnlyList<byte> Values,
    sbyte Bonus);

public sealed record KrynnRuntimeSave(
    sbyte LevelUndead,
    byte AttackLevel,
    byte Modified,
    byte Attacks,
    byte SecondaryAttacks,
    IReadOnlyList<KrynnUnarmedProfileSave> Unarmed,
    IReadOnlyList<KrynnCurrentProfileSave> Current,
    byte ClassMask,
    byte HandsEquipped,
    sbyte SaveBonus,
    ushort Encumbrance,
    byte MagicResistance,
    byte TargetFlags,
    byte ItemCount,
    sbyte Hostile,
    byte QuickFight,
    byte AdjustedThac0,
    int FrontArmorClass,
    int RearArmorClass,
    byte CurrentMovement,
    IReadOnlyList<byte> ThiefSkills);

public sealed record KrynnUnarmedProfileSave(
    byte Rolls,
    byte Dice,
    sbyte Modifier);

public sealed record KrynnCurrentProfileSave(
    byte Attacks,
    byte Rolls,
    byte Dice,
    sbyte Modifier);

public sealed record KrynnItemSave(
    string Name,
    byte Type,
    sbyte Plus,
    sbyte SaveBonus,
    bool Equipped,
    byte UnidentifiedMask,
    bool Cursed,
    ushort Weight,
    byte Quantity,
    ushort Value,
    byte FirstNameId,
    byte SecondNameId,
    byte ThirdNameId,
    KrynnItemVariantSave Variant);

/// <summary>
/// The item's variant data: a standard item's charges, effect and special
/// byte, or a scroll's three spells. Exactly one of the two is present.
/// </summary>
public sealed record KrynnItemVariantSave(
    KrynnStandardItemSave? Standard,
    IReadOnlyList<KrynnScrollSpellSave>? Scroll);

/// <summary>
/// A standard item's last three record bytes. <c>Effect</c> stays a number
/// in Champions of Krynn's own numbering: the source reads that byte as an
/// effect, a spell with a pending bit, or an alignment mask by item
/// (<see cref="ChampionsOfKrynn.Core.Items.StandardItemData"/>).
/// </summary>
public sealed record KrynnStandardItemSave(
    byte Charges,
    byte Effect,
    byte Special);

public sealed record KrynnScrollSpellSave(
    string Spell,
    bool Pending);

public sealed record KrynnEffectSave(
    string Id,
    ushort Duration,
    byte Strength,
    byte OnRemove);
