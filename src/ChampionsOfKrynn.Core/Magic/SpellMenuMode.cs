namespace ChampionsOfKrynn.Core.Magic;

public enum SpellMenuMode : byte
{
    Memorized = 0,
    KnownNotMemorized = 1,
    CurrentScroll = 2,
    AllScrolls = 3,
    Learn = 4,
    PendingMemorization = 5,
    PendingScribing = 6,
}
