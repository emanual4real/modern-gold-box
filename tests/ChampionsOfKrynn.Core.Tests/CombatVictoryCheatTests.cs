using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using static ChampionsOfKrynn.Core.Tests.CombatSessionTestCreatures;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// cbtacts.pas:1963-1985 VictoryCheat and its Alt-X callers (combat.pas:
/// 300-305, combatai.pas:641-643).
/// </summary>
public sealed class CombatVictoryCheatTests
{
    // Lines 1973-1983: the message, every hostile out of play as Dead with
    // its icon gone (hit points untouched, no CreatureDowned), and every
    // creature's actions ended.
    [Fact]
    public void CheatKillsEveryHostileAndEndsAllActions()
    {
        var (session, player, enemies) = Start();

        session.VictoryCheat();

        Assert.Equal(
            [new CombatBottomLineEvent("The Gods intervene!")],
            session.TakeEvents());
        Assert.All(enemies, enemy =>
        {
            Assert.False(enemy.IsInPlay);
            Assert.Equal(CreatureStatus.Dead, enemy.Character.Status);
            Assert.Equal(10, enemy.Character.CurrentHitPoints);
            Assert.Null(session.GetInPlayAt(enemy.Position));
        });
        Assert.True(player.IsInPlay);
        Assert.All(session.Combatants, combatant =>
            Assert.Equal(0, combatant.Initiative));
    }

    [Fact]
    public void RoundAfterTheCheatIsAVictory()
    {
        var (session, _, _) = Start();
        session.VictoryCheat();
        while (session.AdvanceTurn())
        {
        }

        Assert.Equal(
            CombatOutcome.PlayerVictory,
            session.EndRound().Outcome);
    }

    // combatai.pas:641-643: Alt-X runs the cheat only when the caller
    // passes it (the developer password, line 1970), and the computer
    // keeps its turn either way.
    [Fact]
    public void KeystrokeRunsTheCheatOnlyWhenGiven()
    {
        var (session, player, _) = Start();
        var ran = 0;

        var locked = CombatAiKeystrokeService.Check(
            session.Combatants,
            player,
            CombatAiKey.VictoryCheat,
            magicEnabled: false);
        var unlocked = CombatAiKeystrokeService.Check(
            session.Combatants,
            player,
            CombatAiKey.VictoryCheat,
            magicEnabled: false,
            victoryCheat: () => ran++);
        CombatAiKeystrokeService.Check(
            session.Combatants,
            player,
            CombatAiKey.Other,
            magicEnabled: false,
            victoryCheat: () => ran++);

        Assert.False(locked.TookControl);
        Assert.False(unlocked.TookControl);
        Assert.Null(unlocked.BottomLine);
        Assert.Equal(1, ran);
    }

    private static (CombatSession, CombatantState, CombatantState[]) Start()
    {
        var player = Create(1, CombatSide.Player, new(1, 1));
        player.InitiativeModifier = 10;
        CombatantState[] enemies =
        [
            Create(2, CombatSide.Enemy, new(5, 1)),
            Create(3, CombatSide.Enemy, new(6, 1)),
        ];
        var session = new CombatSession(
            [player, .. enemies],
            new FixedRandom(1));
        session.Start();
        session.BeginRound();
        return (session, player, enemies);
    }
}
