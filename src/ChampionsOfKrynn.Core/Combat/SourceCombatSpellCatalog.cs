using Krynn.Core.Spells;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public static class SourceCombatSpellCatalog
{
    public static CombatSpellCatalog Create() =>
        new(
        [
            new(
                new(SpellKind.BlessCleric),
                10,
                6,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: KnownEffectIds.Bless,
                EffectDuration: 6,
                TargetMode: CombatSpellTargetMode.OneSide),
            new(
                new(SpellKind.Curse),
                10,
                6,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: KnownEffectIds.Curse,
                EffectDuration: 6,
                TargetMode: CombatSpellTargetMode.OneSide),
            new(
                new(KrynnSpells.BlessGift),
                10,
                6,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: KnownEffectIds.Bless,
                EffectDuration: 6,
                TargetMode: CombatSpellTargetMode.OneSide),
            new(
                new(SpellKind.CauseLightWounds),
                5,
                1,
                EffectKind: CombatSpellEffectKind.Damage,
                DiceCount: 1,
                DiceSides: 8,
                ElementMask: 8),
            // magic.pas:1217-1220 SpellDetection (spellDispatch 5, 11 and
            // 103, magic.pas:2633, 2639, 2731): ResolveSpell(currentSpell,
            // 0, False, 0, 0, 'is affected'). spellTbl[5], [11], [103]
            // (gdconsts.pas:618-620, 636-638, 912-914): area 0, so
            // SelectCombatTargets takes the caster (cbtacts.pas:1132-1136);
            // effect 5, no save. Checked spell by spell 2026-12-15.
            new(
                new(SpellKind.DetectMagicCleric),
                1,
                3,
                EffectMessage: "is affected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(SpellKind.DetectMagicMage),
                1,
                0,
                EffectMessage: "is affected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(KrynnSpells.DetectMagicGift),
                0,
                0,
                EffectMessage: "is affected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            // magic.pas:1222-1225 SpellProtection (spellDispatch 6, 7, 16,
            // 17, 52, 53, 69 and 101; 54 is in ResolveSpellProfiles):
            // ResolveSpell(currentSpell, 0, False, 0, 0, 'is protected').
            // spellTbl (gdconsts.pas:621-626, 651-656, 759-764, 810-812,
            // 906-908): area 4 (one pick), no save, effect 8 (6, 16), 9
            // (7, 17), 45 (52, 69, 101) or 46 (53). Effects 45 and 46 run
            // the same handlers as 8 and 9 (effhndlr.pas:2166-2167): the
            // "10' Radius" versions protect only the one target.
            // Checked spell by spell 2026-12-15.
            new(new(SpellKind.ProtectionFromEvil), 4, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(SpellKind.ProtectionFromGoodCleric), 4, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(SpellKind.ProtectionFromEvilMage), 1, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(SpellKind.ProtectionFromGoodMage), 1, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(SpellKind.ProtectionFromEvil10Radius), 3, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(SpellKind.ProtectionFromGoodRadius), 3, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(SpellKind.ProtectionEvil10Radius), 7, 3, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(new(KrynnSpells.ProtectionFromEvilRadiusGift), 3, 0, EffectMessage: "is protected",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            // magic.pas:1227-1230 SpellResistCold (spellDispatch 8):
            // ResolveSpell(currentSpell, 0, False, 0, 0,
            // 'is cold-resistant'). spellTbl[8] (gdconsts.pas:627-629):
            // area 4, no save, effect 10 for 10 a level. Checked
            // 2026-12-15.
            new(
                new(SpellKind.ResistCold),
                10,
                0,
                EffectMessage: "is cold-resistant",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(SpellKind.BurningHands),
                1,
                1,
                ElementMask: 9,
                DamageMode: CombatSpellDamageMode.CasterLevel,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(SpellKind.MagicMissile),
                1,
                10,
                DiceSides: 4,
                ElementMask: 8,
                DamageMode: CombatSpellDamageMode.MagicMissiles,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(SpellKind.ShockingGrasp),
                1,
                1,
                DiceCount: 1,
                DiceSides: 8,
                ElementMask: 12,
                DamageMode: CombatSpellDamageMode.CasterLevelBonus,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            // magic.pas:1913-1922 SpellLightningBolt (spellDispatch 51).
            // spellTbl[51]: cast time 3, range base 4 plus 1 a level, area
            // 8, saveEffect 2 with save type 4, no effect. Line 1918:
            // RollDice(caster level, 6); line 1919: elementMask $0C.
            new(
                new(SpellKind.LightningBolt),
                3,
                4,
                DiceSides: 6,
                SaveType: 4,
                ElementMask: 0x0C,
                DamageMode: CombatSpellDamageMode.CasterLevelDice,
                TargetMode: CombatSpellTargetMode.LightningBolt),
            // magic.pas:1964-1971 SpellJavelinOfLightning (spellDispatch
            // 60, magic.pas:2688). spellTbl[60]: cast time 0, range base 4
            // plus 4 a level, area 4, saveEffect 2 with save type 4, no
            // effect. Line 1968: elementMask $04; line 1969: RollDice(1, 6)
            // + 20 for the first strike.
            new(
                new(SpellKind.ItemSpell60),
                0,
                4,
                DiceCount: 1,
                DiceSides: 6,
                Modifier: 20,
                SaveType: 4,
                ElementMask: 0x04,
                TargetMode: CombatSpellTargetMode.JavelinOfLightning),
            // magic.pas:1989-1992 SpellWandOfMagicMissiles (spellDispatch
            // 65, magic.pas:2693): ResolveSpell(currentSpell, 0, False,
            // RollDamageDice(2, 4) + 2, 8, ''). spellTbl[65]
            // (gdconsts.pas:798-800): castClass 4, so GetCasterLevel gives 12
            // to any cleric or mage and 6 to anyone else
            // (charhlp.pas:1463-1518); cast time 0, range base 12, area 4,
            // saveEffect 0, no effect.
            new(
                new(SpellKind.Spell65),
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
                new(SpellKind.Spell57),
                0,
                0,
                EffectMessage: "is Speedy",
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            // magic.pas:1560-1564 SpellCureBlindness (spellDispatch 37).
            // spellTbl[37] (gdconsts.pas:715-716): cast time 10, range base
            // 0, area 4 (one pick, cbtacts.pas:1214-1216), no save, no
            // effect, combatOk 2.
            new(
                new(SpellKind.CureBlindness),
                10,
                0,
                TargetMode: CombatSpellTargetMode.CureBlindness),
            // magic.pas:1707-1733 SpellRemoveCurse (spellDispatch 43, 89
            // and 104, magic.pas:2671, 2717, 2732). spellTbl[43], [89] and
            // [104] (gdconsts.pas:733-734, 871-872, 916-917): cast time 6,
            // 4 and 6, range base 0, area 4 (one pick, cbtacts.pas:
            // 1214-1216), no save, combatOk 2, aiPriority 0. spellTbl[104]
            // has effect 2, which the handler never reads.
            new(
                new(SpellKind.RemoveCurseCleric),
                6,
                0,
                TargetMode: CombatSpellTargetMode.RemoveCurse),
            new(
                new(SpellKind.RemoveCurse),
                4,
                0,
                TargetMode: CombatSpellTargetMode.RemoveCurse),
            new(
                new(KrynnSpells.RemoveCurseGift),
                6,
                0,
                TargetMode: CombatSpellTargetMode.RemoveCurse),
            // magic.pas:1199-1210 SpellCureLightWounds: RestoreHitPoints
            // with 1d8, plus a 1d8 bonus rolled first when the caster's
            // deity is 4, then AnnounceHealStatus.
            new(
                new(SpellKind.CureLightWounds),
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
                new(SpellKind.CureSeriousWounds),
                7,
                1,
                EffectKind: CombatSpellEffectKind.Heal,
                DiceCount: 2,
                DiceSides: 8,
                Modifier: 1,
                DeityBonus: true,
                AnnounceHealStatus: true),
            // magic.pas:1978-1982 SpellPotionOfHealing and 2306-2310
            // SpellHealSelf: RestoreHitPoints(2d4 + 2), "is Healed".
            new(
                new(SpellKind.Spell62),
                0,
                0,
                EffectKind: CombatSpellEffectKind.Heal,
                DiceCount: 2,
                DiceSides: 4,
                Modifier: 2,
                EffectMessage: "is Healed"),
            new(
                new(SpellKind.Spell99),
                0,
                0,
                EffectKind: CombatSpellEffectKind.Heal,
                DiceCount: 2,
                DiceSides: 4,
                Modifier: 2,
                EffectMessage: "is Healed"),
            // magic.pas:2223-2226 SpellIceStorm (spellDispatch 87,
            // magic.pas:2715): ResolveSpell(currentSpell, 0, False,
            // RollDamageDice(3, 10), 10, ''). spellTbl[87]
            // (gdconsts.pas:864-866): cast time 4, range base 0 plus 1 a
            // level, area 10, saveEffect 0 (no save), no effect. Area 10
            // takes cbtacts.pas:1201-1210: a ground pick, then the radius
            // (10 and 7) = 2 target list with multiTarget 1. Element 10 is
            // $0A: cold ($02) and magical ($08), so the damage reads
            // "from Cold" and magic resistance can cancel it.
            new(
                new(SpellKind.IceStorm),
                4,
                0,
                DiceCount: 3,
                DiceSides: 10,
                ElementMask: 0x0A,
                TargetMode: CombatSpellTargetMode.ResolvedSingle),
            new(
                new(SpellKind.Enlarge),
                1,
                0,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: KnownEffectIds.StrengthBonusTwelve,
                TargetMode: CombatSpellTargetMode.AbilityEffect,
                EffectMessage: "is stronger"),
            new(
                new(SpellKind.Reduce),
                1,
                0,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: new(EffectKind.ReviveAsMad),
                TargetMode: CombatSpellTargetMode.AbilityEffect,
                EffectMessage: "has been reduced"),
            new(
                new(SpellKind.Friends),
                1,
                0,
                CombatAllowed: false,
                EffectKind: CombatSpellEffectKind.AddEffect,
                Effect: KnownEffectIds.Friends,
                TargetMode: CombatSpellTargetMode.AbilityEffect,
                EffectMessage: "is friendly"),
            .. ResolveSpellProfiles(),
            .. EmptyHandlerProfiles(),
            .. FromDeathKnightsProfiles(),
            .. CampOnlyProfiles(),
            DimensionDoorProfile(),
            SleepProfile(),
            .. HoldProfiles(),
            .. CharmPersonProfiles(),
            CharmMonstersProfile(),
            ConfusionProfile(),
            FearProfile(),
            FumbleProfile(),
            SnakeCharmProfile(),
            SticksToSnakesProfile(),
            CauseSeriousWoundsProfile(),
            PoisonProfile(),
            .. FireballProfiles(),
            StinkingCloudProfile(),
            .. DispelMagicProfiles(),
            .. HasteSlowProfiles(),
            FireShieldProfile(),
            GiantStrengthProfile(),
        ]);

    /// <summary>
    /// magic.pas:1952-1962 SpellGiantStrength (spellDispatch 59, magic.pas:
    /// 2687). spellTbl[59] (gdconsts.pas:780-782): castClass 4 (item),
    /// cast time 0, range 0, area 0 (the caster, cbtacts.pas:1131-1135),
    /// no save, combatOk 2. Its effect 38 is never read: the handler adds
    /// effect 113 itself.
    /// </summary>
    private static CombatSpellProfile GiantStrengthProfile() =>
        new(
            new(SpellKind.Spell59),
            0,
            0,
            TargetMode: CombatSpellTargetMode.GiantStrength);

    /// <summary>
    /// magic.pas:2171-2202 SpellFireShield (spellDispatch 85, magic.pas:
    /// 2713). spellTbl[85] (gdconsts.pas:858-860): cast time 4, range 0,
    /// area 0 (the caster, cbtacts.pas:1131-1135), duration 2 plus 1 a
    /// level, no save, effect 0 (the handler names 50, 54 and 112),
    /// combatOk 2.
    /// </summary>
    private static CombatSpellProfile FireShieldProfile() =>
        new(
            new(SpellKind.FireShield),
            4,
            0,
            TargetMode: CombatSpellTargetMode.FireShield);

    /// <summary>
    /// magic.pas:1771-1791 HasteSlowLogic through SpellHaste and SpellSlow
    /// (spellDispatch 48 and 55, magic.pas:2676, 2683). spellTbl[48] and
    /// [55] (gdconsts.pas:747-749, 768-770): cast time 3, range base 6 and
    /// 9, area 10 (ground pick, radius 2 target list, cbtacts.pas:
    /// 1201-1210), no save, effect 39 and 42, combatOk 2 and 1.
    /// </summary>
    private static IEnumerable<CombatSpellProfile> HasteSlowProfiles() =>
    [
        new(
            new(SpellKind.Haste),
            3,
            6,
            TargetMode: CombatSpellTargetMode.HasteSlow),
        new(
            new(SpellKind.Slow),
            3,
            9,
            TargetMode: CombatSpellTargetMode.HasteSlow),
    ];

    /// <summary>
    /// magic.pas:1602-1698 SpellDispelMagic (spellDispatch 41 and 46,
    /// magic.pas:2669, 2674). spellTbl[41] and [46] (gdconsts.pas:726-728,
    /// 741-743): cast time 4 and 3, range base 6 and 12, area 9 (ground
    /// pick, radius 1 target list, cbtacts.pas:1201-1210), no save,
    /// combatOk 2, aiPriority 1, offensive 1, aiRadius 1. spellTbl[46]'s
    /// durPerLevel 1 is never read by the handler.
    /// </summary>
    private static IEnumerable<CombatSpellProfile> DispelMagicProfiles() =>
    [
        new(
            new(SpellKind.DispelMagic),
            4,
            6,
            TargetMode: CombatSpellTargetMode.DispelMagic),
        new(
            new(SpellKind.DispelMagicMage),
            3,
            12,
            TargetMode: CombatSpellTargetMode.DispelMagic),
    ];

    /// <summary>
    /// magic.pas:1440-1513 SpellStinkingCloud (spellDispatch 34).
    /// spellTbl[34] (gdconsts.pas:705-707): cast time 2, range base 3,
    /// area 9 (ground pick, cbtacts.pas:1201-1210), duration 1 a level,
    /// effect 30. The handler reads none of the save or effect fields.
    /// </summary>
    private static CombatSpellProfile StinkingCloudProfile() =>
        new(
            new(SpellKind.StinkingCloud),
            2,
            3,
            TargetMode: CombatSpellTargetMode.StinkingCloud);

    /// <summary>
    /// magic.pas:1745-1762 SpellFireball, dispatched for spell 47 and for
    /// spell 64, the item fireball (magic.pas:2675, 2692): ResolveSpell
    /// (currentSpell, 0, False, RollDamageDice(range, 6), 9, '') with range
    /// the caster level for 47 and RollDice(1, 3) * 2 + 1 for 64.
    /// spellTbl[47] (gdconsts.pas:744-746): cast time 3, range base 10 plus
    /// 1 a level, area 11, saveEffect 2 (half) with save type 4, no effect.
    /// spellTbl[64] (gdconsts.pas:795-797): cast time 0, range base 7,
    /// area 11, saveEffect 2 with save type 4, no effect.
    /// </summary>
    private static IEnumerable<CombatSpellProfile> FireballProfiles() =>
    [
        new(
            new(SpellKind.Fireball),
            3,
            10,
            DiceSides: 6,
            ElementMask: 9,
            DamageMode: CombatSpellDamageMode.CasterLevelDice,
            TargetMode: CombatSpellTargetMode.Fireball),
        new(
            new(SpellKind.Spell64),
            0,
            7,
            DiceSides: 6,
            ElementMask: 9,
            DamageMode: CombatSpellDamageMode.ItemFireballDice,
            TargetMode: CombatSpellTargetMode.Fireball),
    ];

    /// <summary>
    /// magic.pas:2027-2038 SpellPoison (spellDispatch 68, magic.pas:2696).
    /// spellTbl[68] (gdconsts.pas:807-809): cast time 7, range base 0
    /// (touch: CalcSpellRange gives 1 for area 4, magic.pas:801), area 4
    /// (one pick), saveEffect 1 with save type 0, no effect.
    /// </summary>
    private static CombatSpellProfile PoisonProfile() =>
        new(
            new(SpellKind.Poison),
            7,
            0,
            TargetMode: CombatSpellTargetMode.Poison);

    /// <summary>
    /// magic.pas:1994-2002 SpellCauseSeriousWounds (spellDispatch 66,
    /// magic.pas:2694): ResolveSpell(currentSpell, 0, False,
    /// RollDamageDice(2, 8) + bonus, 8, '') with bonus 3 for a deity-4
    /// caster, else 1. spellTbl[66] (gdconsts.pas:801-803): cast time 7,
    /// range base 0 (not 255, so no attack roll), area 4 (one pick), no
    /// save, no effect.
    /// </summary>
    private static CombatSpellProfile CauseSeriousWoundsProfile() =>
        new(
            new(SpellKind.CauseSeriousWounds),
            7,
            0,
            DiceCount: 2,
            DiceSides: 8,
            ElementMask: 8,
            DamageMode: CombatSpellDamageMode.DeityFourBonus,
            TargetMode: CombatSpellTargetMode.ResolvedSingle);

    /// <summary>
    /// magic.pas:2040-2049 SpellSticksToSnakes (spellDispatch 70,
    /// magic.pas:2698). spellTbl[70] (gdconsts.pas:813-815): cast time 7,
    /// range base 3, area 4 (one pick), no save, effect 3 for 0 plus 2 a
    /// level. The handler sends no message to ResolveSpell; "smashes them
    /// flat" is its own.
    /// </summary>
    private static CombatSpellProfile SticksToSnakesProfile() =>
        new(
            new(SpellKind.SticksToSnakes),
            7,
            3,
            TargetMode: CombatSpellTargetMode.SticksToSnakes);

    /// <summary>
    /// magic.pas:1390-1407 SpellSnakeCharm (spellDispatch 27, magic.pas:2655).
    /// spellTbl[27] (gdconsts.pas:684-686): cast time 5, range base 3,
    /// area 240 (low nibble 0: SelectCombatTargets takes the caster with
    /// no pick, cbtacts.pas:1131-1136), no save, effect 51 for 0 plus 0 a
    /// level. The handler replaces the target list with its HP budget.
    /// </summary>
    private static CombatSpellProfile SnakeCharmProfile() =>
        new(
            new(SpellKind.SnakeCharm),
            5,
            3,
            EffectMessage: "is charmed",
            TargetMode: CombatSpellTargetMode.SnakeCharm);

    /// <summary>
    /// magic.pas:2204-2221 SpellFumble (spellDispatch 86, magic.pas:2714).
    /// spellTbl[86] (gdconsts.pas:861-863): cast time 4, range base 0
    /// plus 1 a level, area 4 (one pick, cbtacts.pas:1214-1216), save
    /// type 4 negating, effect 27 for 0 plus 1 a level.
    /// </summary>
    private static CombatSpellProfile FumbleProfile() =>
        new(
            new(SpellKind.Fumble),
            4,
            0,
            EffectMessage: "is clumsy",
            TargetMode: CombatSpellTargetMode.Fumble);

    /// <summary>
    /// magic.pas:2147-2169 SpellFear (spellDispatch 84, magic.pas:2712).
    /// spellTbl[84] (gdconsts.pas:855-857): cast time 4, range base 6,
    /// area 8, save type 4 negating, effect 111 for 0 plus 1 a level.
    /// Area 8 makes SelectCombatTargets (cbtacts.pas:1201-1210) set the
    /// aimed cell; the handler then replaces the target list with a cone
    /// of 3 rays and reach 6 from the caster toward that cell.
    /// </summary>
    private static CombatSpellProfile FearProfile() =>
        new(
            new(SpellKind.Fear),
            4,
            6,
            EffectMessage: "runs in terror",
            TargetMode: CombatSpellTargetMode.Fear);

    /// <summary>
    /// magic.pas:2109-2126 SpellConfusion (spellDispatch 82,
    /// magic.pas:2710). spellTbl[82] (gdconsts.pas:849-851): cast time 4,
    /// range base 12, area 11, save type 4 negating, effect 35 for 2 plus
    /// 1 a level. Area 11 makes SelectCombatTargets
    /// (cbtacts.pas:1201-1210) build a radius-3 target list around the
    /// aimed cell, which the handler cuts to 2d8 targets.
    /// </summary>
    private static CombatSpellProfile ConfusionProfile() =>
        new(
            new(SpellKind.Confusion),
            4,
            12,
            EffectMessage: "is confused",
            TargetMode: CombatSpellTargetMode.Confusion);

    /// <summary>
    /// magic.pas:2094-2107 SpellCharmMonsters (spellDispatch 81,
    /// magic.pas:2709): ApplyEffectToTargets(0, 'is charmed')
    /// (magic.pas:1137-1168), then EffCharm on each picked creature's first
    /// Charm effect. spellTbl[81] (gdconsts.pas:846-848): cast time 4,
    /// range base 6, area 5 (the 2d4 weighted picks, cbtacts.pas:1137-1180),
    /// save type 4 negating, effect 11 with durBase and durPerLevel 0, so
    /// the charm has duration 0 and never runs out by time.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: ApplyEffectToTargets passes onRemove 0
    /// (magic.pas:1166), so EffCharm's removal branch never runs and the
    /// creature's side and NPC value are not restored when the charm is
    /// removed.
    /// DECIDED (user, 2026-12-25): the source's forced save of the last listed
    /// target (magic.pas:1155-1157) applies only to a pick that passed the
    /// budget (cbtacts.pas:1170-1171).
    /// </remarks>
    private static CombatSpellProfile CharmMonstersProfile() =>
        new(
            new(SpellKind.CharmMonsters),
            4,
            6,
            EffectMessage: "is charmed",
            TargetMode: CombatSpellTargetMode.EffectToTargets,
            RunsCharmHandler: true);

    /// <summary>
    /// magic.pas:1237-1251 SpellCharmPerson (spellDispatch 10 and 106,
    /// magic.pas:2638, 2734). spellTbl (gdconsts.pas:633-635, 921-923):
    /// both cast time 1, range base 12, area 4 (one pick,
    /// cbtacts.pas:1216-1244), save type 4 negating, effect 11. Spell 10
    /// lasts 60 plus 60 a level; spell 106 has durBase and durPerLevel 0,
    /// so its Charm effect has duration 0 and never runs out by time.
    /// </summary>
    private static IEnumerable<CombatSpellProfile> CharmPersonProfiles() =>
    [
        CharmPerson(10),
        CharmPerson(106),
    ];

    private static CombatSpellProfile CharmPerson(byte spell) =>
        new(
            SpellId.FromChampions(spell),
            1,
            12,
            OnRemove: 1,
            EffectMessage: "is charmed",
            TargetMode: CombatSpellTargetMode.CharmPerson,
            StrengthMode: CombatSpellStrengthMode.CasterSideTimes128PlusLevel);

    /// <summary>
    /// magic.pas:1352-1362 SpellHold (spellDispatch 23, 49 and 94,
    /// magic.pas:2651, 2677, 2722): ApplyEffectToTargets(smod, 'is held')
    /// with smod chosen by spellTargetCount. spellTbl (gdconsts.pas):
    /// 23 Hold Person, cast time 5, range base 6, area 6 (3 picks); 49
    /// Hold Person, cast time 3, range base 12, area 7 (4 picks); 94 Hold
    /// Monsters, cast time 5, range base 0 plus 1 a level, area 7
    /// (4 picks). All three add effect 52 with save type 4 negating.
    /// The picks are SelectCombatTargets' separate picks
    /// (cbtacts.pas:1216-1244, <see cref="CombatSpellTargetSelection"/>).
    /// </summary>
    private static IEnumerable<CombatSpellProfile> HoldProfiles() =>
    [
        Hold(23, 5, 6),
        Hold(49, 3, 12),
        Hold(94, 5, 0),
    ];

    private static CombatSpellProfile Hold(
        byte spell,
        byte castTime,
        byte range) =>
        new(
            SpellId.FromChampions(spell),
            castTime,
            range,
            EffectMessage: "is held",
            TargetMode: CombatSpellTargetMode.EffectToTargets,
            SaveModifier: CombatSpellSaveModifier.HoldByTargetCount);

    /// <summary>
    /// magic.pas:1326-1349 SpellSleep (spellDispatch 21,
    /// magic.pas:2649). spellTbl[21] (gdconsts.pas:666-668): cast time 1,
    /// range base 3, area 9, no save, effect 53 for 5 rounds per level.
    /// Area 9 makes SelectCombatTargets (cbtacts.pas:1201-1210) build a
    /// radius-1 target list around the aimed cell; the handler then spends
    /// a 4d4 hit-dice budget over that list and calls ResolveSpell with
    /// "falls asleep".
    /// </summary>
    private static CombatSpellProfile SleepProfile() =>
        new(
            new(SpellKind.Sleep),
            1,
            3,
            EffectMessage: "falls asleep",
            TargetMode: CombatSpellTargetMode.ResolvedSingle,
            TargetFilter: CombatSpellTargetFilter.SleepHitDice);

    /// <summary>
    /// Group A: handlers whose body is one ResolveSpell call
    /// (magic.pas:841-874) with no damage, so the effect, duration, save
    /// and touch attack come from spellTbl. Cast time and range are the
    /// spellTbl values (gdconsts.pas:605-); a range of 255 (touch) is
    /// stored as 1, as for Cause Light Wounds above.
    /// </summary>
    private static IEnumerable<CombatSpellProfile> ResolveSpellProfiles() =>
    [
        // magic.pas:1315-1318 SpellShield.
        Resolved(19, 1, 0, "is shielded"),
        // magic.pas:1364-1367 SpellResistFire.
        Resolved(24, 5, 0, "is fire resistant"),
        // magic.pas:1369-1372 SpellSilence (25 and 102). Area 31 has low
        // nibble 15, so SelectCombatTargets (cbtacts.pas:1183-1200)
        // takes the one creature picked, or, with no creature confirmed,
        // the radius-0 list at the aimed cell
        // (CombatSpellCommand.BeginAtPosition).
        Resolved(25, 5, 12, "is silenced"),
        Resolved(102, 5, 12, "is silenced"),
        // magic.pas:1410-1414 SpellSpiritualHammer: onRemove True and no
        // message, then effect handler 23 on the target.
        new(
            new(SpellKind.SpiritualHammer),
            5,
            3,
            OnRemove: 1,
            TargetMode: CombatSpellTargetMode.ResolvedSingle,
            GrantsSpiritualHammer: true),
        // magic.pas:1217-1220 SpellDetection (29, 77).
        Resolved(29, 2, 0, "is affected"),
        Resolved(77, 3, 3, "is affected"),
        // magic.pas:1416-1419 SpellInvisibility (30, and 50 on its
        // radius-1 ground area).
        Resolved(30, 2, 0, "is invisible"),
        Resolved(50, 3, 0, "is invisible"),
        // magic.pas:1426-1433 SpellMirrorImage.
        Resolved(
            32,
            2,
            0,
            "is duplicated",
            strength: CombatSpellStrengthMode.MirrorImage),
        // magic.pas:1435-1438 SpellRayOfEnfeeblement.
        Resolved(33, 2, 1, "is weakened"),
        // magic.pas:1566-1569 SpellCauseBlindness.
        Resolved(38, 10, 1, "is blind"),
        // magic.pas:1597-1600 SpellCauseDisease: onRemove True.
        Resolved(40, 100, 1, "is diseased", onRemove: true),
        // magic.pas:1700-1705 SpellPrayer. Area 0, so in combat only the
        // caster is a target (cbtacts.pas:1128-1132).
        Resolved(
            42,
            6,
            0,
            "is praying",
            strength: CombatSpellStrengthMode.CasterLevelPlusSide),
        // magic.pas:1735-1738 SpellBestowCurse.
        Resolved(44, 6, 1, "has been cursed!"),
        // SOURCE DEFECT: spellTbl[100] (gdconsts.pas:903-905) has effect
        // 0, so ResolveSpell (magic.pas:868) adds nothing and prints
        // nothing: the second Bestow Curse is cast and spent to no effect.
        Resolved(100, 4, 0, "has been cursed!"),
        // magic.pas:1740-1743 SpellBlink.
        Resolved(45, 1, 0, "is blinking"),
        // magic.pas:1222-1225 SpellProtection.
        Resolved(54, 3, 0, "is protected"),
        // magic.pas:2228-2231 SpellMinorGlobeOfInvulnerability.
        Resolved(88, 4, 0, "is protected"),
        // magic.pas:1973-1976 SpellWandOfParalyzation.
        Resolved(61, 0, 6, "is paralyzed"),
        // magic.pas:1984-1987 SpellDustOfDisappearance. Area 7 takes
        // (7 and 3) + 1 = 4 separate picks (cbtacts.pas:1217-1247,
        // CombatSpellTargetSelection); ResolveSpell walks them in pick
        // order (magic.pas:853).
        // SOURCE DEFECT: spellTbl[63] (gdconsts.pas:792-794) gives effect
        // 71, whose handler is EffReflectSpell (effhndlr.pas:2192,
        // 1579-1597), not invisibility (effect 25, which the target veto
        // reads, fxengine.pas:375-377). The targets print "is invisible"
        // but are not invisible; they reflect spells aimed at them
        // instead. Kept as in the source.
        Resolved(63, 0, 0, "is invisible"),
        // magic.pas:2278-2291 SpellImmuneBreath, SpellImmuneParalysis and
        // SpellTurnInvisible pass an empty message, so nothing prints
        // when the effect is taken (fxengine.pas:1051).
        Resolved(95, 10, 0, null),
        Resolved(96, 10, 0, null),
        Resolved(97, 0, 0, null),
    ];

    /// <summary>
    /// Handlers with empty bodies in this release (spellDispatch,
    /// magic.pas:2629-2735). CastSpell (magic.pas:907-985) still targets by
    /// the spell's area, prints "casts", turns the caster, animates,
    /// removes the spell and calls the handler, so the spell is cast and
    /// spent to no effect. Cast time and range are the spellTbl values
    /// (gdconsts.pas:605-); a range of 255 (touch) is stored as 1.
    /// </summary>
    /// <summary>
    /// The spells CoK's source leaves empty that have DKK's handler. DECIDED (user, 2026-12-24, MG-1): DKK code for both games.
    /// </summary>
    private static IEnumerable<CombatSpellProfile> FromDeathKnightsProfiles() =>
    [
        // magic.pas:2227-2236 (DKK) SpellCureCriticalWounds: 3d8 plus 3, plus 1d8 for deity 4. CoK magic.pas:2052-2057 is empty.
        new(
            new(SpellKind.CureCriticalWounds),
            8,
            1,
            EffectKind: CombatSpellEffectKind.Heal,
            DiceCount: 3,
            DiceSides: 8,
            Modifier: 3,
            DeityBonus: true,
            AnnounceHealStatus: true),
        // DECIDED (user, 2026-12-24, MG-1): DKK's Dispel Evil (magic.pas:2253-2258, DKK), its spell table's effect 34 included; CoK
        // magic.pas:2061 is empty.
        Resolved(73, 8, 0, "is affected") with { CasterEffect = EffectKind.DispellingEvil },
        // magic.pas:2260-2263 (DKK) SpellFlameStrike: 6d8 magical fire, save for half. CoK magic.pas:2063 is empty.
        new(
            new(SpellKind.FlameStrike),
            8,
            6,
            DiceCount: 6,
            DiceSides: 8,
            ElementMask: 0x09,
            TargetMode: CombatSpellTargetMode.ResolvedSingle),
        // magic.pas:2286-2303 (DKK) SpellSlayLiving. CoK magic.pas:2072-2077 is empty.
        new(new(SpellKind.SlayLiving), 10, 3, TargetMode: CombatSpellTargetMode.SlayLiving),
        // magic.pas:2305-2318 (DKK) SpellEntangle. CoK magic.pas:2079-2088 is empty.
        new(new(SpellKind.Entangle), 3, 8, TargetMode: CombatSpellTargetMode.Entangle, EffectMessage: "is entangled"),
        // DECIDED (user, 2026-12-25, MG-1): DKK's Faerie Fire (magic.pas:2320-2323, DKK); CoK magic.pas:2090 is empty.
        new(new(SpellKind.FaerieFire), 3, 8, TargetMode: CombatSpellTargetMode.EffectToTargets, EffectMessage: "is highlighted"),
        // DECIDED (user, 2026-12-25, MG-1): DKK's Invisibility to Animals (magic.pas:2325-2328, DKK); CoK magic.pas:2092 is empty.
        new(new(SpellKind.InvisibilityToAnimals), 4, 1, TargetMode: CombatSpellTargetMode.ResolvedSingle, EffectMessage: "is invisible"),
        // DECIDED (user, 2026-12-25): DQK's Feeblemind (spellfx.c:1224-1251, DQK); CoK magic.pas:2267-2276 is empty.
        new(new(SpellKind.Feeblemind), 5, 16, TargetMode: CombatSpellTargetMode.Feeblemind),
        // magic.pas:2479-2491 (DKK) SpellConeOfCold. CoK magic.pas:2256-2265 is empty.
        new(new(SpellKind.ConeOfCold), 5, 6, ElementMask: 0x0A, TargetMode: CombatSpellTargetMode.ConeOfCold),
    ];

    private static IEnumerable<CombatSpellProfile> EmptyHandlerProfiles() =>
    [
        // SOURCE DEFECT: magic.pas:1556-1558 SpellAnimateDead has an empty
        // body (spellDispatch 36 and 90, magic.pas:2664, 2718).
        EmptyHandler(36, 0, 5),
        EmptyHandler(90, 5, 1),
        // DECIDED (user, 2026-12-24, MG-13): DKK's Restoration (magic.pas:1459-1516, DKK) in both games. It gives back a drained level,
        // and nothing drains one in CoK, so it does nothing here; CoK's handler (magic.pas:1929-1931) is empty.
        EmptyHandler(56, 6, 0),
        // SOURCE DEFECT: magic.pas:2059 SpellCauseCriticalWounds has an
        // empty body.
        EmptyHandler(72, 8, 1),
        // DECIDED (user, 2026-12-24, MG-1): magic.pas:2233-2254 SpellCloudkill is empty in CoK; DKK's cloud (magic.pas
        // SpellStinkingCloud, DKK, 9 cells) is cast instead.
        StinkingCloudProfile() with { Spell = new(SpellKind.Cloudkill) },
        // SOURCE DEFECT: magic.pas:2293-2304 SpellConeBlast (item spell
        // 98) has an empty body.
        EmptyHandler(98, 0, 3),
    ];

    /// <summary>
    /// The spells with combatOk 0 (gdconsts.pas:645-647, 657-659, 669-671,
    /// 681-683, 696-698, 708-710, 720-722, 804-806, 828-830; 14 Friends is
    /// listed with Enlarge and Reduce). CastSpellCombat refuses them
    /// ('Camp Only Spell', cbtacts.pas:1271-1275), so they are marked
    /// CombatAllowed false, but viewchar.pas:760-824 UseItem never checks
    /// combatOk: a scroll or item casts one through Magic.CastSpell, whose
    /// SelectCombatTargets (cbtacts.pas:1114-1248) aims it by its area and
    /// whose spellDispatch runs the same handler as in camp. Cast time and
    /// range are the spellTbl values; UseItem never delays a cast.
    /// </summary>
    private static IEnumerable<CombatSpellProfile> CampOnlyProfiles() =>
    [
        // magic.pas:1217-1220 SpellDetection (spellDispatch 18 and 22,
        // magic.pas:2646, 2650): ResolveSpell(currentSpell, 0, False, 0, 0,
        // 'is affected'). Area 0: the caster. Effects 16 and 19.
        CampOnly(Resolved(18, 10, 0, "is affected")),
        CampOnly(Resolved(22, 5, 0, "is affected")),
        // magic.pas:1374-1388 SpellSlowPoison. Area 4: one pick.
        CampOnly(new(
            new(SpellKind.SlowPoison),
            1,
            0,
            TargetMode: CombatSpellTargetMode.SlowPoison)),
        // magic.pas:1421-1424 SpellKnock: ResolveSpell(currentSpell, 0,
        // False, 0, 0, 'Knock-Knock'). spellTbl[31] has effect 0, so
        // ResolveSpell (magic.pas:868) adds and prints nothing: cast and
        // spent to no effect.
        CampOnly(Resolved(31, 1, 0, "Knock-Knock")),
        // magic.pas:1515-1554 SpellStrength. Area 0: the caster.
        CampOnly(new(
            new(SpellKind.Strength),
            10,
            0,
            TargetMode: CombatSpellTargetMode.Strength)),
        // magic.pas:1589-1595 SpellCureDisease. Area 0: the caster.
        CampOnly(new(
            new(SpellKind.CureDisease),
            100,
            0,
            TargetMode: CombatSpellTargetMode.CureDisease)),
        // magic.pas:2005-2025 SpellNeutralizePoison. Area 0: the caster.
        CampOnly(new(
            new(SpellKind.NeutralizePoison),
            7,
            0,
            TargetMode: CombatSpellTargetMode.NeutralizePoison)),
        // magic.pas:2265-2284 (DKK) SpellRaiseDead acts on a dead creature, which the camp picks (MG-1); through an item in a
        // fight its area 0 takes the living caster, so nothing happens.
        CampOnly(EmptyHandler(75, 10, 0)),
    ];

    private static CombatSpellProfile CampOnly(
        CombatSpellProfile profile) =>
        profile with { CombatAllowed = false };

    /// <summary>
    /// magic.pas:2128-2145 SpellDimensionDoor (spellDispatch 83,
    /// magic.pas:2711). Cast time 1 and range base 0 are the spellTbl
    /// values (KnownSpellDefinitions); the cast range is 3 per level
    /// (CalculateSpellRange). Area 8 makes SelectCombatTargets
    /// (cbtacts.pas:1201-1210) aim at a ground cell.
    /// </summary>
    private static CombatSpellProfile DimensionDoorProfile() =>
        new(
            new(SpellKind.DimensionDoor),
            1,
            0,
            TeleportsCaster: true);

    private static CombatSpellProfile EmptyHandler(
        byte spell,
        byte castTime,
        byte range) =>
        new(
            SpellId.FromChampions(spell),
            castTime,
            range,
            EmptySourceHandler: true);

    private static CombatSpellProfile Resolved(
        byte spell,
        byte castTime,
        byte range,
        string? message,
        bool onRemove = false,
        CombatSpellStrengthMode strength =
            CombatSpellStrengthMode.CasterLevel) =>
        new(
            SpellId.FromChampions(spell),
            castTime,
            range,
            OnRemove: onRemove ? (byte)1 : (byte)0,
            EffectMessage: message,
            TargetMode: CombatSpellTargetMode.ResolvedSingle,
            StrengthMode: strength);
}
