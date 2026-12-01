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
            CampCommand.Save => RegisterSave(session),
            CampCommand.Exit => Exit(session),
            CampCommand.View or
            CampCommand.Cast or
            CampCommand.Memorize or
            CampCommand.Scribe or
            CampCommand.Rest or
            CampCommand.Fix or
            CampCommand.Alter => new(true, Request: new(command)),
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };
    }

    public CampCommandResult MoveUp(CampSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new(session.Party.MoveCurrentUp(), Message: "Moved character up.");
    }

    public CampCommandResult MoveDown(CampSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new(session.Party.MoveCurrentDown(), Message: "Moved character down.");
    }

    public CampCommandResult DropCurrent(CampSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.Party.RemoveCurrent())
        {
            return new(false, RequiresQuitConfirmation: true, Message: "Cannot drop the last party member without quitting.");
        }

        return new(true, Message: "Dropped character from party.");
    }

    public CampCommandResult RegisterSave(CampSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new(
            true,
            RequiresCopyProtectionChallenge: session.RegisterSave(),
            Request: new(CampCommand.Save),
            Message: "Save requested.");
    }

    private static CampCommandResult Exit(CampSession session)
    {
        session.Exit();
        return new(true, Request: new(CampCommand.Exit), Message: "Exited camp.");
    }
}
