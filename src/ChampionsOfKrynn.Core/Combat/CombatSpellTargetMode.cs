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
}
