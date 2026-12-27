using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampCommandServiceTests
{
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
