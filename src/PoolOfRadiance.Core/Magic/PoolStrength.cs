using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Magic;

/// <summary>
/// OVL24.PAS:560-639: the strength affects keep a strength in their data byte: the one they gave, or with bit 7 one that
/// was less than the character's own.
/// </summary>
public static class PoolStrength
{
    private const byte Kept = 0x80;
    private const byte Offset = 100;
    private const byte Exceptional = 18;

    /// <summary>EncodeStrength: the strength and 100, or for 18 the percentile and 1.</summary>
    public static byte Encode(byte strength, byte percent) =>
        unchecked((byte)(strength == Exceptional ? percent + 1 : strength + Offset));

    /// <summary>DecodeStrength.</summary>
    public static (byte Strength, byte Percent) Decode(byte data)
    {
        var value = (byte)(data & ~Kept);
        return value <= Offset + 1 ? (Exceptional, unchecked((byte)(value - 1))) : ((byte)(value - Offset), (byte)0);
    }

    /// <summary>
    /// RaiseStrength: gives the character the strength unless it has more. The data for the affect is returned: the
    /// strength the character had, or the one offered with bit 7.
    /// </summary>
    public static (bool Raised, byte Data) Raise(PoolCharacter character, byte strength, byte percent)
    {
        ArgumentNullException.ThrowIfNull(character);
        var old = (Strength: character.Score(Ability.Strength), Percent: character.ExceptionalStrength);
        if (strength < old.Strength || (strength == Exceptional && percent < old.Percent))
        {
            return (false, unchecked((byte)(Encode(strength, percent) + Kept)));
        }

        // The first strength affect still holding its own hands its earlier strength over.
        var index = character.Effects.FindIndex(effect => IsStrength(effect) && effect.Strength < Kept);
        if (index >= 0)
        {
            var encoded = Encode(old.Strength, old.Percent);
            old = Decode(character.Effects[index].Strength);
            character.Effects[index] =
                character.Effects[index].With(copy => copy.Strength = unchecked((byte)(encoded + Kept)));
        }

        Set(character, strength, percent);
        return (true, Encode(old.Strength, old.Percent));
    }

    /// <summary>
    /// ApplyStrengthAffect (OVL12.PAS), run when a strength affect ends: the strength it kept comes back, unless another
    /// affect kept a better one, which then stands.
    /// </summary>
    public static void End(PoolCharacter character, Effect ending)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(ending);
        if (ending.Strength > Kept - 1)
        {
            return;
        }

        var (strength, percent) = Decode(ending.Strength);
        Set(character, strength, percent);
        var best = -1;
        (byte Strength, byte Percent) bestKept = (0, 0);
        for (var index = 0; index < character.Effects.Count; index++)
        {
            var effect = character.Effects[index];
            if (!IsStrength(effect) || ReferenceEquals(effect, ending))
            {
                continue;
            }

            var kept = Decode(effect.Strength);
            if (kept.Strength > bestKept.Strength ||
                (bestKept.Strength == Exceptional && kept.Percent > bestKept.Percent))
            {
                (best, bestKept) = (index, kept);
            }
        }

        if (best >= 0)
        {
            var encoded = Encode(strength, percent);
            character.Effects[best] = character.Effects[best].With(copy => copy.Strength = encoded);
            Set(character, bestKept.Strength, bestKept.Percent);
        }
    }

    // AffectEnlarge ($0C) and AffectStrength ($26).
    private static bool IsStrength(Effect effect) =>
        effect.Id == (byte)PoolMagicIds.ToEffectKind(0x0C) || effect.Id == (byte)PoolMagicIds.ToEffectKind(0x26);

    private static void Set(PoolCharacter character, byte strength, byte percent)
    {
        character.Abilities[(int)Ability.Strength] = strength;
        character.ExceptionalStrength = percent;
    }
}
