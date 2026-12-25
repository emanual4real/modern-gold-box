using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatAttackMessageBuilderTests
{
    private static readonly CharacterId Draconian = new(1002);
    private static readonly CharacterId Goldmoon = new(2);
    private const byte GameDelay = 3;

    private static readonly CombatPanelLine AttackerName =
        new(23, 10, CombatMessagePanel.Yellow, "Draconian");
    private static readonly CombatPanelLine AttacksText =
        new(23, 11, CombatMessagePanel.LightGreen, "Attacks");
    private static readonly CombatPanelLine DefenderName =
        new(23, 12, CombatMessagePanel.LightCyan, "Goldmoon");

    [Fact]
    public void MissPrintsAttackerDefenderAndMissesWithTheMissSound()
    {
        // cbtacts.pas:862-864 starts soundIds[5] (command 9) before
        // ProcessAttackResult; lines 306-336 print "Attacks" from row 10,
        // the defender on row 12 and "and Misses" from row 13, then
        // PauseOnly (gameDelay * 100 ms) and ClearMessageWindow.
        var steps = Build(
            new CombatSoundEvent(CombatSoundCue.Miss),
            new CombatAttackEvent(
                Draconian,
                Goldmoon,
                CombatAttackManner.Normal,
                Hit: false,
                ShownDamage: 0));

        var step = Assert.Single(steps);
        Assert.Equal(Draconian, step.Creature);
        Assert.Equal(KrynnSoundCommands.Miss, step.SoundCommand);
        Assert.Equal(0.3, step.Seconds, 6);
        Assert.Null(step.DownedCreature);
        Assert.Equal(
            [
                AttackerName,
                AttacksText,
                DefenderName,
                new CombatPanelLine(23, 13, CombatMessagePanel.LightGreen, "and Misses"),
            ],
            step.Lines);
    }

    [Fact]
    public void EachHitStartsItsOwnHitSound()
    {
        // cbtacts.pas:844-861: soundIds[3] (command 7) plays for each
        // hitting swing before its ProcessAttackResult.
        var steps = Build(
            new CombatSoundEvent(CombatSoundCue.Hit),
            Hit(2),
            new CombatSoundEvent(CombatSoundCue.Hit),
            Hit(3));

        Assert.Equal(2, steps.Count);
        Assert.All(steps, step => Assert.Equal(KrynnSoundCommands.Hit, step.SoundCommand));
    }

    [Fact]
    public void KillPrintsGoesDownAndIsKilledThenTheDownedStep()
    {
        // cbtacts.pas:336-359: row = curRow + 1 after the result (rows
        // 13-14 here, so 15); "goes down" there in LightRed (inPlay = 0),
        // row + 2; "is killed" at row 17 for a dead creature; then
        // CreatureDowned with soundIds[1] (command 5).
        var steps = Build(
            new CombatSoundEvent(CombatSoundCue.Hit),
            Hit(12),
            new CombatGoesDownEvent(Goldmoon, CreatureStatus.Dead),
            new CombatCreatureDownedEvent(Goldmoon));

        Assert.Equal(2, steps.Count);
        var downed = steps[1];
        Assert.Equal(Goldmoon, downed.DownedCreature);
        Assert.Equal(KrynnSoundCommands.CreatureDowned, downed.SoundCommand);
        Assert.Equal(CombatDownedAnimation.Seconds(GameDelay), downed.Seconds, 6);
        Assert.Equal(
            [
                AttackerName,
                AttacksText,
                DefenderName,
                new CombatPanelLine(23, 13, CombatMessagePanel.LightGreen, "Hitting for 12"),
                new CombatPanelLine(23, 14, CombatMessagePanel.LightGreen, "points of damage"),
                new CombatPanelLine(23, 15, CombatMessagePanel.LightRed, "Goldmoon"),
                new CombatPanelLine(23, 16, CombatMessagePanel.LightGreen, "goes down"),
                new CombatPanelLine(23, 17, CombatMessagePanel.LightRed, "Goldmoon"),
                new CombatPanelLine(23, 18, CombatMessagePanel.LightGreen, "is killed"),
            ],
            downed.Lines);
    }

    [Fact]
    public void DyingPrintsAndIsDyingTwoRowsBelowGoesDown()
    {
        // cbtacts.pas:350-352: DisplayString(23, row, 'and is Dying').
        var steps = Build(
            Hit(5),
            new CombatGoesDownEvent(Goldmoon, CreatureStatus.Dying),
            new CombatCreatureDownedEvent(Goldmoon));

        var lines = steps[1].Lines!;
        Assert.Contains(
            new CombatPanelLine(23, 17, CombatMessagePanel.LightGreen, "and is Dying"),
            lines);
        Assert.DoesNotContain(lines, line => line.Text == "is killed");
    }

    [Fact]
    public void ExplodedCreatureGoesDownWithAPauseInsteadOfCreatureDowned()
    {
        // cbtacts.pas:356-361: no CreatureDowned for an exploded or
        // revived creature; PauseOnly instead.
        var steps = Build(
            Hit(5),
            new CombatGoesDownEvent(Goldmoon, CreatureStatus.Exploded));

        Assert.Equal(2, steps.Count);
        Assert.Null(steps[1].DownedCreature);
        Assert.Null(steps[1].SoundCommand);
        Assert.Equal(0.3, steps[1].Seconds, 6);
    }

    [Fact]
    public void GoneDefenderSkipsTheResultAndGoesDownBelowTheAttackLine()
    {
        // cbtacts.pas:334-335: no DisplayMessageWindow for a Gone
        // defender, so row = curRow + 1 follows "Attacks" (row 11) to 12;
        // "goes down" there clears the defender's name (charhlp.pas:978),
        // and "is killed" (line 353) follows at row 14.
        var steps = Build(
            new CombatSoundEvent(CombatSoundCue.Hit),
            new CombatAttackEvent(
                Draconian,
                Goldmoon,
                CombatAttackManner.Normal,
                Hit: true,
                ShownDamage: 5,
                DefenderGone: true),
            new CombatGoesDownEvent(Goldmoon, CreatureStatus.Gone),
            new CombatCreatureDownedEvent(Goldmoon));

        Assert.Equal(2, steps.Count);
        Assert.Equal([AttackerName, AttacksText, DefenderName], steps[0].Lines);
        Assert.Equal(
            [
                AttackerName,
                AttacksText,
                new CombatPanelLine(23, 12, CombatMessagePanel.LightRed, "Goldmoon"),
                new CombatPanelLine(23, 13, CombatMessagePanel.LightGreen, "goes down"),
                new CombatPanelLine(23, 14, CombatMessagePanel.LightRed, "Goldmoon"),
                new CombatPanelLine(23, 15, CombatMessagePanel.LightGreen, "is killed"),
            ],
            steps[1].Lines);
    }

    [Fact]
    public void GoneDefenderMissSkipsAndMisses()
    {
        // cbtacts.pas:334: the status check also covers a miss.
        var steps = Build(
            new CombatAttackEvent(
                Draconian,
                Goldmoon,
                CombatAttackManner.FromBehind,
                Hit: false,
                ShownDamage: 0,
                DefenderGone: true));

        Assert.Equal(
            [AttackerName, AttacksText, DefenderName],
            Assert.Single(steps).Lines);
    }

    [Fact]
    public void SlayHelplessPrintsItsMannerAndCruelBlow()
    {
        // cbtacts.pas:308 and 321-322.
        var steps = Build(
            new CombatAttackEvent(
                Draconian,
                Goldmoon,
                CombatAttackManner.SlayHelpless,
                Hit: true,
                ShownDamage: 1));

        Assert.Equal(
            [
                AttackerName,
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "slays helpless"),
                DefenderName,
                new CombatPanelLine(23, 13, CombatMessagePanel.LightGreen, "with one cruel"),
                new CombatPanelLine(23, 14, CombatMessagePanel.LightGreen, "blow"),
            ],
            Assert.Single(steps).Lines);
    }

    [Theory]
    [InlineData(CombatAttackManner.Normal, "Attacks")]
    [InlineData(CombatAttackManner.FromBehind, "Attacks")]
    [InlineData(CombatAttackManner.Backstab, "-Backstabs-")]
    [InlineData(CombatAttackManner.SlayHelpless, "slays helpless")]
    public void MannerTextCoversEveryManner(CombatAttackManner manner, string expected)
    {
        // cbtacts.pas:306-311.
        Assert.Equal(expected, CombatAttackMessageBuilder.MannerText(manner));
    }

    [Theory]
    [InlineData(CombatAttackManner.Normal, true, 1, "Hitting for 1 point of damage")]
    [InlineData(CombatAttackManner.Normal, true, 2, "Hitting for 2 points of damage")]
    [InlineData(CombatAttackManner.Normal, true, 0, "Hitting for 0 points of damage")]
    [InlineData(CombatAttackManner.Normal, false, 0, "and Misses")]
    [InlineData(CombatAttackManner.FromBehind, true, 1, "(from behind) Hitting for 1 point of damage")]
    [InlineData(CombatAttackManner.FromBehind, false, 0, "(from behind) and Misses")]
    [InlineData(CombatAttackManner.Backstab, true, 9, "Hitting for 9 points of damage")]
    [InlineData(CombatAttackManner.Backstab, false, 0, "and Misses")]
    [InlineData(CombatAttackManner.SlayHelpless, true, 1, "with one cruel blow")]
    public void ResultTextFollowsTheSourceBranches(
        CombatAttackManner manner,
        bool hit,
        byte shown,
        string expected)
    {
        // cbtacts.pas:315-333: the "(from behind) " prefix only for manner
        // 1; "point" only when shownDamage = 1.
        Assert.Equal(
            expected,
            CombatAttackMessageBuilder.ResultText(
                new(Draconian, Goldmoon, manner, hit, shown)));
    }

    [Fact]
    public void KillCreatureMessageThenDownedThenPause()
    {
        // fxengine.pas:245-262: PrintCreatureMessage without the effect
        // flag, CreatureDowned, then PauseOnly and ClearMessageWindow.
        var steps = Build(
            new CombatCreatureMessageEvent(Goldmoon, "is disrupted"),
            new CombatCreatureDownedEvent(Goldmoon),
            new CombatPauseEvent(),
            new CombatMessageWindowClearedEvent());

        Assert.Equal(2, steps.Count);
        Assert.Equal(Goldmoon, steps[0].DownedCreature);
        Assert.Equal(KrynnSoundCommands.CreatureDowned, steps[0].SoundCommand);
        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.LightCyan, "Goldmoon"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "is disrupted"),
            ],
            steps[0].Lines);
        Assert.Null(steps[1].DownedCreature);
        Assert.Null(steps[1].SoundCommand);
        Assert.Equal(0.3, steps[1].Seconds, 6);
        Assert.Equal(steps[0].Lines, steps[1].Lines);
    }

    [Fact]
    public void RemovedCreaturePrintsPausesAndClears()
    {
        // fxengine.pas:664-673 PutOutOfPlayWithStatus: PrintCreatureMessage
        // with the effect flag while the icon is drawn (name in its in-play
        // colour), PauseOnly and ClearMessageWindow, then the icon goes.
        var steps = Build(
            new CombatCreatureRemovedEvent(Draconian, "Got Away"),
            new CombatPauseEvent());

        Assert.Equal(2, steps.Count);
        Assert.Equal(Draconian, steps[0].RemovedCreature);
        Assert.Null(steps[0].DownedCreature);
        Assert.Null(steps[0].SoundCommand);
        Assert.Equal(0.3, steps[0].Seconds, 6);
        Assert.Equal(
            [
                AttackerName,
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "Got Away"),
            ],
            steps[0].Lines);
        Assert.Empty(steps[1].Lines!);
    }

    [Fact]
    public void TurnUndeadShowsTheMessageThenEachDestroyedSkull()
    {
        // cbtacts.pas:690-692: "turns undead..." through PauseOnly;
        // 713-714: "Is destroyed" stays up through CreatureDowned's flash
        // and pause; 725: ClearMessageWindow with no further pause.
        var steps = Build(
            new CombatCreatureMessageEvent(Goldmoon, "turns undead..."),
            new CombatPauseEvent(),
            new CombatCreatureMessageEvent(Draconian, "Is destroyed"),
            new CombatCreatureDownedEvent(Draconian),
            new CombatMessageWindowClearedEvent(),
            new CombatMessageWindowClearedEvent());

        Assert.Equal(2, steps.Count);
        Assert.Equal(Goldmoon, steps[0].Creature);
        Assert.Equal(0.3, steps[0].Seconds, 6);
        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.LightCyan, "Goldmoon"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "turns undead..."),
            ],
            steps[0].Lines);
        Assert.Equal(Draconian, steps[1].DownedCreature);
        Assert.Equal(KrynnSoundCommands.CreatureDowned, steps[1].SoundCommand);
        // 9 x 10 ms, then PauseOnly.
        Assert.Equal(0.39, steps[1].Seconds, 6);
        Assert.Equal(
            [
                AttackerName,
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "Is destroyed"),
            ],
            steps[1].Lines);
    }

    [Fact]
    public void DownedAfterAPendingSoundKeepsBothSounds()
    {
        // A sound started just before CreatureDowned (here the hit sound
        // of a swing that kills through a disruption) plays first, then
        // soundIds[1] with the flash (cbtmap.pas:542).
        var steps = Build(
            new CombatSoundEvent(CombatSoundCue.Hit),
            new CombatCreatureDownedEvent(Goldmoon));

        Assert.Equal(2, steps.Count);
        Assert.Equal(KrynnSoundCommands.Hit, steps[0].SoundCommand);
        Assert.Equal(0, steps[0].Seconds);
        Assert.Null(steps[0].DownedCreature);
        Assert.Equal(KrynnSoundCommands.CreatureDowned, steps[1].SoundCommand);
        Assert.Equal(Goldmoon, steps[1].DownedCreature);
    }

    [Fact]
    public void EffectMessagePausesOnce()
    {
        // charhlp.pas:990-993: the effect flag pauses, then clears.
        var step = Assert.Single(Build(
            new CombatCreatureMessageEvent(Draconian, "sweeps", Pause: true)));

        Assert.Equal(0.3, step.Seconds, 6);
        Assert.Equal(
            [
                AttackerName,
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "sweeps"),
            ],
            step.Lines);
    }

    [Fact]
    public void AvoidedMissilePausesOnAvoidsItThenPrintsTheZeroPointHit()
    {
        // cbtacts.pas:843-848: soundIds[3] (command 7) starts, then
        // CalcWeaponDamage's condition 5 runs effhndlr.pas:1211
        // PrintCreatureMessage(defender, 'Avoids it', 10, True): the name
        // on row 10, the text from row 11, PauseOnly and clear
        // (charhlp.pas:977-993). ProcessAttackResult then prints the hit
        // with the zeroed currentDamage (lines 320-336), wrapped in the
        // 23..38 window.
        var steps = Build(
            new CombatSoundEvent(CombatSoundCue.Hit),
            new CombatCreatureMessageEvent(Goldmoon, "Avoids it", Pause: true),
            Hit(0));

        Assert.Equal(2, steps.Count);
        Assert.Equal(KrynnSoundCommands.Hit, steps[0].SoundCommand);
        Assert.Equal(0.3, steps[0].Seconds, 6);
        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.LightCyan, "Goldmoon"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "Avoids it"),
            ],
            steps[0].Lines);
        Assert.Null(steps[1].SoundCommand);
        Assert.Equal(0.3, steps[1].Seconds, 6);
        Assert.Equal(
            [
                AttackerName,
                AttacksText,
                DefenderName,
                new CombatPanelLine(23, 13, CombatMessagePanel.LightGreen, "Hitting for 0"),
                new CombatPanelLine(23, 14, CombatMessagePanel.LightGreen, "points of damage"),
            ],
            steps[1].Lines);
    }

    [Fact]
    public void BottomLineHoldsForPauseOnly()
    {
        // charhlp.pas:965-971 PrintBottomLine: row 24, PauseOnly, clear.
        var step = CombatActionMessageBuilder.BottomLine(
            Draconian,
            "Escape is blocked",
            GameDelay);

        Assert.Equal("Escape is blocked", step.BottomLine);
        Assert.Equal(0.3, step.Seconds, 6);
    }

    private static CombatAttackEvent Hit(byte damage) =>
        new(Draconian, Goldmoon, CombatAttackManner.Normal, Hit: true, ShownDamage: damage);

    // combatai.pas:623-625 PrintBottomLine('Magic On') during a computer
    // turn: charhlp.pas:965-971 shows row 24 for PauseOnly and leaves the
    // side panel alone; "flees in panic" (line 90) then prints and pauses.
    [Fact]
    public void BottomLineEventHoldsRowTwentyFourForAPause()
    {
        var steps = Build(
            new CombatBottomLineEvent("Magic On"),
            new CombatCreatureMessageEvent(
                Draconian,
                "flees in panic",
                Pause: true));

        Assert.Equal(2, steps.Count);
        Assert.Equal("Magic On", steps[0].BottomLine);
        Assert.Equal(0.3, steps[0].Seconds, 6);
        Assert.Empty(steps[0].Lines!);
        Assert.Null(steps[1].BottomLine);
        Assert.Equal(
            [
                AttackerName,
                new CombatPanelLine(
                    23,
                    11,
                    CombatMessagePanel.LightGreen,
                    "flees in panic"),
            ],
            steps[1].Lines);
        Assert.Equal(0.3, steps[1].Seconds, 6);
    }

    [Fact]
    public void MoveStepAddsNoPanelStepAndDoesNotLendItsSoundToTheGuardAttack()
    {
        // cbtacts.pas:431-432: soundIds[6] for the step, then
        // GuardersAttack's MakeAttack with its own miss sound (line 861).
        // The step is shown by the move's cue, so only the attack's line
        // becomes a step, with the miss sound.
        var steps = Build(
            new CombatMoveStepEvent(Goldmoon, new(1, 1), new(2, 1)),
            new CombatSoundEvent(CombatSoundCue.Step),
            new CombatSoundEvent(CombatSoundCue.Miss),
            new CombatAttackEvent(
                Draconian,
                Goldmoon,
                CombatAttackManner.Normal,
                Hit: false,
                ShownDamage: 0));

        var step = Assert.Single(steps);
        Assert.Equal(KrynnSoundCommands.Miss, step.SoundCommand);
    }

    [Fact]
    public void MoveStepAfterAnOpportunityAttackIsItsOwnStepWithTheStepSound()
    {
        // combat.pas:484-488: AttacksOfOpportunity's line, then
        // CombatMoveCreature moves the icon with soundIds[6]
        // (cbtacts.pas:420-431) and no Delay.
        var move = new CombatMoveStepEvent(Goldmoon, new(1, 1), new(2, 1));
        var steps = Build(
            new CombatSoundEvent(CombatSoundCue.Miss),
            new CombatAttackEvent(
                Draconian,
                Goldmoon,
                CombatAttackManner.Normal,
                Hit: false,
                ShownDamage: 0),
            move,
            new CombatSoundEvent(CombatSoundCue.Step));

        Assert.Equal(2, steps.Count);
        Assert.Null(steps[0].MoveStep);
        Assert.Equal(KrynnSoundCommands.Miss, steps[0].SoundCommand);
        Assert.Equal(move, steps[1].MoveStep);
        Assert.Equal(KrynnSoundCommands.Step, steps[1].SoundCommand);
        Assert.Equal(Goldmoon, steps[1].Creature);
        Assert.Equal(0, steps[1].Seconds);
    }

    [Fact]
    public void MoveStepAloneAddsNoPanelStep()
    {
        Assert.Empty(Build(
            new CombatMoveStepEvent(Goldmoon, new(1, 1), new(2, 1)),
            new CombatSoundEvent(CombatSoundCue.Step)));
    }

    private static IReadOnlyList<CombatMessageStep> Build(params CombatEvent[] events) =>
        CombatAttackMessageBuilder.Build(
            events,
            id => id == Draconian ? "Draconian" : "Goldmoon",
            id => id == Draconian,
            GameDelay);
}
