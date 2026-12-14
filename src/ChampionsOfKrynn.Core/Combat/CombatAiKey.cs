namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// The key combatai.pas:606-648 CheckKeystroke reads during a computer
/// turn: the first key waiting in the keyboard buffer, already reduced to
/// the cases the routine distinguishes.
/// </summary>
public enum CombatAiKey : byte
{
    /// <summary>No key is waiting (GameIo.InputPending is False).</summary>
    None = 0,

    /// <summary>
    /// Alt-M (scan code 50). SOURCE DEFECT: the case also matches an
    /// unprefixed '2' (character 50), because the key is tested whether or
    /// not the extended-key prefix came first (lines 615-622).
    /// </summary>
    ToggleMagic = 1,

    /// <summary>Space: party characters return to manual control.</summary>
    ReturnToManual = 2,

    /// <summary>
    /// Alt-X (scan code 45), the victory cheat. SOURCE DEFECT: an
    /// unprefixed '-' (character 45) matches too.
    /// </summary>
    VictoryCheat = 3,

    /// <summary>Any other key: read and discarded.</summary>
    Other = 4,
}
