using ModernGoldBox.Core.Camp;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Camp;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// The camp's Rest and Fix (CoK camp.pas:409-431 and 969-1130, gametime.pas:279-332 and 484-557) on the shared screen, with the CoK camp
// session as its host.
public sealed class ChampionsRestScreenTests
{
    private const char Enter = '\r';
    private const char Escape = (char)27;

    // camp.pas:418-427 sets the rest time; camp.pas:429 clears it, and gametime.pas:328 and 514-520: Exit or Escape skips the rest loop.
    [Theory]
    [InlineData('e', false)]
    [InlineData(Escape, true)]
    public void LeavingTheRestMenuDoesNotRest(char key, bool extended)
    {
        var rest = OpenRest(out var camp, out var cleric, pending: 1);
        Assert.True(rest.Screen.MenuOpen);
        Assert.Equal("00:04:15", rest.Time);
        Assert.False(rest.Session.CampEntryMessageVisible);

        rest.Screen.PressKey(rest.Canvas, key, extended);

        Assert.False(rest.Screen.IsOpen);
        Assert.Equal(CampScreenMode.Commands, rest.Session.Mode);
        Assert.True(camp.RestTime.IsZero);
        Assert.True(cleric.Spells.Memorized[0]!.Pending);
        Assert.Equal(0, camp.Clock[GameClockUnit.Minute]);
    }

    // gametime.pas:308-327: Hours picks the field and Add changes it.
    [Fact]
    public void TheRestMenuEditsTheTime()
    {
        var rest = OpenRest(out _, out _, pending: 1);

        rest.Press('h');
        rest.Press('a');

        Assert.Equal("00:05:15", rest.Time);
    }

    // camp.pas:728 does not reset horizontalChoice, so the rest menu opens on its fifth word, Add, and Exit goes back to the Magic menu.
    [Fact]
    public void RestFromTheMagicMenuKeepsItsHighlight()
    {
        var session = new CampScreenSession(new CampSession(new Party([Cleric()])), new FixedRandom());
        session.MoveSelection(2);
        session.Activate();
        session.ActivateHotkey('R');
        var rest = Start(session);

        rest.Press(Enter);
        Assert.Equal("00:00:05", rest.Time);
        rest.Press('e');

        Assert.Equal(CampScreenMode.Magic, session.Mode);
    }

    // gametime.pas:520-521: the loop needs rest time left.
    [Fact]
    public void RestWithNoTimeEndsAtOnce()
    {
        var rest = OpenRest(out var camp, out _, pending: 0);

        rest.Press('r');
        rest.Tick();

        Assert.False(rest.Screen.IsOpen);
        Assert.Equal(CampScreenMode.Commands, rest.Session.Mode);
        Assert.Equal(0, camp.Clock[GameClockUnit.Minute]);
    }

    // gametime.pas:431-477 and 377-378: two level-1 spells need 4 hours and two 15-minute timers, and each is announced and waited for.
    // camp.pas:430 prints the position line only once the rest is over.
    [Fact]
    public void RestAnnouncesEachSpellAndThenPrintsTheTime()
    {
        var rest = OpenRest(out var camp, out var cleric, pending: 2);
        Assert.Equal("00:04:30", rest.Time);
        rest.Press('r');

        var first = Assert.IsType<RestNotice.SpellPrepared>(rest.RunToMessage());
        Assert.Equal(("Cleric", false, "Cure Light Wounds"), (first.Member.Name, first.Scribed, first.Spell));
        Assert.Equal("00:00:15", rest.Time);
        Assert.False(cleric.Spells.Memorized[0]!.Pending);
        Assert.True(cleric.Spells.Memorized[1]!.Pending);
        Assert.EndsWith(" 00:00 camping", rest.Session.PositionAndTime);

        rest.Wait();
        Assert.IsType<RestNotice.SpellPrepared>(rest.RunToMessage());
        rest.Wait();

        Assert.False(rest.Screen.IsOpen);
        Assert.False(cleric.Spells.Memorized[1]!.Pending);
        Assert.Equal(CampScreenMode.Commands, rest.Session.Mode);
        Assert.Equal((4, 3), (camp.Clock[GameClockUnit.Hour], camp.Clock[GameClockUnit.TenMinutes]));
        Assert.EndsWith(" 04:30 camping", rest.Session.PositionAndTime);
    }

    // gametime.pas:535 ages Slow Poison out on the first step; EH-11 (user, 2026-12-25): KillCreature prints 'collapses from poison' with
    // PrintCreatureMessage (charhlp.pas:973-994), then CreatureDowned's sound plays with the message still shown (cbtmap.pas:529-531).
    [Fact]
    public void RestShowsEffectHandlerMessagesAndPlaysTheirSound()
    {
        var rest = OpenRest(out _, out var cleric, pending: 1);
        cleric.CurrentHitPoints = 5;
        cleric.AddEffect(new(KnownEffectIds.SlowPoison, 5, 1, 1));
        cleric.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        var sounds = new List<ushort>();
        rest.Session.RestSound = sounds.Add;
        rest.Press('r');

        var message = Assert.IsType<RestNotice.Creature>(rest.RunToMessage());
        Assert.Equal(("Cleric", "collapses from poison", true), (message.Member!.Name, message.Text, message.Resting));
        Assert.Empty(sounds);
        rest.Wait();

        Assert.IsType<RestNotice.Sound>(rest.Screen.Shown);
        Assert.Equal([(ushort)5], sounds);
    }

    // gametime.pas:522-527: input is checked before each step; menucore.pas:747 starts the question on No.
    [Fact]
    public void AKeyDuringTheRestAsksAndNoGoesOn()
    {
        var rest = OpenRest(out var camp, out var cleric, pending: 1);
        rest.Press('r');
        rest.Press('x');

        rest.Tick();
        Assert.True(rest.Screen.Asking);
        rest.Tick();
        Assert.Equal(0, camp.Clock[GameClockUnit.Minute]);
        rest.Press('n');
        Assert.False(rest.Screen.Asking);
        rest.RunToMessage();
        rest.Wait();

        Assert.Equal(CampScreenMode.Commands, rest.Session.Mode);
        Assert.False(cleric.Spells.Memorized[0]!.Pending);
    }

    // gametime.pas:524-525; the key that was waiting is read by the Yes/No menu itself (menucore.pas:247-249).
    [Fact]
    public void YesAsTheWaitingKeyStopsTheRest()
    {
        var rest = OpenRest(out var camp, out var cleric, pending: 1);
        rest.Press('r');
        rest.Press('y');

        rest.Tick();

        Assert.False(rest.Screen.IsOpen);
        Assert.Equal(CampScreenMode.Commands, rest.Session.Mode);
        Assert.True(cleric.Spells.Memorized[0]!.Pending);
        Assert.True(camp.RestTime.IsZero);
    }

    // menucore.pas:359-363 and 747: Enter as the waiting key takes No. menucore.pas:748-750: Escape asks again.
    [Fact]
    public void EnterTakesNoAndEscapeDoesNotAnswer()
    {
        var rest = OpenRest(out _, out _, pending: 1);
        rest.Press('r');
        rest.Press(Enter);
        rest.Tick();
        Assert.True(rest.Screen.IsOpen);
        Assert.False(rest.Screen.Asking);

        rest.Screen.PressKey(rest.Canvas, Escape, true);
        rest.Tick();
        rest.Screen.PressKey(rest.Canvas, Escape, true);

        Assert.True(rest.Screen.Asking);
    }

    // gametime.pas:522: a key pressed during a message waits until the pause has ended.
    [Fact]
    public void AKeyPressedDuringAMessageIsSeenBeforeTheNextStep()
    {
        var rest = OpenRest(out _, out var cleric, pending: 2);
        rest.Press('r');
        rest.RunToMessage();

        rest.Press('y');
        Assert.NotNull(rest.Screen.Shown);
        rest.Wait();

        Assert.False(rest.Screen.IsOpen);
        Assert.True(cleric.Spells.Memorized[1]!.Pending);
    }

    // gametime.pas:539-552 and camp.pas:1150: an interruption ends the camp after the message pause; camp.pas:428-430 still prints the line.
    [Fact]
    public void AnInterruptedRestShowsItsMessageAndLeavesCamp()
    {
        var rest = OpenRest(out var camp, out var cleric, pending: 1);
        camp.GetOrCreateKrynnWorld().SetRestInterruption(1, 100);
        rest.Press('r');

        Assert.IsType<RestNotice.Interrupted>(rest.RunToMessage());
        Assert.False(rest.Session.RestInterrupted);
        rest.Wait();

        Assert.True(rest.Session.RestInterrupted);
        Assert.True(rest.Session.ExitRequested);
        Assert.True(cleric.Spells.Memorized[0]!.Pending);
        Assert.EndsWith(" 00:05 camping", rest.Session.PositionAndTime);
    }

    // gametime.pas:337-357: a day of rest is 288 steps.
    [Fact]
    public void WholePartyHealMessageAppearsAfterADayOfRest()
    {
        var rest = OpenRest(out var camp, out var cleric, pending: 0);
        cleric.MaximumHitPoints = 10;
        cleric.CurrentHitPoints = 4;
        rest.Press('d');
        rest.Press('a');
        rest.Press('r');

        var healed = Assert.IsType<RestNotice.PartyHealed>(rest.RunToMessage());
        Assert.True(healed.AnyHealed);
        Assert.Equal(1, camp.Clock[GameClockUnit.Day]);
        Assert.Equal(5, cleric.CurrentHitPoints);
        rest.Wait();
        Assert.Equal(CampScreenMode.Commands, rest.Session.Mode);
    }

    [Fact]
    public void TwoDayRestExposesUpdatedMoonPhase()
    {
        var rest = OpenRest(out var camp, out _, pending: 0);
        var world = camp.GetOrCreateKrynnWorld();
        rest.Press('d');
        rest.Press('a');
        rest.Press('a');
        rest.Press('r');

        while (rest.Screen.IsOpen)
        {
            rest.Wait();
        }

        Assert.Equal(2, camp.Clock[GameClockUnit.Day]);
        Assert.Equal((2, 3, 2), rest.Session.TopJunctions);
        Assert.Equal((2, 3, 2), (world.TopJunction(0), world.TopJunction(1), world.TopJunction(2)));
    }

    // camp.pas:1118-1126: Fix rests silently, taking no keys, then heals and puts the rest time back.
    [Fact]
    public void FixRestsSilentlyThenHealsAndRestoresTheRestTime()
    {
        var rest = OpenFix(out var camp, out var cleric, interrupted: false);
        Assert.False(rest.Screen.MenuOpen);
        Assert.Equal(9, cleric.CurrentHitPoints);
        rest.Press('x');

        while (rest.Screen.IsOpen)
        {
            rest.Wait();
            Assert.False(rest.Screen.Asking);
        }

        Assert.Equal(CampScreenMode.Commands, rest.Session.Mode);
        Assert.Equal(10, cleric.CurrentHitPoints);
        Assert.Equal(15, camp.RestTime.Minutes);
        Assert.EndsWith(" 00:10 camping", rest.Session.PositionAndTime);
    }

    // camp.pas:1120-1126: an interrupted Fix heals nothing, keeps its rest time and leaves the pre-rest time line.
    [Fact]
    public void AnInterruptedFixDoesNotHealOrRestoreTheRestTime()
    {
        var rest = OpenFix(out var camp, out var cleric, interrupted: true);

        Assert.IsType<RestNotice.Interrupted>(rest.RunToMessage());
        rest.Wait();

        Assert.True(rest.Session.RestInterrupted);
        Assert.Equal(9, cleric.CurrentHitPoints);
        Assert.Equal(4, camp.RestTime.Minutes);
        Assert.EndsWith(" 00:00 camping", rest.Session.PositionAndTime);
    }

    /// <summary>The rest screen over a session that has chosen Rest or Fix, opened as the desktop host opens it.</summary>
    internal static Rest Start(CampScreenSession session)
    {
        Assert.Equal(CampScreenMode.Resting, session.Mode);
        var canvas = new IndexedCanvas(320, 200);
        var text = new CanvasText([.. Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * CanvasText.CellSize)]);
        var screen = new RestScreen(text, new PartyRosterPanel(text), session.RestScreenHost);
        if (session.RestIsFix)
        {
            screen.OpenFix(canvas);
        }
        else
        {
            screen.OpenRest(canvas, session.RestActionSelection + 1);
        }
        return new(session, screen, canvas);
    }

    private static Character Cleric()
    {
        var cleric = new Character(new(new(1), "Cleric", Race.Human, CharacterClass.Cleric, 0, 0), new(), new());
        cleric.Progression.SetClassLevel(0, 1);
        return cleric;
    }

    private static Rest OpenRest(out CampSession camp, out Character cleric, int pending)
    {
        cleric = Cleric();
        for (var slot = 0; slot < pending; slot++)
        {
            cleric.Spells.SetMemorized(slot, new(SpellKind.CureLightWounds), pending: true);
        }
        camp = new CampSession(new Party([cleric]));
        var session = new CampScreenSession(camp, new FixedRandom());
        session.MoveSelection(3);
        session.Activate();
        return Start(session);
    }

    private static Rest OpenFix(out CampSession camp, out Character cleric, bool interrupted)
    {
        cleric = Cleric();
        cleric.MaximumHitPoints = 10;
        cleric.CurrentHitPoints = 9;
        cleric.SpellSlots.Set(0, 1, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        camp = new CampSession(new Party([cleric]));
        if (interrupted)
        {
            camp.GetOrCreateKrynnWorld().SetRestInterruption(1, 100);
        }
        var session = new CampScreenSession(camp, new FixedRandom());
        // Set after the session, which enters the camp and clears it.
        camp.RestTime.SetHoursAndMinutes(15);
        Assert.True(session.ActivateHotkey('F'));
        return Start(session);
    }

    internal sealed record Rest(CampScreenSession Session, RestScreen Screen, IndexedCanvas Canvas)
    {
        public string Time => $"{Session.Session.RestTime.DaysText}:{Session.Session.RestTime.HoursText}:{Session.Session.RestTime.MinutesText}";

        public void Press(char key) => Screen.PressKey(Canvas, key, false);

        public void Tick() => Screen.Advance(Canvas, 0);

        public void Wait() => Screen.Advance(Canvas, 60_000);

        public RestNotice RunToMessage()
        {
            for (var update = 0; update < 500 && Screen.IsOpen && Screen.Shown is null; update++)
            {
                Tick();
            }
            return Assert.IsAssignableFrom<RestNotice>(Screen.Shown);
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
