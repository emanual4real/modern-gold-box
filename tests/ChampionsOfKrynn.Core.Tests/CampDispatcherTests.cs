using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampDispatcherTests
{
    [Theory]
    [InlineData(CampCommand.View)]
    [InlineData(CampCommand.Cast)]
    [InlineData(CampCommand.Memorize)]
    [InlineData(CampCommand.Scribe)]
    [InlineData(CampCommand.Rest)]
    [InlineData(CampCommand.Fix)]
    [InlineData(CampCommand.Alter)]
    public void CommandsProducePresentationOrServiceRequests(CampCommand command)
    {
        var session = CreateSession();
        session.Enter();

        var result = new CampCommandService(new AlwaysCopyProtectionChallenge()).Execute(session, command);

        Assert.True(result.Succeeded);
        Assert.Equal(command, result.Request!.Command);
    }

    [Fact]
    public void EnterAndExitKeepPendingSpellsToMemorize()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric), true);
        var session = new CampSession(new Party([character]));

        session.Enter();
        Assert.True(character.Spells.Memorized[0]!.Pending);
        character.Spells.SetMemorized(0, new(SpellKind.Curse), true);
        session.Exit();

        Assert.True(character.Spells.Memorized[0]!.Pending);
        Assert.False(session.IsActive);
    }

    [Fact]
    public void CommandsRequireActiveCamp()
    {
        Assert.Throws<InvalidOperationException>(
            () => new CampCommandService(new AlwaysCopyProtectionChallenge()).Execute(CreateSession(), CampCommand.View));
    }

    [Fact]
    public void ExitEmitsRequestAndLeavesCamp()
    {
        var session = CreateSession();
        session.Enter();

        var result = new CampCommandService(new AlwaysCopyProtectionChallenge()).Execute(session, CampCommand.Exit);

        Assert.True(result.Succeeded);
        Assert.Equal(CampCommand.Exit, result.Request!.Command);
        Assert.False(session.IsActive);
    }

    private static CampSession CreateSession() => new(new Party([CreateCharacter()]));

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
