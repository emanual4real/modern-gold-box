using Krynn.Core.Camp;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Core.Characters;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Input;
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

    // DKK's rest and Fix as the shared screen asks for them: the clock and the party are CampWork's.
    private sealed class RestHost(CampMenu owner) : IRestScreenHost
    {
        private CampFixRules? fix;
        private bool fixRest;

        private CampWork Work => owner.work!;

        public ICampRestTime Time => Work.Time.Rest;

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
            Work.Time.BeginRest();
        }

        public bool BeginFix()
        {
            if (owner.St.Party.Count == 0)
            {
                return false;
            }

            fix = Work.CreateFix();
            return fix.Begin(owner.St.AntiMagic);
        }

        // camp.pas:1265-1280: no spell is memorized or scribed in Fix's rests.
        public void BeginFixRest()
        {
            fixRest = true;
            Work.Time.CampRestActive = true;
            Work.Time.BeginRest();
        }

        public IReadOnlyList<RestNotice> Step(out bool stopped)
        {
            var notices = new List<RestNotice>();
            stopped = Work.Time.RestStep(!fixRest, notices);
            return notices;
        }

        public IReadOnlyList<RestNotice> FinishHealingRest()
        {
            Work.Time.CampRestActive = false;
            return fix!.FinishHealingRest();
        }

        public IReadOnlyList<RestNotice> FinishCureRest()
        {
            Work.Time.CampRestActive = false;
            return fix!.FinishCureRest();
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
    }
}
