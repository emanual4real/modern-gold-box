using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Magic;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// camp.pas:RestForSpellPrep (390-411) and CampFixMenu (926-1293) on the screen, with gametime.pas:CampRestMenu (259-302), DisplayRestTime
/// (236-254) and CampRest's loop. The rest runs a few five-minute steps each update, so the window keeps drawing and a key can ask to stop.
/// </summary>
// PORT DEFECT: gametime.pas:CampRest and camp.pas:CampFixMenu show each message of the rest as it happens and wait for it. Fix here runs
// all of its rest at once and then shows the messages in order, so the party shown with a message is already healed; the Rest screen
// shows each message as it happens, between steps.
public sealed partial class CampMenu
{
    public const string RestLabel = "Rest Time:";
    public const string RestWords = "Rest Days Hours Mins Add Subtract Exit";
    public const string StopRest = "Stop resting? ";
    public const string PartyHealedText = "The whole party is healed";
    public const string InterruptedText = "your repose is suddenly interrupted!";
    public const string MemorizedText = "has memorized";
    public const string ScribedText = "has scribed";
    private const byte White = 15;
    private const int StepsPerUpdate = 24;

    private sealed record Message(Action<IndexedCanvas> Show, Action<IndexedCanvas>? After);

    private readonly Queue<Message> queue = new();
    private Message? shown;
    private CampWork? work;
    private CampRestMenu? restMenu;

    // The rest time as the shared Rest menu edits it: gametime.pas:CampRestMenu's Add and Subtract on the selected field (ApplyRestMenuChoice).
    private sealed class RestTimeState(CampMenu owner) : ICampRestTime
    {
        public string DaysText => GameTime.TwoDigitStr(owner.work!.Time.RestTime[4]);

        public string HoursText => GameTime.TwoDigitStr(owner.work!.Time.RestTime[3]);

        public string MinutesText => GameTime.TwoDigitStr(unchecked((ushort)(10 * owner.work!.Time.RestTime[2] + owner.work.Time.RestTime[1])));

        public void Add(CampRestField field) => owner.work!.Time.ApplyRestMenuChoice(4, Component(field));

        public void Subtract(CampRestField field) => owner.work!.Time.ApplyRestMenuChoice(5, Component(field));

        private static int Component(CampRestField field) => field switch
        {
            CampRestField.Days => 4,
            CampRestField.Hours => 3,
            _ => 2,
        };
    }
    private bool restInterrupted;
    private bool restStopped;
    private bool fixing;
    private Mode restReturn;

    // One host for the rest and for Fix: the notifications are queued and shown in order.
    private sealed class RestHost(CampMenu owner, bool interactive) : ICampFixHost
    {
        public bool InputPending => false;

        public void ShowRestTime(int highlight)
        {
            if (interactive)
            {
                owner.DrawRestTime(owner.currentCanvas!, highlight);
            }
        }

        public bool ConfirmStop() => false;

        public bool RestMenu() => true;

        public void SpellPrepared(RoundCreature creature, bool scribed, byte spell) => owner.queue.Enqueue(new Message(
            canvas =>
            {
                if (interactive)
                {
                    owner.DrawRestTime(canvas, 0);
                }
                // magic.pas:PrintCastSpellMsg (2816-2823), outside a fight.
                CanvasText.ClearRect(canvas, 1, 18, 38, 22);
                var name = creature.Character.Identity.Name;
                owner.Pnl.DisplayCreatureName(canvas, creature.Character, 1, 19, false, InterfaceState.Camping);
                owner.Txt.DisplayString(canvas, name.Length + 2, 19, LightGreen, 0, scribed ? ScribedText : MemorizedText);
                owner.Txt.DisplayString(canvas, 1, 20, LightGreen, 0, SpellNames.Get(spell));
            },
            canvas => PartyPanel.ClearMessageWindow(canvas, InterfaceState.Camping)));

        public void PartyHealed(bool anyHealed) => owner.queue.Enqueue(new Message(
            canvas =>
            {
                if (interactive)
                {
                    owner.DrawRestTime(canvas, 0);
                }
                owner.Txt.DisplayString(canvas, 1, 19, LightGreen, 0, PartyHealedText);
                if (anyHealed)
                {
                    owner.Pnl.DisplayParty(canvas, owner.St.Party, owner.St.CurrentIndex, InterfaceState.Camping, false);
                }
            },
            canvas => PartyPanel.ClearMessageWindow(canvas, InterfaceState.Camping)));

        public void Interrupted()
        {
            owner.restInterrupted = true;
            owner.queue.Enqueue(new Message(
                canvas =>
                {
                    PartyPanel.ClearMessageWindow(canvas, InterfaceState.Camping);
                    if (interactive)
                    {
                        owner.DrawRestTime(canvas, 0);
                    }
                    owner.Txt.DisplayString(canvas, 1, 19, White, 0, InterruptedText);
                },
                _ => { }));
        }

        public void Announce(RoundCreature creature, string message) => owner.queue.Enqueue(new Message(
            canvas =>
            {
                CanvasText.ClearRect(canvas, 1, 17, 38, 22);
                owner.Pnl.DisplayCreatureName(canvas, creature.Character, 1, 18, false, InterfaceState.Camping);
                new MessageWindow(owner.Txt).Print(canvas, 1, 19, 38, 22, LightGreen, 0, true, message);
            },
            canvas => PartyPanel.ClearMessageWindow(canvas, InterfaceState.Camping)));

        // charhlp.pas:DisplayParty and PrintMiscInfo (camp.pas:1272-1273, 1283-1284): the party and the time and position line.
        public void Redraw() => owner.queue.Enqueue(new Message(
            canvas =>
            {
                owner.Pnl.DisplayParty(canvas, owner.St.Party, owner.St.CurrentIndex, InterfaceState.Camping, false);
                if (owner.St.Scene is { } scene)
                {
                    owner.Pnl.PrintMiscInfo(canvas, scene, InterfaceState.Camping, owner.TraceActive);
                }
            },
            null));

        // magic.pas:1845 SpellRemoveCurse on the member: its messages join the queue through the engine's message service.
        public void RemoveCurse(RoundCreature creature)
        {
            var caster = owner.work!;
            caster.Engine.State.SpellTargets.Clear();
            caster.Engine.State.SpellTargets.Add(creature);
            var previous = caster.Engine.Messages;
            caster.Engine.Messages = new QueuedMessages(this);
            caster.Caster.SpellRemoveCurse();
            caster.Engine.Messages = previous;
        }

        // charhlp.pas:PrintNameStringAnim outside a fight is PrintCreatureMessage(creature, text, 10, True) (charhlp.pas:1306).
        private sealed class QueuedMessages(RestHost host) : ICombatMessages
        {
            public void CreatureMessage(RoundCreature creature, string text, bool pause) => host.Announce(creature, text);

            public void NameAnimation(RoundCreature creature, bool effect, string text) => host.Announce(creature, text);

            public void SpellLine(string text)
            {
            }
        }
    }

    private IndexedCanvas? currentCanvas;

    private CanvasText Txt => text;

    private PartyPanel Pnl => panel;

    private ICampState St => state;

    // gametime.pas:236-254 DisplayRestTime: the label, then days, hours and minutes, the selected field in white.
    private void DrawRestTime(IndexedCanvas canvas, int highlight)
    {
        var time = work!.Time;
        byte Color(int field) => field == highlight ? White : LightGreen;
        text.DisplayString(canvas, 1, 17, LightGreen, 0, RestLabel);
        var x = 11;
        for (var field = 4; field >= 3; field--)
        {
            text.DisplayString(canvas, x + 1, 17, Color(field), 0, GameTime.TwoDigitStr(time.RestTime[field]));
            text.DisplayString(canvas, x + 3, 17, LightGreen, 0, ":");
            x += 3;
        }
        text.DisplayString(canvas, x + 1, 17, Color(2), 0, GameTime.TwoDigitStr((ushort)(10 * time.RestTime[2] + time.RestTime[1])));
    }

    private void BeginWork(IndexedCanvas canvas)
    {
        currentCanvas = canvas;
        work = state.Work;
        work.Refresh();
        queue.Clear();
        shown = null;
        restInterrupted = false;
        restStopped = false;
    }

    // camp.pas:390-411 RestForSpellPrep: the longest preparation sets the rest time, which the player may change before resting.
    private void StartRest(IndexedCanvas canvas, Mode returnTo)
    {
        BeginWork(canvas);
        fixing = false;
        restReturn = returnTo;
        var party = state.Party.ToList();
        Array.Clear(work!.Time.RestTime);
        CampRules.SpellPrepRestTime(party, work.Time.RestTime);
        for (var index = 0; index < party.Count; index++)
        {
            if (!ReferenceEquals(party[index], state.Party[index]))
            {
                state.ReplaceMember(index, party[index]);
            }
        }
        work.Refresh();
        work.Time.BeginRest(true, new RestHost(this, true));
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        DrawRestTime(canvas, 0);
        mode = Mode.RestMenu;
        restMenu ??= new CampRestMenu(menu, text, new RestTimeState(this));
        // PORT DEFECT fixed: the port always began on Rest; the Magic menu's Rest keeps that menu's highlight in both sources.
        restMenu.Begin(canvas, returnTo == Mode.Magic ? 5 : 1);
    }

    // gametime.pas:CampRestMenu (CoK 279-332, DKK 259-302) on the shared menu. DECIDED (user, 2026-12-24, CA-18): another extended key is
    // ignored, as CoK does; DKK 288-292 leaves the menu on it.
    private void RestMenuAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        switch (restMenu!.Answer(canvas, answer, extended))
        {
            case CampRestChoice.Rest:
                mode = Mode.Resting;
                break;
            case CampRestChoice.Exit:
                restStopped = true;
                FinishRest(canvas);
                break;
        }
    }

    private void AskStop(IndexedCanvas canvas)
    {
        if (queue.Count > 0 || shown is not null)
        {
            return;
        }
        DrawRestTime(canvas, 0);
        mode = Mode.StopQuestion;
        menu.OpenYesNo(canvas, StopRest, 1);
    }

    private void StopAnswer(IndexedCanvas canvas, byte answer)
    {
        if (answer == 0)
        {
            restStopped = true;
            FinishRest(canvas);
            return;
        }
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        mode = Mode.Resting;
    }

    // Shows the queued messages one at a time, each held for the text delay; true while one is waiting or more are queued.
    private bool PumpMessages(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        if (shown is not null)
        {
            pause.Advance(canvas, elapsedMilliseconds);
            if (pause.IsWaiting)
            {
                return true;
            }
            shown.After?.Invoke(canvas);
            shown = null;
        }
        while (queue.Count > 0)
        {
            var next = queue.Dequeue();
            next.Show(canvas);
            if (next.After is null)
            {
                continue;
            }
            pause.TextDelay = state.TextDelay;
            pause.PauseOnly();
            shown = next;
            if (pause.IsWaiting)
            {
                return true;
            }
            next.After(canvas);
            shown = null;
        }
        return false;
    }

    private void AdvanceRest(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        if (PumpMessages(canvas, elapsedMilliseconds))
        {
            return;
        }
        if (mode == Mode.Messages)
        {
            FinishFix(canvas);
            return;
        }
        var time = work!.Time;
        var host = new RestHost(this, true);
        for (var step = 0; step < StepsPerUpdate && time.RestRemaining && !restInterrupted && queue.Count == 0; step++)
        {
            if (time.RestStep(true, host))
            {
                restInterrupted = true;
            }
        }
        if (queue.Count > 0)
        {
            return;
        }
        if (!time.RestRemaining || restInterrupted)
        {
            FinishRest(canvas);
        }
    }

    // gametime.pas:529-531 and camp.pas:408-410: the rows are cleared, the rest time is reset and the party is redrawn.
    private void FinishRest(IndexedCanvas canvas)
    {
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        Array.Clear(work!.Time.RestTime);
        work.Commit();
        if (restInterrupted)
        {
            Close(canvas, true);
            return;
        }
        RedrawRequested = true;
        afterRedraw = restReturn == Mode.Main ? Reopen : OpenMagic;
        mode = Mode.Pause;
    }

    // camp.pas:926-1293 CampFixMenu.
    private void StartFix(IndexedCanvas canvas)
    {
        BeginWork(canvas);
        fixing = true;
        var fix = work!.CreateFix(Math.Max(state.CurrentIndex, 0));
        var interrupted = state.Party.Count > 0 && fix.Run(state.AntiMagic, new RestHost(this, false));
        work.Commit();
        restInterrupted = interrupted;
        mode = Mode.Messages;
    }

    private void FinishFix(IndexedCanvas canvas)
    {
        fixing = false;
        if (restInterrupted)
        {
            Close(canvas, true);
            return;
        }
        Reopen(canvas);
    }
}
