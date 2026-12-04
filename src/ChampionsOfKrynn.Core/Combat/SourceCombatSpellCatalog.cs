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
            new(
                new(4),
                5,
                1,
                EffectKind: CombatSpellEffectKind.Damage,
                DiceCount: 1,
                DiceSides: 8,
                ElementMask: 8),
            new(
                new(5),
                1,
                3,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(11),
                1,
                0,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(103),
                0,
                0,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
        ]);
}
