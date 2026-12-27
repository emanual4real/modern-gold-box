namespace ModernGoldBox.Core.Characters;

/// <summary>
/// One active effect on a creature (types.pas TEffectRec, CoK, and TEffect, DKK: the same four fields). The id is the unified
/// number (<see cref="Magic.EffectKind"/>), which is DKK's own number for every effect DKK has.
/// </summary>
/// <param name="Id">The effect.</param>
/// <param name="Duration">Minutes left; 0 for no end.</param>
/// <param name="Strength">What the effect's handler reads from it.</param>
/// <param name="OnRemove">Not 0 when the handler runs as the effect is taken away.</param>
public sealed class Effect(byte Id, ushort Duration, byte Strength, byte OnRemove) : ICharacterPart<Effect>
{
    public byte Id { get; set; } = Id;

    public ushort Duration { get; set; } = Duration;

    public byte Strength { get; set; } = Strength;

    public byte OnRemove { get; set; } = OnRemove;

    public Effect Clone() => (Effect)MemberwiseClone();
}
