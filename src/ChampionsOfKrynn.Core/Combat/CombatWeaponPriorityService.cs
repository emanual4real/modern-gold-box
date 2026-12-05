using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatWeaponPriorityService
{
    public const byte AlignedWeaponSpecial = 0x84;

    public byte Calculate(
        Character character,
        Item item,
        BaseItemDefinition definition,
        bool targetIsUndead)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(definition);
        var priority = unchecked((byte)(
            definition.SmallDamageDice *
            definition.SmallDamageRolls));
        if (item.Plus > 0)
        {
            priority = unchecked((byte)(
                priority + item.Plus * 8));
        }
        if (definition.SmallDamageModifier > 0)
        {
            priority = unchecked((byte)(
                priority + definition.SmallDamageModifier * 2));
        }
        if (item.Type == KnownItemTypes.HolyWaterVial &&
            targetIsUndead)
        {
            priority = 8;
        }
        if ((definition.Properties & 0x08) != 0)
        {
            priority = unchecked((byte)(
                priority + (definition.RateOfFire - 1) * 2));
        }
        if (definition.Hands <= 1)
        {
            priority = unchecked((byte)(priority + 3));
        }
        if (definition.Hands +
            character.Runtime.HandsEquipped > 3)
        {
            priority = 0;
        }

        if (item.Variant is StandardItemData standard)
        {
            if (standard.Special == AlignedWeaponSpecial &&
                (standard.Effect.Value & 0x0f) !=
                (character.Identity.Alignment & 0x0f))
            {
                priority = 0;
            }
            if (standard.Effect.Value == 83)
            {
                priority = 0;
            }
        }
        if (item.Cursed)
        {
            priority = 0;
        }

        return priority;
    }
}
