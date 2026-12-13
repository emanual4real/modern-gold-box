namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// cbtacts.pas ProcessAttackResult <c>manner</c> (lines 299-326).
/// </summary>
public enum CombatAttackManner : byte
{
    /// <summary>"Attacks".</summary>
    Normal = 0,

    /// <summary>"Attacks" and "(from behind) " before the hit text.</summary>
    FromBehind = 1,

    /// <summary>"-Backstabs-".</summary>
    Backstab = 2,

    /// <summary>"slays helpless" and "with one cruel blow".</summary>
    SlayHelpless = 3,
}
