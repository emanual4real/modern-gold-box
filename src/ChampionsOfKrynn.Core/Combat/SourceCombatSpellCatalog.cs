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
            new(
                new(15),
                1,
                10,
                DiceSides: 4,
                ElementMask: 8,
                DamageMode: CombatSpellDamageMode.MagicMissiles,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(20),
                1,
                1,
                DiceCount: 1,
                DiceSides: 8,
                ElementMask: 12,
                DamageMode: CombatSpellDamageMode.CasterLevelBonus,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(51),
                3,
                4,
                DiceSides: 6,
                SaveType: 4,
                ElementMask: 4,
                DamageMode: CombatSpellDamageMode.CasterLevelDice,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(60),
                0,
                4,
                DiceCount: 1,
                DiceSides: 6,
                Modifier: 20,
                ElementMask: 4,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(65),
                0,
                12,
                DiceCount: 2,
                DiceSides: 4,
                Modifier: 2,
                ElementMask: 8,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            // magic.pas:1933-1937 SpellPotionOfSpeed: cure Slow, else
            // ResolveSpell with effect 39 for 5d4 (CalcSpellDuration,
            // lines 816-818) and "is Speedy".
            new(
                new(57),
                0,
                0,
                EffectMessage: "is Speedy",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            // magic.pas:1199-1210 SpellCureLightWounds: RestoreHitPoints
            // with 1d8, plus a 1d8 bonus rolled first when the caster's
            // deity is 4, then AnnounceHealStatus.
            new(
                new(3),
                5,
                1,
                EffectKind: CombatSpellEffectKind.Heal,
                DiceCount: 1,
                DiceSides: 8,
                DeityBonus: true,
                AnnounceHealStatus: true),
            // magic.pas:1939-1949 SpellCureSeriousWounds: 2d8 + 1 and the
            // same deity bonus.
            new(
                new(58),
                7,
                1,
                EffectKind: CombatSpellEffectKind.Heal,
                DiceCount: 2,
                DiceSides: 8,
                Modifier: 1,
                DeityBonus: true,
                AnnounceHealStatus: true),
            // SOURCE DEFECT: magic.pas:2052-2057 SpellCureCriticalWounds has
            // an empty body, so the spell is cast and spent to no effect.
            new(new(71), 8, 1),
            // magic.pas:1978-1982 SpellPotionOfHealing and 2306-2310
            // SpellHealSelf: RestoreHitPoints(2d4 + 2), "is Healed".
            new(
                new(62),
                0,
                0,
                EffectKind: CombatSpellEffectKind.Heal,
                DiceCount: 2,
                DiceSides: 4,
                Modifier: 2,
                EffectMessage: "is Healed"),
            new(
                new(99),
                0,
                0,
                EffectKind: CombatSpellEffectKind.Heal,
                DiceCount: 2,
                DiceSides: 4,
                Modifier: 2,
                EffectMessage: "is Healed"),
            new(
                new(87),
                4,
                1,
                DiceCount: 3,
                DiceSides: 10,
                ElementMask: 2,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(12),
                1,
                0,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: KnownEffectIds.StrengthBonusTwelve,
                TargetMode: CombatSpellTargetMode.AbilityEffect,
                EffectMessage: "is stronger"),
            new(
                new(13),
                1,
                0,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: new(13),
                TargetMode: CombatSpellTargetMode.AbilityEffect,
                EffectMessage: "has been reduced"),
            new(
                new(14),
                1,
                0,
                CombatAllowed: false,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: KnownEffectIds.Friends,
                TargetMode: CombatSpellTargetMode.AbilityEffect,
                EffectMessage: "is friendly"),
        ]);
}
