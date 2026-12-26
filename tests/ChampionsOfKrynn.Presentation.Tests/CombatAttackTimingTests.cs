using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// The timed steps of one MakeAttack (cbtacts.pas:890-959) for every
/// combat speed: the attack frame and Delay(100) (line 914), the missile
/// flight (lines 915-916), PauseOnly (gameDelay x 100 ms, textrend.pas:
/// 514-517) after each line, and CreatureDowned's 9 x Delay(10) plus
/// PauseOnly (cbtmap.pas:544-564).
/// </summary>
public sealed class CombatAttackTimingTests
{
    private static readonly CharacterId Archer = new(1);
    private static readonly CharacterId Goblin = new(1002);
    private static readonly CombatPosition ArcherCell = new(10, 10);
    private static readonly CombatPosition GoblinCell = new(14, 10);

    public static TheoryData<byte> GameDelays => [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];

    [Theory]
    [MemberData(nameof(GameDelays))]
    public void MeleeHitHoldsTheAttackFrameThroughItsLine(byte gameDelay)
    {
        var steps = Build(
            gameDelay,
            new CombatAttackFrameEvent(Archer, Goblin, Missile: false),
            new CombatSoundEvent(CombatSoundCue.Hit),
            new CombatAttackEvent(Archer, Goblin, CombatAttackManner.Normal, true, 4),
            new CombatAttackFrameEndedEvent(Archer));

        Assert.Equal(2, steps.Count);
        Assert.Equal(0.1, steps[0].Seconds, 9);
        Assert.Null(steps[0].SoundCommand);
        Assert.Equal(gameDelay * 0.1, steps[1].Seconds, 9);
        Assert.Equal(KrynnSoundCommands.Hit, steps[1].SoundCommand);
        // Lines 912 and 955-958: the attack frame lasts until MakeAttack
        // ends, after its lines.
        Assert.All(steps, step => Assert.Equal(Archer, step.AttackFrameActor));
        Assert.Equal(0.1 + gameDelay * 0.1, steps.Sum(step => step.Seconds), 9);
    }

    [Theory]
    [MemberData(nameof(GameDelays))]
    public void KillingHitAddsTheSkullFlash(byte gameDelay)
    {
        var steps = Build(
            gameDelay,
            new CombatAttackFrameEvent(Archer, Goblin, Missile: false),
            new CombatSoundEvent(CombatSoundCue.Hit),
            new CombatAttackEvent(Archer, Goblin, CombatAttackManner.Normal, true, 9),
            new CombatGoesDownEvent(Goblin, CreatureStatus.Dead),
            new CombatCreatureDownedEvent(Goblin),
            new CombatAttackFrameEndedEvent(Archer));

        Assert.Equal(3, steps.Count);
        Assert.Equal(Goblin, steps[2].DownedCreature);
        Assert.Equal(0.09 + gameDelay * 0.1, steps[2].Seconds, 9);
        Assert.Equal(
            0.1 + gameDelay * 0.1 + 0.09 + gameDelay * 0.1,
            steps.Sum(step => step.Seconds),
            9);
    }

    [Theory]
    [MemberData(nameof(GameDelays))]
    public void RangedAttackFliesItsMissileAfterTheAttackFrame(byte gameDelay)
    {
        var steps = Build(
            gameDelay,
            new CombatAttackFrameEvent(Archer, Goblin, Missile: true),
            new CombatSoundEvent(CombatSoundCue.Miss),
            new CombatAttackEvent(Archer, Goblin, CombatAttackManner.Normal, false, 0),
            new CombatAttackFrameEndedEvent(Archer));

        Assert.Equal(3, steps.Count);
        Assert.Equal(0.1, steps[0].Seconds, 9);
        Assert.Equal(Archer, steps[0].AttackFrameActor);
        var flight = Assert.IsType<CombatMissileFlight>(steps[1].Missile);
        Assert.Equal(new CombatMissileFlight(ArcherCell, GoblinCell, 20, 2, 20), flight);
        Assert.Equal(KrynnSoundCommands.Miss, steps[1].SoundCommand);
        // charhlp.pas:1131 and cbtmap.pas:395-401: the flight's forced
        // ScrollView redraws every icon in frame 0.
        Assert.Null(steps[1].AttackFrameActor);
        Assert.Null(steps[2].AttackFrameActor);
        Assert.Equal(gameDelay * 0.1, steps[2].Seconds, 9);
        // Four cells in view: 12 third-cell blits of 20 ms.
        var plan = CombatMovingIconAnimation.Plan(
            new(flight.From.X, flight.From.Y), new(flight.To.X, flight.To.Y), flight.FrameCount, flight.PaceMilliseconds, 7, 7);
        Assert.Equal(0.24, plan.Seconds, 9);
    }

    // cbtacts.pas:916 and 1367-1374: the flight is drawn for the fired
    // item (type 5, 7, 12 or 30: the directional icon), not the launcher.
    [Fact]
    public void MissileFlightIsDrawnForTheFiredItem()
    {
        var steps = Build(
            3,
            new CombatAttackFrameEvent(
                Archer, Goblin, Missile: true, MissileType: new ItemTypeId(5)),
            new CombatAttackFrameEndedEvent(Archer));

        // Due east: direction 2, icon slot 13 + 2.
        Assert.Equal(new CombatMissileFlight(ArcherCell, GoblinCell, 15, 1, 10), steps[1].Missile);
    }

    // cbtacts.pas:915-919: a ranged attack flies its weapon's missile, then
    // a second one for a primary weapon of item type 28 or 29 (lines
    // 1393-1400: picture 21, 2 frames, pace 10, soundIds[2]).
    [Fact]
    public void PrimaryTypeTwentyEightFliesASecondMissileAfterTheWeapons()
    {
        var steps = Build(
            3,
            new CombatAttackFrameEvent(Archer, Goblin, Missile: true, new ItemTypeId(28)),
            new CombatSoundEvent(CombatSoundCue.Miss),
            new CombatAttackEvent(Archer, Goblin, CombatAttackManner.Normal, false, 0),
            new CombatAttackFrameEndedEvent(Archer));

        Assert.Equal(4, steps.Count);
        Assert.Equal(new CombatMissileFlight(ArcherCell, GoblinCell, 20, 2, 20), steps[1].Missile);
        Assert.Equal(new CombatMissileFlight(ArcherCell, GoblinCell, 21, 2, 10), steps[2].Missile);
        Assert.Equal(KrynnSoundCommands.ThrownMissile, steps[2].SoundCommand);
        Assert.Null(steps[3].Missile);
    }

    // The type 28/29 check does not depend on a weapon missile: a melee
    // attack flies one too, and its flight ends the attack frame.
    [Fact]
    public void MeleeAttackWithTypeTwentyNinePrimaryFliesOneMissile()
    {
        var steps = Build(
            3,
            new CombatAttackFrameEvent(Archer, Goblin, Missile: false, new ItemTypeId(29)),
            new CombatSoundEvent(CombatSoundCue.Hit),
            new CombatAttackEvent(Archer, Goblin, CombatAttackManner.Normal, true, 2),
            new CombatAttackFrameEndedEvent(Archer));

        Assert.Equal(3, steps.Count);
        Assert.Equal(Archer, steps[0].AttackFrameActor);
        Assert.Equal(new CombatMissileFlight(ArcherCell, GoblinCell, 21, 2, 10), steps[1].Missile);
        Assert.Null(steps[1].AttackFrameActor);
        Assert.Null(steps[2].AttackFrameActor);
    }

    // cbtacts.pas:898 and 911: MakeAttack's print of the attacker shows as
    // its attack-frame step starts; cbtacts.pas:523-526's reprint of the
    // mover after the attack, with nothing after it, still gets a step.
    [Fact]
    public void PanelPrintsAttachToTheStepThatFollows()
    {
        var attacker = new CombatCreatureInfoEvent(Info(Archer));
        var mover = new CombatCreatureInfoEvent(Info(Goblin));

        var steps = Build(
            3,
            attacker,
            new CombatAttackFrameEvent(Archer, Goblin, Missile: false),
            new CombatSoundEvent(CombatSoundCue.Miss),
            new CombatAttackEvent(Archer, Goblin, CombatAttackManner.FromBehind, false, 0),
            new CombatAttackFrameEndedEvent(Archer),
            mover);

        Assert.Equal(3, steps.Count);
        Assert.Equal([attacker], steps[0].CreatureInfo);
        Assert.Null(steps[1].CreatureInfo);
        Assert.Equal([mover], steps[2].CreatureInfo);
        Assert.Equal(0, steps[2].Seconds);
    }

    private static CombatCreatureInfoSnapshot Info(CharacterId creature) =>
        new(creature, CombatSide.Player, 5, 9, 54, true, CreatureStatus.Okay, false, false);

    private static IReadOnlyList<CombatMessageStep> Build(
        byte gameDelay,
        params CombatEvent[] events) =>
        CombatAttackMessageBuilder.Build(
            events,
            id => id == Archer ? "Archer" : "Goblin",
            id => id == Goblin,
            gameDelay,
            id => id == Archer ? ArcherCell : GoblinCell);
}
