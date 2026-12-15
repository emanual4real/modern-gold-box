namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// How a handler picks the saveMod it passes to ApplyEffectToTargets
/// (magic.pas:1137).
/// </summary>
public enum CombatSpellSaveModifier
{
    None,

    /// <summary>
    /// magic.pas:1352-1362 SpellHold: by spellTargetCount, 1 target
    /// -2 for spell 23 and -3 otherwise, 2 targets -1, 3 or 4 targets 0.
    /// </summary>
    HoldByTargetCount,
}
