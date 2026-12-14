namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// What cbtacts.pas SelectCombatTargets did with one pick.
/// </summary>
public enum CombatSpellPickResult
{
    /// <summary>The pick joined the targets.</summary>
    Added,

    /// <summary>
    /// A player's repeated pick: 'Already been targeted' on the bottom
    /// line (lines 1175 and 1234).
    /// </summary>
    AlreadyTargeted,

    /// <summary>
    /// A player's refused pick of the caster: 'Cannot target yourself'
    /// (line 1232).
    /// </summary>
    CannotTargetSelf,

    /// <summary>
    /// A computer's refused pick: it costs a pick or a point of weight
    /// budget and prints nothing (lines 1173 and 1236).
    /// </summary>
    Repeated,
}
