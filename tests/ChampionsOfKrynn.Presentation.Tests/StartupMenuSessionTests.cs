using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class StartupMenuSessionTests
{
    [Fact]
    public void CreationRequiresConfirmationBeforeJoiningParty()
    {
        var session = new StartupMenuSession(new FixedRandom());

        session.BeginCharacterCreation();
        CompleteHumanFighter(session);

        Assert.Single(session.Party.Members);
        Assert.Equal("ARIN", session.Party.Current?.Identity.Name);
        Assert.Equal(GameLoopPhase.MainMenu, session.GameLoop.Phase);
    }

    [Fact]
    public void InvalidNameRemainsInNameStep()
    {
        var session = new StartupMenuSession(new FixedRandom());

        session.BeginCharacterCreation();
        var creation = session.CharacterCreation!;
        MoveToName(creation);
        creation.Type('!');

        Assert.False(session.SubmitCharacterCreation());
        Assert.Equal(CharacterCreationStep.Name, creation.Step);
        Assert.Empty(session.Party.Members);
        Assert.Contains("valid file name", creation.Status);
    }

    [Fact]
    public void CancelingCreationReturnsToMainMenuWithoutPartyMember()
    {
        var session = new StartupMenuSession(new FixedRandom());

        session.BeginCharacterCreation();
        session.CancelCharacterCreation();

        Assert.Equal(GameLoopPhase.MainMenu, session.GameLoop.Phase);
        Assert.Null(session.CharacterCreation);
        Assert.Empty(session.Party.Members);
    }

    private static void CompleteHumanFighter(StartupMenuSession session)
    {
        var creation = session.CharacterCreation!;
        MoveToName(creation);
        foreach (var character in "ARIN")
        {
            creation.Type(character);
        }

        Assert.True(session.SubmitCharacterCreation());
        Assert.Equal(CharacterCreationStep.Confirm, creation.Step);
        Assert.Empty(session.Party.Members);

        Assert.True(session.SubmitCharacterCreation());
    }

    private static void MoveToName(CharacterCreationSession creation)
    {
        creation.MoveSelection(6);
        Assert.True(creation.Submit());

        Assert.True(creation.Submit());

        creation.MoveSelection(1);
        Assert.True(creation.Submit());

        Assert.True(creation.Submit());
        Assert.Equal(CharacterCreationStep.Name, creation.Step);
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive)
        {
            var value = Math.Clamp(
                3,
                minimumInclusive,
                maximumInclusive);
            Assert.InRange(value, minimumInclusive, maximumInclusive);
            return value;
        }
    }
}
