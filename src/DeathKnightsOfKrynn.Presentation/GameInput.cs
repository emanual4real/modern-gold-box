namespace DeathKnightsOfKrynn.Presentation;

/// <summary>One input of the game: a key as ReadGameKey gives it, or a mouse click at a character cell.</summary>
public readonly record struct GameInput(char Key, bool Extended, int? ClickColumn = null, int? ClickRow = null)
{
    public bool IsClick => ClickColumn is not null;
}
