namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// The effect strength a ResolvedSingle profile passes to ResolveSpell
/// (magic.pas:841-874, parameter eff; 0 means the caster level, line 851).
/// </summary>
public enum CombatSpellStrengthMode
{
    /// <summary>eff 0: ResolveSpell uses GetCasterLevel.</summary>
    CasterLevel,

    /// <summary>
    /// magic.pas:1426-1433 SpellMirrorImage: RollDice(1, 4) shl 4, ORed
    /// with the caster level.
    /// </summary>
    MirrorImage,

    /// <summary>
    /// magic.pas:1700-1705 SpellPrayer: the caster level plus the caster's
    /// hostile flag times 16.
    /// </summary>
    CasterLevelPlusSide,

    /// <summary>
    /// magic.pas:1244-1245 SpellCharmPerson: curChar^.hostile * 128 plus
    /// the caster level, so bit 7 carries the caster's side to EffCharm.
    /// </summary>
    CasterSideTimes128PlusLevel,
}
