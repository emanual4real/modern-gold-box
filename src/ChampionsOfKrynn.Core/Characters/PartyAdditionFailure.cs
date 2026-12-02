namespace ChampionsOfKrynn.Core.Characters;

public enum PartyAdditionFailure
{
    None,
    Duplicate,
    PlayerLimit,
    PartyLimit,
    PaladinWithEvil,
    RangerLimit,
    EvilWithPaladin,
}
