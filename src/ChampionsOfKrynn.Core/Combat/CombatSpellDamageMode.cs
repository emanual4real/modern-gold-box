namespace ChampionsOfKrynn.Core.Combat;

public enum CombatSpellDamageMode
{
    Fixed,
    CasterLevel,
    CasterLevelDice,
    CasterLevelBonus,
    MagicMissiles,

    /// <summary>
    /// magic.pas:1994-2002 SpellCauseSeriousWounds: the bonus is 3 when the
    /// caster's deity (Byte) is 4, else 1; it is chosen with no roll, then
    /// DiceCount d DiceSides (RollDamageDice) is rolled and the bonus
    /// added. Modifier is not used.
    /// </summary>
    DeityFourBonus,
}
