using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class RateEffectService
{
    public int Apply(
        Character character,
        int rate,
        EffectModifierKind kind)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (kind is not (
            EffectModifierKind.MovementRate or
            EffectModifierKind.AttackRate))
        {
            throw new ArgumentException(
                "Rate modifiers require movement or attack rate.",
                nameof(kind));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(rate);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            rate,
            byte.MaxValue);
        var adjustedRate = (byte)rate;
        if (character.HasEffect(KnownEffectIds.Hasted))
        {
            if (character.TryMarkEffectStrengthBit(
                    KnownEffectIds.Hasted,
                    0x10))
            {
                character.Identity.Age = checked((ushort)(
                    character.Identity.Age + 1));
            }

            // The Pascal movement/attack multiplier wraps as a Byte.
            adjustedRate = unchecked((byte)(adjustedRate * 2));
        }

        if (character.HasEffect(KnownEffectIds.Slowed))
        {
            adjustedRate /= 2;
        }

        return adjustedRate;
    }
}
