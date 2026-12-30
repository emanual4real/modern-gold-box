namespace ModernGoldBox.Core.Characters;

/// <summary>What a character's Charisma is worth to those who meet them.</summary>
public static class CharismaRules
{
    /// <summary>
    /// The percentage a script reads for a Charisma score (CoK eclmenu.pas:SpecialReadZ1 547-561, PoR OVL07.PAS:424-437,
    /// which have the same table).
    /// </summary>
    // SOURCE DEFECT: a score outside 3..25 leaves the result undefined in both sources; C# requires a value, so it reads 0.
    public static byte Reaction(byte charisma) => charisma switch
    {
        4 => 5,
        5 => 10,
        6 => 15,
        7 => 20,
        >= 8 and <= 12 => 25,
        13 => 30,
        14 => 35,
        15 => 40,
        16 => 50,
        17 => 55,
        >= 18 and <= 25 => 60,
        _ => 0,
    };
}
