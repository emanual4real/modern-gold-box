namespace ChampionsOfKrynn.Core.Combat;

public enum CombatSpellTargetMode
{
    Single,
    ResolvedSingle,
    OneSide,
    AbilityEffect,

    /// <summary>
    /// magic.pas:1137-1168 ApplyEffectToTargets: the spellTbl effect at
    /// caster-level strength on every target, last to first, with a save
    /// at the profile's <see cref="CombatSpellSaveModifier"/>.
    /// </summary>
    EffectToTargets,

    /// <summary>
    /// magic.pas:1237-1251 SpellCharmPerson: spellTargets[1] must be of
    /// charType 0 or 1 and iconDimensions 1 ("is unaffected" otherwise);
    /// then ResolveSpell with onRemove True and the profile's
    /// <see cref="CombatSpellStrengthMode"/>, then the Charm handler on the
    /// target's first Charm effect.
    /// </summary>
    CharmPerson,

    /// <summary>
    /// magic.pas:2109-2126 SpellConfusion: 2d8 caps spellTargetCount, then
    /// each remaining target from the first saves (type 4, modifier 0) or
    /// takes the spellTbl effect at strength 0 with the profile's message.
    /// </summary>
    Confusion,

    /// <summary>
    /// magic.pas:2147-2169 SpellFear: CollectConeTargets from the caster's
    /// cell toward the aimed cell, 3 rays reach 6, replaces the target
    /// list; each target from the first saves (type 4, modifier 0) or
    /// takes the spellTbl effect at strength 0, onRemove 1, with the
    /// profile's message, and runs in terror.
    /// </summary>
    Fear,

    /// <summary>
    /// magic.pas:2204-2221 SpellFumble: one pick saves (type 4, modifier
    /// 0) and becomes clumsy (effect 27, actions ended) or slowed (effect
    /// 42); then ResolveSpell adds the spellTbl effect again after a
    /// second save, at caster-level strength, onRemove 1, "is clumsy".
    /// </summary>
    Fumble,

    /// <summary>
    /// magic.pas:1390-1407 SpellSnakeCharm: the target list is rebuilt
    /// from every creature from partyHead with charType bit $10, in play
    /// and without effect 51, while the caster's current hit points cover
    /// its hit points; then ResolveSpell adds effect 51 with no save,
    /// "is charmed".
    /// </summary>
    SnakeCharm,

    /// <summary>
    /// magic.pas:2040-2049 SpellSticksToSnakes on spellTargets[1]: a
    /// target with levelHighest below 6 takes effect 3 through ResolveSpell
    /// at caster-level strength (no save, no message) and, when it then has
    /// effect 3, EffSticksToSnakes runs on it at once; any other target
    /// "smashes them flat".
    /// </summary>
    SticksToSnakes,

    /// <summary>
    /// magic.pas:2027-2038 SpellPoison: ResolveSpell rolls a save for each
    /// target that nothing reads, then condition 9 runs on the caster's
    /// combat target with effect 64 pending and, when that leaves it,
    /// EffPoisonAttack (PoisonTarget) poisons and kills the combat target
    /// unless it saves.
    /// </summary>
    Poison,

    /// <summary>
    /// magic.pas:1745-1762 SpellFireball (spells 47 and 64): outside a 3D
    /// map the target list is rebuilt as every creature within 2 cells of
    /// the aimed cell; then ResolveSpell deals the rolled fire damage
    /// (save for half) to each target. The dice count comes from the
    /// profile's <see cref="CombatSpellDamageMode"/>.
    /// </summary>
    Fireball,

    /// <summary>
    /// magic.pas:1440-1513 SpellStinkingCloud (spell 34): a cloud node on
    /// the four cells from the aimed cell, tracked by effect 40 on the
    /// caster; every creature inside then takes the cloud once through
    /// ConsiderTerrainEffects(creature, 1). No ResolveSpell.
    /// </summary>
    StinkingCloud,

    /// <summary>
    /// magic.pas:1913-1922 SpellLightningBolt (spell 51): the rolled
    /// electrical damage strikes the aimed cell (LightningAttackAt), then
    /// LightningPath carries the bolt 7 cells on, turning back at walls on
    /// a 3D map.
    /// </summary>
    LightningBolt,

    /// <summary>
    /// magic.pas:1964-1971 SpellJavelinOfLightning (spell 60): 1d6 + 20
    /// electrical damage strikes the chosen creature's cell, then
    /// LightningPath carries a flat 20 for 3 cells on.
    /// </summary>
    JavelinOfLightning,

    /// <summary>
    /// magic.pas:1560-1564 SpellCureBlindness (spell 37): when
    /// spellTargets[1] is blind, RemoveEffectWithMessage prints "is Cured"
    /// and removes its first Blind effect (fxengine.pas:706-716), then
    /// PrintNameStringAnim(target, 1, 'can see') flashes the target. No
    /// ResolveSpell, so no Minor Globe, save or magic resistance.
    /// </summary>
    CureBlindness,

    /// <summary>
    /// magic.pas:1707-1733 SpellRemoveCurse (spells 43, 89 and 104): when
    /// spellTargets[1] is cursed, RemoveEffectWithMessage prints "is Cured"
    /// and removes its first Cursed effect (fxengine.pas:706-716), then
    /// PrintNameStringAnim(target, 1, 'is un-cursed'). Otherwise the first
    /// cursed item is unequipped (special items run their removal handler
    /// and all six abilities are recalculated) and "has an item un-cursed"
    /// flashes the target. No ResolveSpell, so no Minor Globe, save or
    /// magic resistance.
    /// </summary>
    RemoveCurse,

    /// <summary>
    /// magic.pas:1602-1698 SpellDispelMagic (spells 41 and 46): spellTargets
    /// [1]'s timed effects (strength below 255) are each removed on a d100
    /// against the caster level and the effect's level (strength low
    /// nibble), once per target in the list, with "is affected" after any
    /// pass that removed one. Then every stinking cloud on the aimed cell
    /// and the eight around it rolls against its owner's magic-user level;
    /// one that resists is marked spent and not tried again. No
    /// ResolveSpell, so no Minor Globe, save or magic resistance.
    /// </summary>
    DispelMagic,

    /// <summary>
    /// magic.pas:1771-1791 HasteSlowLogic, for 48 Haste (magic.pas:
    /// 1793-1796, own side, Slowed cured, "is Hasted") and 55 Slow
    /// (magic.pas:1924-1927, enemy side, Hasted cured, "is Slowed"): up to
    /// caster level targets of the team are kept; one with the opposing
    /// effect only loses it ("is Cured"). The rest take the spell's effect
    /// through ResolveSpell, then condition 18 (EffHasted, EffSlow).
    /// </summary>
    HasteSlow,

    /// <summary>
    /// magic.pas:2171-2202 SpellFireShield on the caster (area 0): Hot adds
    /// effect 50 with "is protected" then 112, Cold adds 54 then 112, each
    /// through AddEffectWithMessage with its own CalcSpellDuration(85). A
    /// quick-fight caster rolls 1d10 (above 5 is Hot); any other caster
    /// answers the 'flame type: ' menu or aborts.
    /// </summary>
    FireShield,

    /// <summary>
    /// magic.pas:1952-1962 SpellGiantStrength on spellTargets[1], the
    /// caster (area 0): "is stronger" when 21 beats its base Strength, then
    /// effect 113 (Strength 21) for 1d4 * 10 + 40 either way, then
    /// RecalcAbility.
    /// </summary>
    GiantStrength,

    /// <summary>
    /// magic.pas:1374-1388 SpellSlowPoison (spell 26, combatOk 0) on
    /// spellTargets[1]: an animated target is dropped; a poisoned one gets
    /// 1 hit point when at 0, status okay and inPlay 1, then ResolveSpell
    /// (strength 255, onRemove True, 'is affected': effect 22) and effect
    /// 15 (poison damage) for 10 at strength 255. Anyone else is left
    /// alone.
    /// </summary>
    SlowPoison,

    /// <summary>
    /// magic.pas:1515-1554 SpellStrength (spell 35, combatOk 0) on
    /// spellTargets[1]: a class hit die raises Strength (or exceptional
    /// Strength for a warrior); when AdjustForNewStrength accepts it,
    /// effect 38 at strength die + 100 for CalcSpellDuration(35), then
    /// RecalcAbility. No message.
    /// </summary>
    Strength,

    /// <summary>
    /// magic.pas:1574-1587 RemoveDiseaseEffects for SpellCureDisease
    /// (spell 39, combatOk 0) on spellTargets[1]: RemoveEffectWithMessage
    /// of effect 34, then of 43 with effects 44 and 31 and a Strength
    /// recalculation. Each removal prints 'is Cured'.
    /// </summary>
    CureDisease,

    /// <summary>
    /// magic.pas:2005-2025 SpellNeutralizePoison (spell 67, combatOk 0) on
    /// spellTargets[1]: an animated target is dropped; a poisoned one gets
    /// 1 hit point when at 0, loses effects 55, 22 and 15, prints 'is
    /// unpoisoned' and is put okay and in play; anyone else prints 'is
    /// unaffected'.
    /// </summary>
    NeutralizePoison,

    /// <summary>A cone of cold damage from the caster toward the aimed cell (DKK magic.pas:2479-2491).</summary>
    ConeOfCold,

    /// <summary>Death on a failed save, else 2d8+1 damage (DKK magic.pas:2286-2303).</summary>
    SlayLiving,

    /// <summary>Entangles each picked creature that fails its save, outdoors only (DKK magic.pas:2305-2318).</summary>
    Entangle,

    /// <summary>Feeblemind: one creature saves, with a bonus or penalty by its class, or loses its intellect.</summary>
    Feeblemind,
}
