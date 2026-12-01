namespace ChampionsOfKrynn.Core.Camp;

public sealed class CampCommandService
{
    private readonly ICampCopyProtectionChallenge? copyProtectionChallenge;

    public CampCommandService(ICampCopyProtectionChallenge? copyProtectionChallenge = null)
    {
        this.copyProtectionChallenge = copyProtectionChallenge;
    }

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
        var moved = session.Party.MoveCurrentUp();
        return new(moved, Message: moved ? "Moved character up." : "Party order is unchanged.");
    }

    public CampCommandResult MoveDown(CampSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var moved = session.Party.MoveCurrentDown();
        return new(moved, Message: moved ? "Moved character down." : "Party order is unchanged.");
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
        var requiresChallenge = session.RegisterSave();
        if (!requiresChallenge)
        {
            return new(true, Request: new(CampCommand.Save), Message: "Save requested.");
        }

        if (copyProtectionChallenge is null)
        {
            return new(
                false,
                RequiresCopyProtectionChallenge: true,
                Message: "Compatibility challenge is unavailable; save canceled.");
        }

        if (!copyProtectionChallenge.Verify())
        {
            return new(
                false,
                RequiresCopyProtectionChallenge: true,
                Message: "Compatibility challenge failed; save canceled.");
        }

        return new(true, Request: new(CampCommand.Save), Message: "Save requested.");
    }

    private static CampCommandResult Exit(CampSession session)
    {
        session.Exit();
        return new(true, Request: new(CampCommand.Exit), Message: "Exited camp.");
    }
}
