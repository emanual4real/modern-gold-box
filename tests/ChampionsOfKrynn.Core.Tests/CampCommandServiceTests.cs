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

        Assert.True(service.RegisterSave(session).RequiresCopyProtectionChallenge);
        Assert.False(service.RegisterSave(session).RequiresCopyProtectionChallenge);
    }

    [Fact]
    public void DroppingLastCharacterRequestsQuitInstead()
    {
        var session = new CampSession(new Party([CreateCharacter()]));

        var result = new CampCommandService().DropCurrent(session);

        Assert.False(result.Succeeded);
        Assert.True(result.RequiresQuitConfirmation);
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
