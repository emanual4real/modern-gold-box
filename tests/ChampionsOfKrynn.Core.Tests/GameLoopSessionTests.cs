using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class GameLoopSessionTests
{
    [Fact]
    public void MainMenuCanEnterAndReturnFromCharacterGeneration()
    {
        var session = new GameLoopSession(GameLoopPhase.MainMenu);

        Assert.Equal(
            GameLoopPhase.CharacterGeneration,
            session.BeginCharacterCreation().Current);
        Assert.Equal(
            GameLoopPhase.MainMenu,
            session.ReturnToMainMenu().Current);
    }

    [Fact]
    public void MainMenuCanExit()
    {
        var session = new GameLoopSession(GameLoopPhase.MainMenu);

        Assert.Equal(
            GameLoopPhase.Ended,
            session.Quit().Current);
    }

    [Fact]
    public void BeginAdventuringClearsTrainingMaskAndEntersExploration()
    {
        // chargen.pas:221 clears the training mask immediately before the
        // main-menu Begin Adventuring transition.
        var session = new GameLoopSession(GameLoopPhase.MainMenu)
        {
            TrainingMask = 0xff,
        };

        Assert.Equal(
            GameLoopPhase.Exploration,
            session.BeginAdventuring().Current);
        Assert.Equal((ushort)0, session.TrainingMask);
    }

    [Fact]
    public void CampToExplorationToCombatPostCombatLoop()
    {
        var session = new GameLoopSession();

        Assert.Equal(
            GameLoopPhase.Exploration,
            session.EnterExploration().Current);
        Assert.Equal(
            GameLoopPhase.Combat,
            session.StartCombat().Current);
        Assert.Equal(
            GameLoopPhase.PostCombat,
            session.EnterPostCombat().Current);
        Assert.Equal(
            GameLoopPhase.Exploration,
            session.CompletePostCombat(
                CombatOutcome.PlayerVictory).Current);
    }

    [Fact]
    public void DefeatReturnsToMainMenu()
    {
        // EclVm.GameLoop, eclvm.pas:2144-2152; fixmain.pas:131-135.
        var session = new GameLoopSession();
        session.EnterExploration();
        session.StartCombat();
        session.EnterPostCombat();

        Assert.Equal(
            GameLoopPhase.MainMenu,
            session.CompletePostCombat(
                CombatOutcome.PlayerDefeat).Current);
    }

    [Fact]
    public void ExplorationCanEnterCamp()
    {
        var session = new GameLoopSession();
        session.EnterExploration();

        Assert.Equal(
            GameLoopPhase.Camp,
            session.EnterCamp().Current);
    }

    [Fact]
    public void CombatCannotEnterCampDirectly()
    {
        var session = new GameLoopSession();
        session.EnterExploration();
        session.StartCombat();

        Assert.Throws<InvalidOperationException>(
            session.EnterCamp);
    }

    [Fact]
    public void QuitEndsLoopFromCamp()
    {
        var session = new GameLoopSession();

        Assert.Equal(
            GameLoopPhase.Ended,
            session.Quit().Current);
    }

    [Fact]
    public void EndedLoopRejectsRepeatQuit()
    {
        var session = new GameLoopSession();
        session.Quit();

        Assert.Throws<InvalidOperationException>(
            session.Quit);
    }
}
