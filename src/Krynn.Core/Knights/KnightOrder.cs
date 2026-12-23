namespace Krynn.Core.Knights;

/// <summary>
/// The orders of the Knights of Solamnia, TCharacter.knightOrder in both games
/// (CoK types.pas knightOrder, DKK types.pas:144 area); 0 for a character who
/// is not a Knight.
/// </summary>
public enum KnightOrder : byte
{
    None = 0,
    Crown = 1,
    Sword = 2,
    Rose = 3,
}
