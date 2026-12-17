using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class RateEffectService
{
    /// <summary>
    /// fxengine.pas:459-461 condition 18: EffHasted (effhndlr.pas:1124-1132)
    /// then EffSlow (effhndlr.pas:1240-1243) on the Byte
    /// moveAttackMultiplier, so Haste doubles with wrap before Slow halves.
    /// </summary>
    /// <param name="onAged">
    /// Called when this trigger is Haste's first: the source prints
    /// PrintCreatureMessage(creature, 'ages', 10, True) there.
    /// </param>
    /// <param name="applyAging">
    /// False for a port-only rate query with no source trigger; it leaves
    /// the strength bit and age untouched.
    /// </param>
    public int Apply(
        Character character,
        int rate,
        EffectModifierKind kind,
        Action? onAged = null,
        bool applyAging = true)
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
            // effhndlr.pas:1126-1130: the first node's strength bit $10
            // marks the one-time aging; the bit is clear, so adding $10 is
            // the same as setting it. age is a Word and Inc wraps.
            if (applyAging &&
                character.TryMarkEffectStrengthBit(
                    KnownEffectIds.Hasted,
                    0x10))
            {
                onAged?.Invoke();
                character.Identity.Age = unchecked((ushort)(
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
