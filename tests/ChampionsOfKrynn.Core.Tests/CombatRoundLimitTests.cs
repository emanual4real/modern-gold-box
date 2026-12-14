using ChampionsOfKrynn.Core.Combat;
using static ChampionsOfKrynn.Core.Tests.CombatSessionTestCreatures;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// combatst.pas:834-835 (roundNumber 0, roundLimit 15), cbtacts.pas:899
/// MakeAttack (roundLimit := roundNumber + 15) and combat.pas:374/393
/// EndOfRound (Inc(roundNumber); done when roundNumber >= roundLimit).
/// </summary>
public sealed class CombatRoundLimitTests
{
    [Fact]
    public void LimitStartsAtFifteen()
    {
        var (session, _, _) = Start();
        Assert.Equal(15, session.RoundLimit);
    }

    // During round n the source's roundNumber is n - 1, so the limit is
    // n + 14, for every round up to the Byte wrap.
    [Fact]
    public void ExtendSetsLimitFifteenPastTheCompletedRounds()
    {
        var (session, _, _) = Start();
        for (var round = 1; round <= 241; round++)
        {
            PlayRound(session, () =>
            {
                session.ExtendRoundLimit();
                Assert.Equal(round - 1 + 15, session.RoundLimit);
            });
        }
    }

    // SOURCE DEFECT: roundNumber + 15 is a Byte; from roundNumber 241 the
    // limit wraps below the round number.
    [Fact]
    public void LimitWrapsAsAByte()
    {
        var (session, _, _) = Start();
        for (var round = 1; round <= 241; round++)
        {
            PlayRound(session, session.ExtendRoundLimit);
        }
        session.BeginRound();
        Assert.Equal(242, session.Round);
        session.ExtendRoundLimit();
        Assert.Equal(0, session.RoundLimit);
    }

    [Fact]
    public void WeaponAttackMovesTheLimit()
    {
        var (session, player, enemy) = Start();
        for (var round = 1; round <= 5; round++)
        {
            PlayRound(session);
        }
        session.BeginRound();
        var attacker = session.Current!;
        var defender = ReferenceEquals(attacker, player) ? enemy : player;

        new CombatAttackCommand(new FixedRandom(1)).Execute(
            session,
            attacker,
            defender,
            new CombatAttackProfile(1, 1, 2));

        Assert.Equal(5 + 15, session.RoundLimit);
    }

    [Fact]
    public void FixedDamageAttackMovesTheLimit()
    {
        var (session, player, enemy) = Start();
        PlayRound(session);
        PlayRound(session);
        session.BeginRound();
        var attacker = session.Current!;
        var defender = ReferenceEquals(attacker, player) ? enemy : player;

        new CombatAttackCommand(new FixedRandom(1)).Execute(
            session, attacker, defender, 0);

        Assert.Equal(2 + 15, session.RoundLimit);
    }

    // combat.pas:393: the battle ends at the end of the round whose count
    // reaches the limit, with nobody attacking.
    [Fact]
    public void RoundWithoutAttacksEndsAtTheLimit()
    {
        var (session, _, _) = Start();
        for (var round = 1; round < 15; round++)
        {
            Assert.Equal(CombatOutcome.Continuing, PlayRound(session));
        }
        Assert.Equal(CombatOutcome.RoundLimit, PlayRound(session));
    }

    private static (CombatSession, CombatantState, CombatantState) Start()
    {
        var player = Create(1, CombatSide.Player, new(1, 1), 200);
        var enemy = Create(2, CombatSide.Enemy, new(2, 1), 200);
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        session.Start();
        return (session, player, enemy);
    }

    private static CombatOutcome PlayRound(
        CombatSession session,
        Action? during = null)
    {
        session.BeginRound();
        during?.Invoke();
        while (session.AdvanceTurn())
        {
        }
        return session.EndRound().Outcome;
    }
}
