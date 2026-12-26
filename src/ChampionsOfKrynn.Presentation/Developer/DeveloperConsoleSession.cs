using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Developer;
using ModernGoldBox.Core.Developer;
using ModernGoldBox.Presentation.Developer;

namespace ChampionsOfKrynn.Presentation.Developer;

// Developer tool: the shared console over Champions of Krynn's commands and party.
public sealed class DeveloperConsoleSession(
    DeveloperCommandExecutor executor,
    Func<Party?> party,
    string unavailableMessage = "No party is available here.")
    : DeveloperConsole(Run(executor, party, unavailableMessage))
{
    private static Func<string, DeveloperCommandResult> Run(
        DeveloperCommandExecutor executor,
        Func<Party?> party,
        string unavailableMessage)
    {
        ArgumentNullException.ThrowIfNull(executor);
        ArgumentNullException.ThrowIfNull(party);
        return line => party() is { } target
            ? executor.Execute(target, line)
            : DeveloperCommandResult.Failure(unavailableMessage);
    }
}
