namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>What a character view input asks its host screen to do.</summary>
public enum CharacterViewResultKind
{
    /// <summary>The view stays open; nothing for the host to do.</summary>
    Continue,

    /// <summary>
    /// The view is finished (viewchar.pas:ViewCharMenu, line 340, or
    /// UseItemMenu's return, line 478); the host returns to its menu.
    /// </summary>
    Exit,

    /// <summary>
    /// The player chose Use for a readied item (viewchar.pas:520-528);
    /// the host runs it and then calls
    /// <see cref="CharacterViewSession.CompleteItemUse"/>.
    /// </summary>
    UseItem,
}
