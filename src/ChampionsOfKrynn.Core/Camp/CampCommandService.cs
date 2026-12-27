namespace ChampionsOfKrynn.Core.Camp;

public sealed class CampCommandService
{
    public CampCommandResult Execute(CampSession session, CampCommand command)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsActive)
        {
            throw new InvalidOperationException("Camp commands require an active camp session.");
        }

        return command switch
        {
            CampCommand.Exit => Exit(session),
            CampCommand.View or
            CampCommand.Cast or
            CampCommand.Memorize or
            CampCommand.Scribe or
            CampCommand.Rest or
            CampCommand.Fix or
            CampCommand.Save or
            CampCommand.Alter => new(true, Request: new(command)),
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };
    }

    private static CampCommandResult Exit(CampSession session)
    {
        session.Exit();
        return new(true, Request: new(CampCommand.Exit), Message: "Exited camp.");
    }
}
