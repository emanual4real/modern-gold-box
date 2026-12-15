namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// A handler's own pass over spellTargets before it calls ResolveSpell,
/// clearing (setting to nil) the targets the spell cannot affect.
/// </summary>
public enum CombatSpellTargetFilter
{
    None,

    /// <summary>
    /// magic.pas:1326-1349 SpellSleep: a 4d4 budget of hit-dice costs
    /// spent in target order; an animated target, one already under
    /// effect 53, or one costing more than what is left is skipped.
    /// </summary>
    SleepHitDice,
}
