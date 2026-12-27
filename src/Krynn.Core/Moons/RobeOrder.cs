namespace Krynn.Core.Moons;

/// <summary>
/// A mage's order of High Sorcery, TCharacter.robeOrder in both games
/// (CoK types.pas:292, DKK types.pas:144; DKK gdconsts.pas:424 robeOrderNames).
/// Each order follows one moon.
/// </summary>
public enum RobeOrder : byte
{
    None = 0,
    White = 1,
    Red = 2,
    Black = 3,
}
