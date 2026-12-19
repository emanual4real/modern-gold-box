using ChampionsOfKrynn.Core.Exploration;

namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// The character viewchar.pas:SelectPrevNextChar (lines 1086-1109) moves to
/// for an extended key: Up the previous member (the last from the head),
/// Down the next (the head after the last), any other key the head.
/// </summary>
public enum MapMainMenuCharacterStep
{
    Previous,
    Next,
    Head,
}

/// <summary>One key's outcome in <see cref="MapMainMenuSession"/>.</summary>
/// <param name="Command">The effect the host performs.</param>
/// <param name="Ended">
/// True when explore.pas:MapMainMenu returns, so eclvm.pas:GameLoop
/// (lines 2102-2145) takes over.
/// </param>
/// <param name="Choice">
/// MapMainMenu's return value when <paramref name="Ended"/>: 'E' for
/// Encamp, 'L' for Look, NONE (#0) for a 3D step, the scan code for an
/// overland step. GameLoop tests it with <c>UpCase(cmd) = 'E'</c>.
/// </param>
/// <param name="Character">The member to select for <see cref="MapMainMenuCommand.SelectCharacter"/>.</param>
/// <param name="Facing">
/// The facing for <see cref="MapMainMenuCommand.OverlandStep"/>; null for
/// an extended key that is not a direction, which leaves the facing alone.
/// </param>
public readonly record struct MapMainMenuResult(
    MapMainMenuCommand Command,
    bool Ended = false,
    char Choice = '\0',
    MapMainMenuCharacterStep? Character = null,
    OverlandFacing? Facing = null);
