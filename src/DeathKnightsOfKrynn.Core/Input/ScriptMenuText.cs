using Krynn.Core.Scripting;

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

    /// <summary>eclmenu.pas:MenuToOptions (744-760), as both games do it (<see cref="ScriptMenuWords"/>).</summary>
    public static (string Menu, string Options, int ShortcutCount) MenuToOptions(string menu) => ScriptMenuWords.Prepare(menu);
}
