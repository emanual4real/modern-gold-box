using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampRestProcessTests
{
    private static readonly SpellId LevelOne = new(SpellKind.BlessCleric);
    private static readonly SpellId LevelThree = new(SpellKind.Curse);
    private static readonly SpellId OtherLevelOne = new(SpellKind.CureLightWounds);

    private readonly CampSpellPreparation preparation = new(
    [
        new(LevelOne, 1),
        new(LevelThree, 3),
        new(OtherLevelOne, 1),
    ]);

    [Fact]
    public void SpellPreparationRestsForTheLongestMember()
    {
        // camp.pas:418-427: the rest time is the longest member
        // preparation, and each member keeps its own base hours.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        first.Spells.SetMemorized(0, LevelOne, true);
        second.Spells.SetMemorized(0, LevelThree, true);
        var session = CreateSession(first, second);

        CampRestProcess.BeginSpellPreparation(
            session,
            preparation,
            new NeverRandom());

        Assert.Equal((6, 45), (session.RestTime.Hours, session.RestTime.Minutes));
        Assert.Equal(4, first.Spells.SpellPreparation);
        Assert.Equal(6, second.Spells.SpellPreparation);
    }

    [Fact]
    public void LevelOneSpellFinishesOnTheLastStepOfItsRest()
    {
        // gametime.pas:431-477: four base hours take 48 steps, then
        // the level-1 timer of 3 steps runs; 255 minutes is 51 steps.
        // gametime.pas:529-534: the rest time is redrawn every fifth
        // step, and gametime.pas:377-378 redraws it before a message.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, LevelOne, true);
        var session = CreateSession(caster);
        var rest = CampRestProcess.BeginSpellPreparation(
            session,
            preparation,
            new NeverRandom());

        for (var step = 1; step <= 50; step++)
        {
            var events = rest.Step();

            Assert.Equal(
                step % 5 == 0
                    ? [CampRestEventKind.RestTimeDisplayed]
                    : [],
                events.Select(restEvent => restEvent.Kind));
            Assert.True(caster.Spells.Memorized[0]!.Pending);
        }
        Assert.True(rest.Active);

        var last = rest.Step();

        Assert.Equal(
            [
                CampRestEventKind.RestTimeDisplayed,
                CampRestEventKind.SpellCompleted,
            ],
            last.Select(restEvent => restEvent.Kind));
        Assert.Equal(
            new CampSpellCompletion(caster.Identity.Id, LevelOne, false),
            last[1].Completion);
        Assert.False(caster.Spells.Memorized[0]!.Pending);
        Assert.False(rest.Active);
        Assert.False(rest.Interrupted);
    }

    [Fact]
    public void SpellsFinishOneAtATimeThreeStepsPerLevel()
    {
        // gametime.pas:442-448: each finished spell restarts the
        // timer at three steps per level of the next pending spell.
        // Six base hours (72 steps) + level 1 (3) + level 3 (9).
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, LevelOne, true);
        caster.Spells.SetMemorized(1, LevelThree, true);
        var session = CreateSession(caster);
        var rest = CampRestProcess.BeginSpellPreparation(
            session,
            preparation,
            new NeverRandom());

        var completedAt = new List<(int Step, SpellId Spell, int Left)>();
        for (var step = 1; rest.Active; step++)
        {
            foreach (var restEvent in rest.Step())
            {
                if (restEvent.Kind == CampRestEventKind.SpellCompleted)
                {
                    completedAt.Add((
                        step,
                        restEvent.Completion!.Spell,
                        session.RestTime.Hours * 60 +
                        session.RestTime.Minutes));
                }
            }
        }

        Assert.Equal(
            [(75, LevelOne, 45), (84, LevelThree, 0)],
            completedAt);
    }

    [Fact]
    public void ScribingFinishesBeforeMemorizing()
    {
        // gametime.pas:445-446: the scroll scan runs first; the
        // memorize scan only finishes a spell when no scribing did.
        // gametime.pas:413-415: the spell becomes known and leaves
        // the scroll.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, LevelOne, true);
        var scroll = CreateScroll(10, OtherLevelOne, pending: true);
        caster.AddItem(scroll);
        var session = CreateSession(caster);
        var rest = CampRestProcess.BeginSpellPreparation(
            session,
            preparation,
            new NeverRandom());

        var completions = new List<(int Step, CampSpellCompletion Spell)>();
        for (var step = 1; rest.Active; step++)
        {
            completions.AddRange(rest.Step()
                .Where(restEvent => restEvent.Completion is not null)
                .Select(restEvent => (step, restEvent.Completion!)));
        }

        Assert.Equal(
            [
                (51, new CampSpellCompletion(
                    caster.Identity.Id,
                    OtherLevelOne,
                    true)),
                (54, new CampSpellCompletion(
                    caster.Identity.Id,
                    LevelOne,
                    false)),
            ],
            completions);
        Assert.True(caster.Spells.Known[OtherLevelOne.ChampionsNumber - 1]);
        Assert.DoesNotContain(scroll, caster.Inventory);
    }

    [Fact]
    public void EachMemberRunsItsOwnTimer()
    {
        // gametime.pas:438-450: every member is advanced on every
        // step, so two casters finish on the same step in party order.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        first.Spells.SetMemorized(0, LevelOne, true);
        second.Spells.SetMemorized(0, OtherLevelOne, true);
        var session = CreateSession(first, second);
        var rest = CampRestProcess.BeginSpellPreparation(
            session,
            preparation,
            new NeverRandom());

        for (var step = 1; step <= 50; step++)
        {
            Assert.DoesNotContain(
                rest.Step(),
                restEvent => restEvent.Completion is not null);
        }
        var last = rest.Step();

        Assert.Equal(
            [
                new CampRestEvent(CampRestEventKind.RestTimeDisplayed),
                new CampRestEvent(
                    CampRestEventKind.SpellCompleted,
                    new(first.Identity.Id, LevelOne, false)),
                new CampRestEvent(CampRestEventKind.RestTimeDisplayed),
                new CampRestEvent(
                    CampRestEventKind.SpellCompleted,
                    new(second.Identity.Id, OtherLevelOne, false)),
            ],
            last);
    }

    [Fact]
    public void TwoCastersWithTwoSpellsEachFinishInStepTogether()
    {
        // The DOS acceptance scenario in User Acceptance.md. camp.pas:47-91
        // gives each member 4 h + 2 x 15 min = 4:30 of rest (54 steps).
        // gametime.pas:456-476 starts each timer at 3 steps after the
        // 48th step; gametime.pas:438-450 finishes the first spell of
        // every member on step 51 (0:15 left) and the second on step 54
        // (0:00 left), in party order each time.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        first.Spells.SetMemorized(0, LevelOne, true);
        first.Spells.SetMemorized(1, OtherLevelOne, true);
        second.Spells.SetMemorized(0, OtherLevelOne, true);
        second.Spells.SetMemorized(1, LevelOne, true);
        var session = CreateSession(first, second);
        var rest = CampRestProcess.BeginSpellPreparation(
            session,
            preparation,
            new NeverRandom());
        Assert.Equal(4, session.RestTime.Hours);
        Assert.Equal(30, session.RestTime.Minutes);

        var completions =
            new List<(int Step, CharacterId Member, SpellId Spell, int Left)>();
        for (var step = 1; rest.Active; step++)
        {
            foreach (var restEvent in rest.Step())
            {
                if (restEvent.Completion is { } done)
                {
                    completions.Add((
                        step,
                        done.Character,
                        done.Spell,
                        session.RestTime.Hours * 60 +
                        session.RestTime.Minutes));
                }
            }
        }

        Assert.Equal(
            [
                (51, first.Identity.Id, LevelOne, 15),
                (51, second.Identity.Id, OtherLevelOne, 15),
                (54, first.Identity.Id, OtherLevelOne, 0),
                (54, second.Identity.Id, LevelOne, 0),
            ],
            completions);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EffectHandlerMessagesAreReportedAfterTheTimeStep(
        bool interactive)
    {
        // gametime.pas:535 AdvanceTime(5, 1) ages Slow Poison out;
        // EH-11 (user, 2026-12-25) prints 'collapses from poison' before
        // gametime.pas:536 checks the heal. The handlers print whether or
        // not the rest is interactive (Fix rests silently).
        var caster = CreateCharacter(1);
        caster.CurrentHitPoints = 5;
        caster.AddEffect(new(KnownEffectIds.SlowPoison, 5, 1, 1));
        caster.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        var session = CreateSession(caster);
        session.RestTime.SetHoursAndMinutes(60);
        var rest = new CampRestProcess(
            session,
            preparation,
            new NeverRandom(),
            interactive);

        var events = rest.Step();

        Assert.Equal(
            [
                new CampRestEvent(
                    CampRestEventKind.CreatureMessage,
                    Message: new(caster.Identity.Id, "collapses from poison", true)),
                // fxengine.pas:256-257, cbtmap.pas:529-531: CreatureDowned.
                new CampRestEvent(
                    CampRestEventKind.CreatureMessage,
                    Message: CreatureMessage.SoundCommand(caster.Identity.Id, 5)),
            ],
            events);
        Assert.Equal(CreatureStatus.Unconscious, caster.Status);
    }

    [Fact]
    public void SilentRestOnlyRedrawsTheRestTimeForMessages()
    {
        // gametime.pas:531-534 redraws only when interactive, but
        // gametime.pas:377 always redraws before a spell message.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, LevelOne, true);
        var session = CreateSession(caster);
        session.RestTime.SetHoursAndMinutes(
            preparation.CalculateTotalMinutes(caster));
        var rest = new CampRestProcess(
            session,
            preparation,
            new NeverRandom(),
            interactive: false);

        for (var step = 1; step <= 50; step++)
        {
            Assert.Empty(rest.Step());
        }

        Assert.Equal(
            [
                CampRestEventKind.RestTimeDisplayed,
                CampRestEventKind.SpellCompleted,
            ],
            rest.Step().Select(restEvent => restEvent.Kind));
    }

    [Fact]
    public void PendingSpellWithoutBaseWaitFinishesOnTheFirstStep()
    {
        // gametime.pas:442-447: a member with no preparation wait and
        // an idle timer finishes its first pending spell at once; a
        // rest that skips RestForSpellPrep (camp.pas:1120) gets here.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, LevelOne, true);
        var session = CreateSession(caster);
        session.RestTime.SetHoursAndMinutes(10);
        var rest = new CampRestProcess(
            session,
            preparation,
            new NeverRandom(),
            interactive: false);

        var events = rest.Step();

        Assert.Contains(
            events,
            restEvent =>
                restEvent.Kind == CampRestEventKind.SpellCompleted);
        Assert.False(caster.Spells.Memorized[0]!.Pending);
    }

    [Fact]
    public void WholePartyHealsAfterADayOfSteps()
    {
        // gametime.pas:337-357: the 288th step restores one hit point
        // to each member and announces it; interactive rest redraws
        // the rest time first.
        var wounded = CreateCharacter(1);
        wounded.MaximumHitPoints = 10;
        wounded.CurrentHitPoints = 5;
        var session = CreateSession(wounded);
        session.RestTime.Add(CampRestField.Days);
        var rest = new CampRestProcess(
            session,
            preparation,
            new NeverRandom(),
            interactive: true);

        for (var step = 1; step <= 287; step++)
        {
            Assert.DoesNotContain(
                rest.Step(),
                restEvent =>
                    restEvent.Kind == CampRestEventKind.PartyHealed);
        }
        Assert.Equal(5, wounded.CurrentHitPoints);

        var last = rest.Step();

        Assert.Equal(
            [
                new CampRestEvent(CampRestEventKind.RestTimeDisplayed),
                new CampRestEvent(
                    CampRestEventKind.PartyHealed,
                    PartyChanged: true),
            ],
            last);
        Assert.Equal(6, wounded.CurrentHitPoints);
        Assert.Equal(0, session.NaturalHealingElapsedMinutes);
        Assert.False(rest.Active);
    }

    [Fact]
    public void EveryStepAdvancesFiveMinutesEvenWhenLessRemains()
    {
        // gametime.pas:528,535: the step clears a rest time below five
        // minutes but still advances the game clock by five.
        var session = CreateSession(CreateCharacter(1));
        session.RestTime.SetHoursAndMinutes(3);
        var rest = new CampRestProcess(
            session,
            preparation,
            new NeverRandom(),
            interactive: false);

        rest.Step();

        Assert.False(rest.Active);
        Assert.Equal(5, session.Clock[GameClockUnit.Minute]);
        Assert.Throws<InvalidOperationException>(() => rest.Step());
    }

    [Fact]
    public void InterruptionIsRolledOncePerRestPeriod()
    {
        // gametime.pas:539-552: every restPeriod steps a d100 at or
        // below interruptPct interrupts the rest.
        var session = CreateSession(CreateCharacter(1));
        InMemoryKrynnWorld.AdoptNewGame(session).SetRestInterruption(3, 50);
        session.RestTime.SetHoursAndMinutes(60);
        var random = new SequenceRandom(51, 50);
        var rest = new CampRestProcess(
            session,
            preparation,
            random,
            interactive: false);

        for (var step = 1; step <= 5; step++)
        {
            Assert.Empty(rest.Step());
        }
        Assert.Equal(1, random.Calls);

        var interrupted = rest.Step();

        Assert.Equal(
            [
                CampRestEventKind.RestTimeDisplayed,
                CampRestEventKind.Interrupted,
            ],
            interrupted.Select(restEvent => restEvent.Kind));
        Assert.True(rest.Interrupted);
        Assert.False(rest.Active);
        Assert.Equal(30, session.RestTime.Minutes);
    }

    [Fact]
    public void RestTicksCarryFromOneRestToTheNext()
    {
        // gdvars.pas:225 and gameinit.pas:154: the tick count toward
        // the rest period is only cleared when the game starts.
        var session = CreateSession(CreateCharacter(1));
        InMemoryKrynnWorld.AdoptNewGame(session).SetRestInterruption(4, 100);
        session.RestTime.SetHoursAndMinutes(15);
        var first = new CampRestProcess(
            session,
            preparation,
            new SequenceRandom(1),
            interactive: false);
        while (first.Active)
        {
            first.Step();
        }
        Assert.False(first.Interrupted);
        Assert.Equal(3, session.RestTicks);

        session.RestTime.SetHoursAndMinutes(15);
        var second = new CampRestProcess(
            session,
            preparation,
            new SequenceRandom(1),
            interactive: false);
        second.Step();

        Assert.True(second.Interrupted);
        Assert.Equal(0, session.RestTicks);
    }

    [Fact]
    public void AreaWithoutARestPeriodNeverRolls()
    {
        // gametime.pas:539.
        var session = CreateSession(CreateCharacter(1));
        InMemoryKrynnWorld.AdoptNewGame(session).SetRestInterruption(0, 100);
        session.RestTime.SetHoursAndMinutes(30);
        var rest = new CampRestProcess(
            session,
            preparation,
            new NeverRandom(),
            interactive: false);

        while (rest.Active)
        {
            rest.Step();
        }

        Assert.False(rest.Interrupted);
        Assert.Equal(0, session.RestTicks);
    }

    [Fact]
    public void StoppingEndsTheRestWithoutFinishingSpells()
    {
        // gametime.pas:521-526: stop leaves the loop; camp.pas:429
        // then clears what is left of the rest time.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, LevelOne, true);
        var session = CreateSession(caster);
        var rest = CampRestProcess.BeginSpellPreparation(
            session,
            preparation,
            new NeverRandom());
        rest.Step();

        rest.Stop();
        rest.CompleteSpellPreparation();

        Assert.False(rest.Active);
        Assert.True(session.RestTime.IsZero);
        Assert.True(caster.Spells.Memorized[0]!.Pending);
    }

    [Fact]
    public void RestingAgainRestartsTheBaseWait()
    {
        // camp.pas:90: every RestForSpellPrep stores the full base
        // hours again, and gametime.pas:499-504 clears the timers.
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, LevelOne, true);
        var session = CreateSession(caster);
        var first = CampRestProcess.BeginSpellPreparation(
            session,
            preparation,
            new NeverRandom());
        for (var step = 0; step < 36; step++)
        {
            first.Step();
        }
        Assert.Equal(1, caster.Spells.SpellPreparation);
        first.Stop();
        first.CompleteSpellPreparation();

        CampRestProcess.BeginSpellPreparation(
            session,
            preparation,
            new NeverRandom());

        Assert.Equal(4, caster.Spells.SpellPreparation);
        Assert.Equal((4, 15), (session.RestTime.Hours, session.RestTime.Minutes));
    }

    // User override: Fix's rest leaves queued spells for a real rest
    // (DKK camp.pas:1265-1280).
    [Fact]
    public void RestWithoutMemorizingLeavesSpellsPending()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, LevelOne, true);
        var session = CreateSession(caster);
        session.RestTime.SetHoursAndMinutes(60);
        var rest = new CampRestProcess(
            session,
            preparation,
            new NeverRandom(),
            interactive: false,
            fixRest: true);

        while (rest.Active)
        {
            rest.Step();
        }

        Assert.True(caster.Spells.Memorized[0]!.Pending);
    }

    // User decision 2026-12-27: DKK's rule (gametime.pas:340-344, 374 there) for CoK: Fix's rest scribes nothing.
    [Fact]
    public void FixRestLeavesScrollSpellsPending()
    {
        var caster = CreateCharacter(1);
        caster.AddItem(CreateScroll(1, LevelOne, pending: true));
        var session = CreateSession(caster);
        session.RestTime.SetHoursAndMinutes(60);
        var rest = new CampRestProcess(session, preparation, new NeverRandom(), interactive: false, fixRest: true);

        while (rest.Active)
        {
            rest.Step();
        }

        Assert.True(Assert.IsType<ScrollData>(caster.Inventory[0].Variant).First.Pending);
    }

    // User decision 2026-12-27: a disabled character memorizes nothing (DKK gametime.pas:344).
    [Fact]
    public void DisabledCharacterDoesNotMemorize()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, LevelOne, true);
        caster.InPlay = false;
        var session = CreateSession(caster);
        session.RestTime.SetHoursAndMinutes(60);
        var rest = new CampRestProcess(session, preparation, new NeverRandom(), interactive: false);

        while (rest.Active)
        {
            rest.Step();
        }

        Assert.True(caster.Spells.Memorized[0]!.Pending);
    }

    private static CampSession CreateSession(params Character[] members) =>
        new(new Party(members));

    private static Character CreateCharacter(int id) =>
        new(
            new CharacterIdentity(
                new(id),
                $"Character {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private static Item CreateScroll(
        int id,
        SpellId spell,
        bool pending) =>
        new(
            new(id),
            "Scroll",
            new(40),
            new ScrollData(
                new(spell, pending),
                new(new(0), false),
                new(new(0), false)));

    private sealed class NeverRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            throw new InvalidOperationException(
                "This rest must not roll dice.");
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        public int Calls { get; private set; }

        public int Next(int minimumInclusive, int maximumInclusive) =>
            values[Calls++];
    }
}
