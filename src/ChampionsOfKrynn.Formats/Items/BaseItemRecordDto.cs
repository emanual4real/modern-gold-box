namespace ChampionsOfKrynn.Formats.Items;

public sealed record BaseItemRecordDto(
    byte Slot,
    byte Hands,
    byte LargeDamageRolls,
    byte LargeDamageDice,
    sbyte LargeDamageModifier,
    byte RateOfFire,
    byte ArmorDescription,
    byte DefenseFlags,
    byte WeaponFlag,
    byte SmallDamageRolls,
    byte SmallDamageDice,
    sbyte SmallDamageModifier,
    byte Range,
    byte ClassMask,
    byte Properties,
    byte PropertiesTail);
