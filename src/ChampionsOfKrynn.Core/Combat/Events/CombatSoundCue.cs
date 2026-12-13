namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// Sounds the combat rules start (gdconsts.pas soundIds index).
/// </summary>
public enum CombatSoundCue
{
    /// <summary>soundIds[3]: a swing hits (cbtacts.pas RollAttacks).</summary>
    Hit,

    /// <summary>soundIds[5]: no swing of the attack hit.</summary>
    Miss,
}
