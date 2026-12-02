using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Items;

public sealed class BaseItemRecordMapper
{
    public BaseItemDefinition ToDomain(
        BaseItemRecordDto record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return new(
            record.Slot,
            record.Hands,
            record.LargeDamageRolls,
            record.LargeDamageDice,
            record.LargeDamageModifier,
            record.RateOfFire,
            record.ArmorDescription,
            record.DefenseFlags,
            record.WeaponFlag,
            record.SmallDamageRolls,
            record.SmallDamageDice,
            record.SmallDamageModifier,
            record.Range,
            record.ClassMask,
            record.Properties);
    }

    public BaseItemRecordDto ToRecord(
        BaseItemDefinition definition,
        byte propertiesTail = 0)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return new(
            definition.Slot,
            definition.Hands,
            definition.LargeDamageRolls,
            definition.LargeDamageDice,
            definition.LargeDamageModifier,
            definition.RateOfFire,
            definition.ArmorDescription,
            definition.DefenseFlags,
            definition.WeaponFlag,
            definition.SmallDamageRolls,
            definition.SmallDamageDice,
            definition.SmallDamageModifier,
            definition.Range,
            definition.ClassMask,
            definition.Properties,
            propertiesTail);
    }
}
