using ModernGoldBox.Core.Characters;

namespace Krynn.Core.Characters;

/// <summary>
/// One ability score: the base value and the current (adjusted) one. Both Krynn games keep it as a pair of bytes (CoK types.pas TStatPair,
/// DKK types.pas:109 TStatPair); it is changed in place and copied with <see cref="Clone"/>.
/// </summary>
public sealed class AbilityScore(byte Base, byte Current) : ICharacterPart<AbilityScore>
{
    public byte Base { get; set; } = Base;

    public byte Current { get; set; } = Current;

    public AbilityScore Clone() => new(Base, Current);
}
