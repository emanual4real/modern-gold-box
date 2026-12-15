namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// The player's answer to SpellFireShield's menus (magic.pas:2177-2201):
/// 'flame type: ' Hot or Cold, or Yes to 'Abort spell? '.
/// </summary>
public enum FireShieldChoice
{
    /// <summary>'H': effects 50 and 112 (magic.pas:2184-2190).</summary>
    Hot,

    /// <summary>'C': effects 54 and 112 (magic.pas:2191-2196).</summary>
    Cold,

    /// <summary>
    /// 'Y' to 'Abort spell? ' (magic.pas:2197-2199): the handler ends with
    /// no effect. The spell was already removed (magic.pas:969).
    /// </summary>
    Abort,
}
