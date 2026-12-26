// Developer tool: not present in the Pascal sources.

namespace ModernGoldBox.Core.Developer;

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
