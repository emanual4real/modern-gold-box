using System.Text;

namespace DeathKnightsOfKrynn.Core.Input;

/// <summary>The script menus' text (eclmenu.pas, DKK).</summary>
public static class ScriptMenuText
{
    /// <summary>gdconsts.pas:pressToContinueMenu (406).</summary>
    public const string PressToContinue = "~Press button or enter to continue";

    /// <summary>gdconsts.pas:whatDoYouDoText (1029).</summary>
    public const string WhatDoYouDo = "what do you do";

    /// <summary>gdconsts.pas:journalEntryPrefix (1005).</summary>
    public const string JournalEntryPrefix = "This is recorded as journal entry ";

    /// <summary>gdconsts.pas:selectMenuText (1187).</summary>
    public const string Select = "Select";

    /// <summary>
    /// eclmenu.pas:MenuToOptions (744-760): capitals and digits are lower-cased, and each '~' is removed and the letter after it upper-cased
    /// as that word's hotkey.
    /// </summary>
    // SOURCE DEFECT: eclmenu.pas:749-751 add 32 to a digit as well as a capital, which turns a digit into a punctuation mark or letter ('0' is
    // 'P'); kept.
    // SOURCE DEFECT (C# requirement): the loop of eclmenu.pas:748-757 runs to the string's length before the deletions and reads menu[i] past
    // the end of the shortened string, which in Pascal reads the bytes left over; here it stops at the end.
    public static (string Menu, string Options, int ShortcutCount) MenuToOptions(string menu)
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
