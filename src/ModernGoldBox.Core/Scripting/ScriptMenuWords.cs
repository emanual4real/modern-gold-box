using System.Text;

namespace ModernGoldBox.Core.Scripting;

/// <summary>The words of a script menu (eclmenu.pas:MenuToOptions, CoK 922-936, DKK 744-760), the same in both games.</summary>
public static class ScriptMenuWords
{
    /// <summary>
    /// Capitals and digits are lower-cased, and each '~' is removed and the letter after it upper-cased as that word's hotkey.
    /// </summary>
    // SOURCE DEFECT: CoK eclmenu.pas:928-930 and DKK 749-751 add 32 to a digit as well as a capital, which turns a digit into a letter or
    // punctuation ('0' is 'P'); kept.
    // SOURCE DEFECT (C# requirement): the loop runs to the string's length before the deletions and reads past the end of the shortened
    // string, which in Pascal reads the bytes left over; here it stops at the end.
    public static (string Menu, string Options, int ShortcutCount) Prepare(string menu)
    {
        ArgumentNullException.ThrowIfNull(menu);
        var characters = new StringBuilder(menu);
        var options = new StringBuilder();
        var count = menu.Length;
        var shortcuts = 0;
        for (var index = 0; index < count && index < characters.Length; index++)
        {
            var character = characters[index];
            if (character is >= '0' and <= '9' or >= 'A' and <= 'Z')
            {
                characters[index] = (char)(character + 32);
            }
            if (characters[index] == '~')
            {
                characters.Remove(index, 1);
                shortcuts++;
                if (index < characters.Length)
                {
                    characters[index] = char.ToUpperInvariant(characters[index]);
                    options.Append(characters[index]);
                }
            }
        }
        return (characters.ToString(), options.ToString(), shortcuts);
    }
}
