namespace ChampionsOfKrynn.Core.Magic;

public sealed record ActiveEffect(EffectId Id, ushort Duration, byte Strength, byte OnRemove);
