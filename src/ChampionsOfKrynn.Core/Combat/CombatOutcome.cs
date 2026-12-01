namespace ChampionsOfKrynn.Core.Combat;

public enum CombatOutcome : byte
{
    Continuing = 0,
    PlayerVictory = 1,
    PlayerDefeat = 2,
    Draw = 3,
    RoundLimit = 4,
}
