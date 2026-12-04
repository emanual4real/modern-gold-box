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
                EffectMessage: "is affected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(11),
                1,
                0,
                EffectMessage: "is affected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(103),
                0,
                0,
                EffectMessage: "is affected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(6), 4, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(7), 4, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(16), 1, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(17), 1, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(52), 3, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(53), 3, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(69), 7, 3, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(101), 3, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(8),
                10,
                0,
                EffectMessage: "is cold-resistant",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(9),
                1,
                1,
                ElementMask: 9,
                DamageMode: CombatSpellDamageMode.CasterLevel,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
        ]);
}
