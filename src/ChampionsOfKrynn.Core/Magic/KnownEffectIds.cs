namespace ChampionsOfKrynn.Core.Magic;

public static class KnownEffectIds
{
    public static EffectId PoisonDamage { get; } = new(15);
    public static EffectId SlowPoison { get; } = new(22);
    public static EffectId Animated { get; } = new(32);
    public static EffectId Blind { get; } = new(33);
    public static EffectId Cursed { get; } = new(36);
    public static EffectId Hasted { get; } = new(39);
    public static EffectId Slowed { get; } = new(42);
    public static EffectId Poisoned { get; } = new(55);
    public static EffectId Feebleminded { get; } = new(68);
}
