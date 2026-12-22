using ModernGoldBox.Engine.Magic;

namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellDefinition(
    SpellId Id,
    byte Level,
    byte CastClass = 0,
    string Name = "",
    byte RangeBase = 0,
    byte RangePerLevel = 0,
    ushort DurationBase = 0,
    ushort DurationPerLevel = 0,
    byte Area = 0,
    byte Targeting = 0,
    byte SaveEffect = 0,
    byte SaveType = 4,
    EffectKind Effect = EffectKind.None,
    byte CombatOk = 0,
    byte CastTime = 0,
    byte AiPriority = 0,
    byte Offensive = 0,
    byte AiRadius = 0);
