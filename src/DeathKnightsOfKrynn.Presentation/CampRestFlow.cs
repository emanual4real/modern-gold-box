using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Core.Characters;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Magic;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>camp.pas:RestForSpellPrep (390-411) and CampFixMenu (926-1293) on the shared <see cref="RestScreen"/>, over DKK's clock and party.</summary>
public sealed partial class CampMenu
{
    private const byte White = 15;
    private CampWork? work;
    private RestScreen? rest;
    private RestHost? restHost;
    private Mode restReturn;
    private bool fixing;

    private RestScreen Rest => rest ??= new RestScreen(text, panel, restHost ??= new RestHost(this));

    private PartyPanel Pnl => panel;

    private ICampState St => state;

    // camp.pas:390-411 RestForSpellPrep: the Magic menu's Rest keeps that menu's highlight in both sources.
    private void StartRest(IndexedCanvas canvas, Mode returnTo)
    {
        BeginWork();
        fixing = false;
        restReturn = returnTo;
        mode = Mode.Rest;
        Rest.OpenRest(canvas, returnTo == Mode.Magic ? 5 : 1);
    }

    // camp.pas:926-1293 CampFixMenu.
    private void StartFix(IndexedCanvas canvas)
    {
        BeginWork();
        fixing = true;
        mode = Mode.Rest;
        Rest.OpenFix(canvas);
        RestAnswered(canvas);
    }

    private void BeginWork()
    {
        work = state.Work;
        work.Refresh();
    }

    // After a key, a click or time: the camp takes over once the rest screen has closed.
    private void RestAnswered(IndexedCanvas canvas)
    {
        if (rest is not { IsOpen: false })
        {
            return;
        }

        if (rest.Interrupted)
        {
            Close(canvas, true);
        }
        else if (fixing)
        {
            Reopen(canvas);
        }
        else
        {
            // camp.pas:408-410: the party is redrawn.
            RedrawRequested = true;
            afterRedraw = restReturn == Mode.Main ? Reopen : OpenMagic;
            mode = Mode.Pause;
        }
    }

    // DKK's rest and Fix as the shared screen asks for them: the clock and the party are CampWork's, and the engine's notifications of one
    // step or stage are collected as notices.
    private sealed class RestHost(CampMenu owner) : IRestScreenHost, ICampFixHost
    {
        private List<RestNotice> notices = [];
        private CampFix? fix;
        private bool interrupted;
        private bool fixRest;

        private CampWork Work => owner.work!;

        public ICampRestTime Time { get; } = new RestTimeState(owner);

        public byte TextDelay => owner.St.TextDelay;

        public bool Remaining => Work.Time.RestRemaining;

        public void BeginPreparationRest()
        {
            var party = owner.St.Party.ToList();
            Array.Clear(Work.Time.RestTime);
            CampRules.SpellPrepRestTime(party, Work.Time.RestTime);
            for (var index = 0; index < party.Count; index++)
            {
                if (!ReferenceEquals(party[index], owner.St.Party[index]))
                {
                    owner.St.ReplaceMember(index, party[index]);
                }
            }

            Work.Refresh();
            fix = null;
            fixRest = false;
            Work.Time.BeginRest(true, this);
            notices.Clear();
        }

        public bool BeginFix()
        {
            if (owner.St.Party.Count == 0)
            {
                return false;
            }

            fix = Work.CreateFix(Math.Max(owner.St.CurrentIndex, 0));
            return fix.Begin(owner.St.AntiMagic);
        }

        // camp.pas:1265-1280: no spell is memorized or scribed in Fix's rests.
        public void BeginFixRest()
        {
            fixRest = true;
            Work.Time.CampRestActive = true;
            Work.Time.BeginRest(false, this);
        }

        public IReadOnlyList<RestNotice> Step(out bool stopped)
        {
            interrupted = false;
            var encounter = Work.Time.RestStep(!fixRest, this);
            stopped = encounter || interrupted;
            return Take();
        }

        public IReadOnlyList<RestNotice> FinishHealingRest()
        {
            Work.Time.CampRestActive = false;
            fix!.FinishHealingRest(this);
            return Take();
        }

        public IReadOnlyList<RestNotice> FinishCureRest()
        {
            Work.Time.CampRestActive = false;
            fix!.FinishCureRest(this);
            return Take();
        }

        // gametime.pas:529-531 and camp.pas:408-410: the rest time is reset after a rest; Fix puts back the one it saved.
        public void End(bool wasFix, bool wasInterrupted)
        {
            Work.Time.CampRestActive = false;
            if (!wasFix)
            {
                Array.Clear(Work.Time.RestTime);
            }

            Work.Commit();
        }

        public void DrawParty(IndexedCanvas canvas) =>
            owner.Pnl.DisplayParty(canvas, owner.St.Party, owner.St.CurrentIndex, InterfaceState.Camping, false);

        public void DrawPositionAndTime(IndexedCanvas canvas)
        {
            if (owner.St.Scene is { } scene)
            {
                owner.Pnl.PrintMiscInfo(canvas, scene, InterfaceState.Camping, owner.TraceActive);
            }
        }

        // DKK's rest and Fix play no sound of their own.
        public void PlaySound(ushort command)
        {
        }

        public bool InputPending => false;

        public void ShowRestTime(int highlight) => notices.Add(new RestNotice.Time());

        public bool ConfirmStop() => false;

        public bool RestMenu() => true;

        public void SpellPrepared(RoundCreature creature, bool scribed, byte spell) =>
            notices.Add(new RestNotice.SpellPrepared(creature.Character, scribed, SpellNames.Get(spell)));

        public void PartyHealed(bool anyHealed) => notices.Add(new RestNotice.PartyHealed(anyHealed));

        public void Interrupted()
        {
            interrupted = true;
            notices.Add(new RestNotice.Interrupted());
        }

        public void Announce(RoundCreature creature, string message) =>
            notices.Add(new RestNotice.Creature(creature.Character, message, false));

        public void Redraw() => notices.Add(new RestNotice.Redraw());

        // magic.pas:1845 SpellRemoveCurse on the member: its messages join the notices through the engine's message service.
        public void RemoveCurse(RoundCreature creature)
        {
            var caster = Work;
            caster.Engine.State.SpellTargets.Clear();
            caster.Engine.State.SpellTargets.Add(creature);
            var previous = caster.Engine.Messages;
            caster.Engine.Messages = new NoticeMessages(this);
            caster.Caster.SpellRemoveCurse();
            caster.Engine.Messages = previous;
        }

        private IReadOnlyList<RestNotice> Take()
        {
            var made = notices;
            notices = [];
            return made;
        }

        // charhlp.pas:PrintNameStringAnim outside a fight is PrintCreatureMessage(creature, text, 10, True) (charhlp.pas:1306).
        private sealed class NoticeMessages(RestHost host) : ICombatMessages
        {
            public void CreatureMessage(RoundCreature creature, string message, bool pause) => host.Announce(creature, message);

            public void NameAnimation(RoundCreature creature, bool effect, string message) => host.Announce(creature, message);

            public void SpellLine(string message)
            {
            }
        }
    }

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
}
