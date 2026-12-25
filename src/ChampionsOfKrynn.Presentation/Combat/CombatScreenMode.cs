namespace ChampionsOfKrynn.Presentation.Combat;

public enum CombatScreenMode
{
    Begin,
    Commands,
    View,
    Target,
    Move,
    FleeConfirmation,
    AllyAttackConfirmation,
    ContinueBattleConfirmation,
    CastSpell,
    CastTarget,
    UseItem,
    UseTarget,
    ManualTarget,
    Done,
    Speed,
    Complete,

    /// <summary>magic.pas:2182 SpellFireShield's 'flame type: ' Hot Cold.</summary>
    FireShieldFlame,

    /// <summary>magic.pas:2197 SpellFireShield's 'Abort spell? ' Yes No.</summary>
    FireShieldAbort,

    /// <summary>
    /// magic.pas:984 CastSpell's 'Abort Spell? ' Yes No, when the player
    /// leaves the aim menu of a spell resolving after its cast delay.
    /// </summary>
    QueuedSpellAbort,

    /// <summary>The aging deaths' messages (DKK combat.pas:123-185), after the battle and before it is left.</summary>
    AgingDeaths,
}
