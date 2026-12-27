using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>Something a rest or Fix shows, in the order it happened.</summary>
public abstract record RestNotice
{
    private RestNotice()
    {
    }

    /// <summary>gametime.pas:DisplayRestTime(0): the rest time, drawn again with no field highlighted.</summary>
    public sealed record Time : RestNotice;

    /// <summary>A spell finished being memorized or scribed (magic.pas:PrintCastSpellMsg).</summary>
    public sealed record SpellPrepared(IPartyMember Member, bool Scribed, string Spell) : RestNotice;

    /// <summary>A day of rest healed the party (gametime.pas:CheckRestingHeal).</summary>
    public sealed record PartyHealed(bool AnyHealed) : RestNotice;

    /// <summary>A wandering encounter interrupted the rest.</summary>
    public sealed record Interrupted : RestNotice;

    /// <summary>
    /// charhlp.pas:PrintCreatureMessage with its pause. <paramref name="Resting"/> is true for a message made while the clock runs, when the
    /// window starts a row lower (charhlp.pas:982-985, gametime.pas:514).
    /// </summary>
    public sealed record Creature(IPartyMember? Member, string Text, bool Resting) : RestNotice;

    /// <summary>charhlp.pas:PrintBottomLine.</summary>
    public sealed record BottomLine(string Text) : RestNotice;

    /// <summary>A sound played with the message before it still shown (cbtmap.pas:529-531).</summary>
    public sealed record Sound(ushort Command) : RestNotice;

    /// <summary>The party and the time and position line are drawn again (charhlp.pas:DisplayParty, PrintMiscInfo).</summary>
    public sealed record Redraw : RestNotice;
}

/// <summary>One game's rest and Fix: the clock and the rules, and the parts of the screen the game draws itself.</summary>
public interface IRestScreenHost
{
    /// <summary>The rest time the Rest menu shows and edits.</summary>
    ICampRestTime Time { get; }

    /// <summary>How long a message stays, in tenths of a second.</summary>
    byte TextDelay { get; }

    /// <summary>True while any of the rest time is left.</summary>
    bool Remaining { get; }

    /// <summary>camp.pas:RestForSpellPrep: sets the rest time to the longest preparation and starts an interactive rest.</summary>
    void BeginPreparationRest();

    /// <summary>The start of camp.pas:CampFixMenu; false when there is nothing to do.</summary>
    bool BeginFix();

    /// <summary>Starts one of Fix's silent rests, of the time the last Fix stage set.</summary>
    void BeginFixRest();

    /// <summary>One five-minute step of gametime.pas:CampRest; true in <paramref name="interrupted"/> when an encounter stops the rest.</summary>
    IReadOnlyList<RestNotice> Step(out bool interrupted);

    /// <summary>Fix after its first rest: the cures, and the second rest's time.</summary>
    IReadOnlyList<RestNotice> FinishHealingRest();

    /// <summary>Fix after its second rest.</summary>
    IReadOnlyList<RestNotice> FinishCureRest();

    /// <summary>The rest or Fix is over, stopped by the player, interrupted or complete.</summary>
    void End(bool fix, bool interrupted);

    void DrawParty(IndexedCanvas canvas);

    void DrawPositionAndTime(IndexedCanvas canvas);

    void PlaySound(ushort command);
}

/// <summary>
/// The camp's Rest and Fix screens: camp.pas:RestForSpellPrep (CoK 409-431, DKK 390-411) and CampFixMenu (CoK 969-1130, DKK 926-1293) with
/// gametime.pas:CampRestMenu and CampRest (CoK 279-332 and 484-557, DKK 259-302 and 460-534). Each message of a rest is shown as it happens
/// and waited for. The host feeds it keys, clicks and time until <see cref="IsOpen"/> is false.
/// </summary>
// DECIDED (user, 2026-12-27): DKK's rest messages for both games (CoK gametime.pas:351 'The Whole Party Is Healed', 546 'Your repose is
// suddenly interrupted!').
// DECIDED (user, 2026-12-27): DKK's rest speed for both games, several five-minute steps in each update (CoK's port ran one, so the time
// counted down visibly).
public sealed class RestScreen(CanvasText text, PartyRosterPanel panel, IRestScreenHost host)
{
    // DECIDED (user, 2026-12-24, CA-18): DKK's question for both games, starting on No (CoK gametime.pas:523 'Stop Resting? ',
    // DKK 500 'Stop resting? ', which starts on Yes).
    public const string StopQuestion = "Stop resting? ";
    public const string PartyHealedText = "The whole party is healed";
    public const string InterruptedText = "your repose is suddenly interrupted!";
    public const string MemorizedText = "has memorized";
    public const string ScribedText = "has scribed";
    public const int StepsPerUpdate = 24;

    private const byte LightGreen = 10;
    private const byte White = 15;

    private enum State
    {
        Closed,
        Menu,
        Resting,
        Question,
    }

    private readonly HorizontalMenuView menu = new(text, new HorizontalMenu());
    private readonly MessagePause pause = new(text);
    private readonly Queue<RestNotice> notices = new();
    // Keys pressed while the rest runs: the source leaves them waiting, and the Stop resting? question reads them.
    private readonly List<(char Key, bool Extended)> keys = [];
    private CampRestMenu? restMenu;
    private State state;
    private bool fix;
    private int stage;
    private Action<IndexedCanvas>? afterPause;

    private CampRestMenu Menu => restMenu ??= new CampRestMenu(menu, text, host.Time);

    public bool IsOpen => state != State.Closed;

    /// <summary>True while the Rest menu is up.</summary>
    public bool MenuOpen => state == State.Menu;

    /// <summary>True while the Stop resting? question is up.</summary>
    public bool Asking => state == State.Question;

    /// <summary>The message being waited for, or null.</summary>
    public RestNotice? Shown { get; private set; }

    /// <summary>True once an encounter has interrupted the rest: the camp is left.</summary>
    public bool Interrupted { get; private set; }

    /// <summary>The Rest command: the menu, on <paramref name="firstChoice"/> (1 is Rest).</summary>
    public void OpenRest(IndexedCanvas canvas, int firstChoice)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        Reset(false);
        host.BeginPreparationRest();
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        state = State.Menu;
        Menu.Begin(canvas, firstChoice);
    }

    /// <summary>The Fix command: two silent rests with their cures. It closes at once when there is nothing to do.</summary>
    public void OpenFix(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        Reset(true);
        if (!host.BeginFix())
        {
            host.End(true, false);
            return;
        }

        host.BeginFixRest();
        state = State.Resting;
    }

    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        switch (state)
        {
            case State.Menu:
                if (menu.PressKey(canvas, key, extended) is { } chosen)
                {
                    MenuAnswer(canvas, chosen);
                }
                break;
            case State.Resting when !fix:
                keys.Add((key, extended));
                break;
            case State.Question:
                if (menu.PressKey(canvas, key, extended) is { } answer)
                {
                    Answered(canvas, answer, menu.Menu.ExtendedKey);
                }
                break;
        }
    }

    /// <summary>A click at a character cell; while the rest runs it counts as a key.</summary>
    public void PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (state == State.Resting && !fix)
        {
            keys.Add(('\0', false));
        }
        else if (state is State.Menu or State.Question && menu.PressClick(canvas, column, row, context) is { } click)
        {
            if (state == State.Menu)
            {
                MenuAnswer(canvas, click.Value);
            }
            else
            {
                Answered(canvas, click.Value, click.Extended);
            }
        }
    }

    /// <summary>Time passes: a message's pause runs out, or the rest goes on.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (state != State.Resting)
        {
            return;
        }

        if (afterPause is not null)
        {
            pause.Advance(canvas, elapsedMilliseconds);
            if (pause.IsWaiting)
            {
                return;
            }

            EndPause(canvas);
        }

        if (ShowNotices(canvas))
        {
            return;
        }

        if (stage == 3)
        {
            Finish(canvas);
            return;
        }

        if (!Interrupted && host.Remaining)
        {
            if (keys.Count > 0)
            {
                Ask(canvas);
                return;
            }

            Rest(canvas);
            if (ShowNotices(canvas) || (!Interrupted && host.Remaining))
            {
                return;
            }
        }

        EndRest(canvas);
    }

    private void Reset(bool isFix)
    {
        fix = isFix;
        stage = 1;
        Interrupted = false;
        notices.Clear();
        keys.Clear();
        afterPause = null;
        Shown = null;
    }

    private void Rest(IndexedCanvas canvas)
    {
        for (var step = 0; step < StepsPerUpdate && host.Remaining && !Interrupted && notices.Count == 0; step++)
        {
            var made = host.Step(out var interrupted);
            foreach (var notice in made)
            {
                if (notice is RestNotice.Time)
                {
                    DrawTime(canvas);
                }
                else
                {
                    notices.Enqueue(notice);
                }
            }

            Interrupted |= interrupted;
        }
    }

    // The rest has run out or been interrupted: Fix goes to its next stage.
    private void EndRest(IndexedCanvas canvas)
    {
        if (!fix || Interrupted)
        {
            Finish(canvas);
            return;
        }

        var made = stage == 1 ? host.FinishHealingRest() : host.FinishCureRest();
        foreach (var notice in made)
        {
            notices.Enqueue(notice);
        }

        stage++;
        if (stage == 2)
        {
            host.BeginFixRest();
        }

        if (!ShowNotices(canvas) && stage == 3)
        {
            Finish(canvas);
        }
    }

    // gametime.pas:529-531: the message window is cleared.
    private void Finish(IndexedCanvas canvas)
    {
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        state = State.Closed;
        host.End(fix, Interrupted);
    }

    private void Ask(IndexedCanvas canvas)
    {
        DrawTime(canvas);
        state = State.Question;
        menu.OpenYesNo(canvas, StopQuestion, 1);
        var pending = keys.ToArray();
        keys.Clear();
        foreach (var (key, extended) in pending)
        {
            if (state != State.Question)
            {
                break;
            }

            PressKey(canvas, key, extended);
        }
    }

    private void Answered(IndexedCanvas canvas, byte answer, bool extended)
    {
        if (extended)
        {
            // YesNoMenu asks again on Escape or an arrow (menucore.pas:742-752).
            menu.OpenYesNo(canvas, StopQuestion, 1);
            return;
        }

        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        keys.Clear();
        if (answer == 0)
        {
            Finish(canvas);
            return;
        }

        state = State.Resting;
    }

    private void MenuAnswer(IndexedCanvas canvas, byte answer)
    {
        switch (Menu.Answer(canvas, answer, menu.Menu.ExtendedKey))
        {
            case CampRestChoice.Rest:
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                DrawTime(canvas);
                state = State.Resting;
                break;
            case CampRestChoice.Exit:
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                Finish(canvas);
                break;
        }
    }

    private void DrawTime(IndexedCanvas canvas) => CampRestMenu.DrawTime(canvas, text, host.Time, null);

    // Shows the notices until one has to be waited for; true while it is.
    private bool ShowNotices(IndexedCanvas canvas)
    {
        while (afterPause is null && notices.Count > 0)
        {
            var next = notices.Dequeue();
            Show(canvas, next);
            if (afterPause is not null)
            {
                Shown = next;
                pause.TextDelay = host.TextDelay;
                pause.PauseOnly();
                if (!pause.IsWaiting)
                {
                    EndPause(canvas);
                }
            }
        }

        return afterPause is not null;
    }

    private void EndPause(IndexedCanvas canvas)
    {
        var after = afterPause;
        afterPause = null;
        Shown = null;
        after?.Invoke(canvas);
    }

    private void Show(IndexedCanvas canvas, RestNotice notice)
    {
        switch (notice)
        {
            case RestNotice.Time:
                DrawTime(canvas);
                break;
            case RestNotice.SpellPrepared prepared:
                DrawTimeUnlessFix(canvas);
                // magic.pas:PrintCastSpellMsg, outside a fight.
                CanvasText.ClearRect(canvas, 1, 18, 38, 22);
                panel.DisplayCreatureName(canvas, prepared.Member, 1, 19, false, InterfaceState.Camping);
                text.DisplayString(
                    canvas, prepared.Member.Name.Length + 2, 19, LightGreen, 0, prepared.Scribed ? ScribedText : MemorizedText);
                text.DisplayString(canvas, 1, 20, LightGreen, 0, prepared.Spell);
                afterPause = ClearMessage;
                break;
            case RestNotice.PartyHealed healed:
                DrawTimeUnlessFix(canvas);
                text.DisplayString(canvas, 1, 19, LightGreen, 0, PartyHealedText);
                if (healed.AnyHealed)
                {
                    host.DrawParty(canvas);
                }
                afterPause = ClearMessage;
                break;
            case RestNotice.Interrupted:
                PartyRosterPanel.ClearMessageWindow(canvas, InterfaceState.Camping);
                DrawTimeUnlessFix(canvas);
                text.DisplayString(canvas, 1, 19, White, 0, InterruptedText);
                afterPause = _ => { };
                break;
            case RestNotice.Creature creature:
                var top = creature.Resting ? 18 : 17;
                CanvasText.ClearRect(canvas, 1, top, 38, 22);
                if (creature.Member is { } member)
                {
                    panel.DisplayCreatureName(canvas, member, 1, top + 1, false, InterfaceState.Camping);
                }
                new MessageWindow(text).Print(canvas, 1, top + 2, 38, 22, LightGreen, 0, true, creature.Text);
                afterPause = ClearMessage;
                break;
            case RestNotice.BottomLine line:
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                text.DisplayString(canvas, 0, 24, LightGreen, 0, line.Text.Length > 40 ? line.Text[..40] : line.Text);
                afterPause = screen => CanvasText.ClearRect(screen, 0, 24, 39, 24);
                break;
            case RestNotice.Sound sound:
                host.PlaySound(sound.Command);
                afterPause = ClearMessage;
                break;
            case RestNotice.Redraw:
                host.DrawParty(canvas);
                host.DrawPositionAndTime(canvas);
                break;
        }
    }

    private void DrawTimeUnlessFix(IndexedCanvas canvas)
    {
        if (!fix)
        {
            DrawTime(canvas);
        }
    }

    // The window is cleared after a message, unless its sound comes next.
    private void ClearMessage(IndexedCanvas canvas)
    {
        if (notices.TryPeek(out var next) && next is RestNotice.Sound)
        {
            return;
        }

        PartyRosterPanel.ClearMessageWindow(canvas, InterfaceState.Camping);
    }
}
