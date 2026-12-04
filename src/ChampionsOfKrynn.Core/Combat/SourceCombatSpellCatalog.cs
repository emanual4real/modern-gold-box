using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public static class SourceCombatSpellCatalog
{
    public static CombatSpellCatalog Create() =>
        new(
        [
            new(
                new(1),
                10,
                6,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: KnownEffectIds.Bless,
                EffectDuration: 6,
                TargetMode: CombatSpellTargetMode.OneSide),
            new(
                new(2),
                10,
                6,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: KnownEffectIds.Curse,
                EffectDuration: 6,
                TargetMode: CombatSpellTargetMode.OneSide),
            new(
                new(105),
                10,
                6,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: KnownEffectIds.Bless,
                EffectDuration: 6,
                TargetMode: CombatSpellTargetMode.OneSide),
        ]);
}
