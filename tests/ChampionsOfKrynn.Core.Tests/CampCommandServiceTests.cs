using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampCommandServiceTests
{
    [Fact]
    public void TenthSaveRequiresCopyProtectionChallenge()
    {
        var session = new CampSession(new Party([CreateCharacter()]));
        var challenge = new FixedCopyProtectionChallenge(false);
        var service = new CampCommandService(challenge);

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
    public void TenthSaveContinuesWhenConfiguredChallengePasses()
    {
        var session = new CampSession(new Party([CreateCharacter()]));
        var challenge = new FixedCopyProtectionChallenge(true);
        var service = new CampCommandService(challenge);

        for (var count = 1; count < 10; count++)
        {
            Assert.True(service.RegisterSave(session).Succeeded);
        }

        var result = service.RegisterSave(session);

        Assert.True(result.Succeeded);
        Assert.False(result.RequiresCopyProtectionChallenge);
        Assert.Equal(CampCommand.Save, result.Request!.Command);
        Assert.Equal(1, challenge.CallCount);
    }

    [Fact]
    public void TenthSaveIsCanceledWhenConfiguredChallengeFails()
    {
        var session = new CampSession(new Party([CreateCharacter()]));
        var challenge = new FixedCopyProtectionChallenge(false);
        var service = new CampCommandService(challenge);

        for (var count = 1; count < 10; count++)
        {
            service.RegisterSave(session);
        }

        var result = service.RegisterSave(session);

        Assert.False(result.Succeeded);
        Assert.True(result.RequiresCopyProtectionChallenge);
        Assert.Null(result.Request);
        Assert.Contains("failed", result.Message);
        Assert.Equal(1, challenge.CallCount);
    }

    [Fact]
    public void ChallengeIsNotInvokedBeforeTenthSave()
    {
        var challenge = new FixedCopyProtectionChallenge(true);
        var service = new CampCommandService(challenge);

        var result = service.RegisterSave(
            new CampSession(new Party([CreateCharacter()])));

        Assert.True(result.Succeeded);
        Assert.Equal(0, challenge.CallCount);
    }

    [Fact]
    public void DroppingLastCharacterRequestsQuitInstead()
    {
        var session = new CampSession(new Party([CreateCharacter()]));

        var result = new CampCommandService(new AlwaysCopyProtectionChallenge()).DropCurrent(session);

        Assert.False(result.Succeeded);
        Assert.True(result.RequiresQuitConfirmation);
    }

    [Fact]
    public void SingleCharacterMoveReportsNoChange()
    {
        var session = new CampSession(new Party([CreateCharacter()]));

        var result = new CampCommandService(new AlwaysCopyProtectionChallenge()).MoveUp(session);

        Assert.False(result.Succeeded);
        Assert.Contains("unchanged", result.Message);
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());

    private sealed class FixedCopyProtectionChallenge(bool result)
        : ICampCopyProtectionChallenge
    {
        public int CallCount { get; private set; }

        public bool Verify()
        {
            CallCount++;
            return result;
        }
    }
}
