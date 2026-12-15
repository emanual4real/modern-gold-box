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
}
