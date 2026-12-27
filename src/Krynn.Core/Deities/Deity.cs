namespace Krynn.Core.Deities;

/// <summary>
/// The gods a cleric follows, TCharacter.deity in both games (CoK
/// gdconsts.pas:387-388 deityNames, DKK gdconsts.pas:420-422); 0 is none.
/// Paladine to Mishakal (1-4) are the gods of good and Sirrion, Reorx and
/// Shinare (5-7) the neutral gods; several rules turn on that split.
/// </summary>
public enum Deity : sbyte
{
    None = 0,
    Paladine = 1,
    Majere = 2,
    KiriJolith = 3,
    Mishakal = 4,
    Sirrion = 5,
    Reorx = 6,
    Shinare = 7,
}
