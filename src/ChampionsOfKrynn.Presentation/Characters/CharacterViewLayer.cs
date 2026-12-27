namespace ChampionsOfKrynn.Presentation.Characters;

/// <summary>Which frame a <see cref="CharacterViewSession"/> belongs on.</summary>
public enum CharacterViewLayer
{
    /// <summary>The character sheet's frame.</summary>
    Sheet,

    /// <summary>The item list's window.</summary>
    Items,

    /// <summary>Spells in Memory.</summary>
    Spells,

    /// <summary>The party list to choose from.</summary>
    Party,
}
