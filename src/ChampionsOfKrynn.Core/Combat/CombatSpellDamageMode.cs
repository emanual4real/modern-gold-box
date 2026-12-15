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

    /// <summary>
    /// magic.pas:1750-1751 SpellFireball for spell 64 (the item fireball):
    /// RollDice(1, 3) * 2 + 1 dice (3, 5 or 7), then RollDamageDice of
    /// that many DiceSides dice. Modifier is not used.
    /// </summary>
    ItemFireballDice,
}
