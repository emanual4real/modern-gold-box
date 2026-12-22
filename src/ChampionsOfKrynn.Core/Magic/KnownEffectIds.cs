using ModernGoldBox.Engine.Magic;

namespace ChampionsOfKrynn.Core.Magic;

public static class KnownEffectIds
{
    public static EffectId Bless { get; } = new(EffectKind.Bless);
    public static EffectId Curse { get; } = new(EffectKind.Curse);
    public static EffectId SticksToSnakes { get; } = new(EffectKind.Snakes);
    public static EffectId ClearStinkingCloud { get; } = new(EffectKind.ClearStinkingCloud);
    public static EffectId DisarmAttacker { get; } = new(EffectKind.DisarmAttacker);
    public static EffectId SpiritualHammer { get; } = new(EffectKind.SpiritualHammer);
    public static EffectId ReviveAsMad { get; } = new(EffectKind.ReviveAsMad);
    public static EffectId Immolate { get; } = new(EffectKind.BurstAroundSelf);
    public static EffectId ZapNearbyEnemy { get; } = new(EffectKind.ZapAdjacentEnemy);
    public static EffectId CombatBonus { get; } = new(EffectKind.CombatBonus);
    public static EffectId Charm { get; } = new(EffectKind.Charm);
    public static EffectId Friends { get; } = new(EffectKind.Friends);
    public static EffectId StrengthBonus { get; } = new(EffectKind.Strength);
    public static EffectId StrengthBonusTwelve { get; } = new(EffectKind.Enlarge);
    public static EffectId ReadMagic { get; } = new(EffectKind.ReadMagic);
    public static EffectId DwarfHitBonus { get; } = new(EffectKind.DwarfThac0);
    public static EffectId DwarfGiantDefense { get; } = new(EffectKind.DwarfArmorClassVsGiants);
    public static EffectId SetAttackDamage { get; } = new(EffectKind.FixedDiceAttack);
    public static EffectId PoisonDamage { get; } = new(EffectKind.SlowPoisonHit);
    public static EffectId PoisonAttack { get; } = new(EffectKind.PoisonAttack);
    public static EffectId WeakPoisonAttack { get; } = new(EffectKind.WeakPoisonAttack);
    // effhndlr.pas:2203-2204: effectHandlers[86] is EffStrongPoisonAttack
    // (PoisonTarget -2) and [87] EffSlightPoisonAttack (+1).
    public static EffectId StrongPoisonAttack { get; } = new(EffectKind.StrongPoisonAttack);
    public static EffectId SlightPoisonAttack { get; } = new(EffectKind.SlightPoisonAttack);
    public static EffectId Shield { get; } = new(EffectKind.Shield);
    public static EffectId Silence { get; } = new(EffectKind.Silence);
    public static EffectId SlowPoison { get; } = new(EffectKind.SlowPoisonEnd);
    public static EffectId DetectInvisibility { get; } = new(EffectKind.Effect24);
    public static EffectId GenericNoOpFive { get; } = new(EffectKind.DetectMagic);
    public static EffectId DetectMagic => GenericNoOpFive;
    public static EffectId ResistCold { get; } = new(EffectKind.ResistCold);
    public static EffectId GenericNoOpNineteen { get; } = new(EffectKind.Effect19);
    public static EffectId Taunted { get; } = new(EffectKind.Effect91);
    public static EffectId Displaced { get; } = new(EffectKind.MagicCloak);
    public static EffectId GenericNoOpNinetyTwo { get; } = new(EffectKind.ImmuneFear);
    public static EffectId GenericNoOpOneHundredNine { get; } = new(EffectKind.LayOnHandsUsed);
    public static EffectId Invisibility { get; } = new(EffectKind.Invisible);
    public static EffectId ProtectionFromNormalMissiles { get; } = new(EffectKind.ProtectionFromMissiles);
    public static EffectId Prayer { get; } = new(EffectKind.Prayer);
    public static EffectId Blinking { get; } = new(EffectKind.Blinking);
    public static EffectId Helpless { get; } = new(EffectKind.Helpless);
    public static EffectId HelplessFiftyThree { get; } = new(EffectKind.Sleep);
    /// <summary>
    /// spellTbl[27] (gdconsts.pas:684-686) Snake Charm's effect; its
    /// handler is EffHelpless (effhndlr.pas:2172).
    /// </summary>
    public static EffectId SnakeCharmed { get; } = new(EffectKind.Effect51);
    public static EffectId Animated { get; } = new(EffectKind.AnimateDeadTransformation);
    public static EffectId MirrorImage { get; } = new(EffectKind.MirrorImage);
    public static EffectId Blind { get; } = new(EffectKind.Blind);
    public static EffectId Diseased { get; } = new(EffectKind.Disease);
    public static EffectId Coughing { get; } = new(EffectKind.StinkingCough);
    public static EffectId Confusion { get; } = new(EffectKind.Confused);
    public static EffectId MinorGlobe { get; } = new(EffectKind.MinorGlobe);
    public static EffectId ElfResistance { get; } = new(EffectKind.ElfResistance);
    public static EffectId HalfElfResistance { get; } = new(EffectKind.HalfElfResistance);
    public static EffectId ImmuneCold { get; } = new(EffectKind.ImmuneCold);
    public static EffectId ImmuneSleepCharm { get; } = new(EffectKind.ImmuneCharmSleep);
    public static EffectId ImmuneParalysis { get; } = new(EffectKind.ImmuneHold);
    public static EffectId Enfeebled { get; } = new(EffectKind.Enfeeble);
    public static EffectId Cursed { get; } = new(EffectKind.Cursed);
    public static EffectId FireVulnerable { get; } = new(EffectKind.FireShieldHot);
    public static EffectId ColdVulnerable { get; } = new(EffectKind.FireShieldCold);
    public static EffectId Hasted { get; } = new(EffectKind.Hasted);
    public static EffectId Slowed { get; } = new(EffectKind.Slowed);
    public static EffectId GhoulParalysis { get; } = new(EffectKind.ParalyzeNonElves);
    public static EffectId ParalyzingHit { get; } = new(EffectKind.ParalyzingTouch);
    public static EffectId ParalyzingStrike { get; } = new(EffectKind.ParalyzingStrike);
    public static EffectId Paralyzed { get; } = new(EffectKind.Held);
    public static EffectId DiseaseStrength { get; } = new(EffectKind.DiseaseStrengthLoss);
    public static EffectId DiseaseHitPoints { get; } = new(EffectKind.DiseaseHitPointLoss);
    public static EffectId Poisoned { get; } = new(EffectKind.Poisoned);
    public static EffectId RenewInvisibility { get; } = new(EffectKind.RenewInvisibility);
    public static EffectId LastingInvisibility { get; } = new(EffectKind.LastingInvisibility);
    public static EffectId RangerDamageBonus { get; } = new(EffectKind.RangerBonusDamage);
    public static EffectId TypeDamageBonus { get; } = new(EffectKind.BonusDamageVsType);
    public static EffectId Dragonlance { get; } = new(EffectKind.DamageEqualsHitPoints);
    public static EffectId Disruption { get; } = new(EffectKind.Disruption);
    public static EffectId DragonSlayer { get; } = new(EffectKind.DragonSlayerWeapon);
    public static EffectId ImmuneParalysisPoison { get; } = new(EffectKind.ImmunePoisonHold);
    public static EffectId PoisonResistance { get; } = new(EffectKind.PoisonResistance);
    public static EffectId NoneB { get; } = new(EffectKind.Effect102);
    public static EffectId CancelDamage { get; } = new(EffectKind.CancelDamage);
    public static EffectId EndTransformation { get; } = new(EffectKind.TransformationEnd);
    public static EffectId ExplodeOnRemoval { get; } = new(EffectKind.ExplodeOnEnd);
    public static EffectId NeedMagicWeapon { get; } = new(EffectKind.NeedsMagicWeapon);
    public static EffectId HolyWater { get; } = new(EffectKind.HolyWaterVulnerability);
    public static EffectId HalfPierceBash { get; } = new(EffectKind.HalfDamageFromWeaponClass);
    public static EffectId HalfSlashPierce { get; } = new(EffectKind.HalfSlashingPiercing);
    public static EffectId Regeneration { get; } = new(EffectKind.ConstitutionRegeneration);
    public static EffectId RingFireRes { get; } = new(EffectKind.RingOfFireResistance);
    public static EffectId GiantStrength { get; } = new(EffectKind.FrostGiantStrength);
    public static EffectId Feebleminded { get; } = new(EffectKind.Feebleminded);
    public static EffectId Berserk { get; } = new(EffectKind.Berserk);
    public static EffectId ConfusedBerserk { get; } = new(EffectKind.Effect107);
    public static EffectId Fear { get; } = new(EffectKind.Fear);
    public static EffectId DragonFear { get; } = new(EffectKind.FrightenAdjacent);
    public static EffectId ReflectSpell { get; } = new(EffectKind.ReflectSpell);
    public static EffectId RandomDispelMagic { get; } = new(EffectKind.RandomDispelMagic);
    public static EffectId GateInDeadAllies { get; } = new(EffectKind.GateInDeadAllies);
    public static EffectId EvilStench { get; } = new(EffectKind.EvilStench);
    public static EffectId FrightenAllEnemies { get; } = new(EffectKind.FrightenAllEnemies);
    public static EffectId ConSpellSave { get; } = new(EffectKind.ConstitutionSaveBonus);
    public static EffectId AttackPenaltyTwo { get; } = new(EffectKind.EvilStenchPenalty);
    public static EffectId AttackPenaltyOne { get; } = new(EffectKind.MinusOneAttack);
    public static EffectId RecalcLevelBucket { get; } = new(EffectKind.PaladinCureReset);
    public static EffectId CreateAcidPool { get; } = new(EffectKind.AcidPoolOnFall);
    public static EffectId RemoveAcidPool { get; } = new(EffectKind.DrainAcidPool);
    public static EffectId EndActions { get; } = new(EffectKind.Stunned);
    public static EffectId ImmuneBreath { get; } = new(EffectKind.ImmuneDragonBreath);
    public static EffectId ZapAttacker { get; } = new(EffectKind.ShockAttacker);
}
