using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampCommandServiceTests
{
    [Fact]
    public void TenthSaveRequiresCopyProtectionChallenge()
    {
        var session = new CampSession(new Party([CreateCharacter()]));
        var service = new CampCommandService();

        for (var count = 1; count < 10; count++)
        {
            Assert.False(service.RegisterSave(session).RequiresCopyProtectionChallenge);
        }

        var challenged = service.RegisterSave(session);
        Assert.True(challenged.RequiresCopyProtectionChallenge);
        Assert.False(challenged.Succeeded);
        Assert.Null(challenged.Request);
        Assert.Contains("canceled", challenged.Message);
        Assert.True(service.RegisterSave(session).Request is not null);
    }

    [Fact]
    public void DroppingLastCharacterRequestsQuitInstead()
    {
        var session = new CampSession(new Party([CreateCharacter()]));

        var result = new CampCommandService().DropCurrent(session);

        Assert.False(result.Succeeded);
        Assert.True(result.RequiresQuitConfirmation);
    }

    [Fact]
    public void SingleCharacterMoveReportsNoChange()
    {
        var session = new CampSession(new Party([CreateCharacter()]));

        var result = new CampCommandService().MoveUp(session);

        Assert.False(result.Succeeded);
        Assert.Contains("unchanged", result.Message);
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
