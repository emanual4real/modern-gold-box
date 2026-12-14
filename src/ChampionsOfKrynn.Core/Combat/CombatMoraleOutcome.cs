namespace ChampionsOfKrynn.Core.Combat;

public enum CombatMoraleOutcome : byte
{
    Holds = 0,
    Flees = 1,
    Surrenders = 2,

    /// <summary>
    /// combatai.pas:694-702: morale failed, but the creature is too slow
    /// to flee and has Intelligence 5 or less, so it neither flees nor
    /// surrenders and fights on.
    /// </summary>
    Falters = 3,
}
