// Developer tool: not present in the Pascal source (see DeveloperCommand.cs).

namespace ChampionsOfKrynn.Core.Developer;

/// <param name="Succeeded">False when the command was rejected.</param>
/// <param name="Changed">True when party state was modified, so a front end
/// knows whether a save is needed.</param>
/// <param name="Lines">Text to show the developer.</param>
public sealed record DeveloperCommandResult(
    bool Succeeded,
    bool Changed,
    IReadOnlyList<string> Lines)
{
    public static DeveloperCommandResult Failure(string message) =>
        new(false, false, [message]);

    public static DeveloperCommandResult Info(IReadOnlyList<string> lines) =>
        new(true, false, lines);

    public static DeveloperCommandResult Applied(IReadOnlyList<string> lines) =>
        new(true, true, lines);
}

/// <summary>Either a command or a parse error message.</summary>
public sealed record DeveloperParseResult(
    DeveloperCommand? Command,
    string? Error)
{
    public bool Succeeded => Command is not null;

    public static DeveloperParseResult Ok(DeveloperCommand command) =>
        new(command, null);

    public static DeveloperParseResult Fail(string error) =>
        new(null, error);
}
