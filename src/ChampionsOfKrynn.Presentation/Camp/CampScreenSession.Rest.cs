using ModernGoldBox.Core.Camp;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Camp;

public sealed partial class CampScreenSession
{
    private RestHost? restHost;
    private CampScreenMode restReturnMode;
    private int restActionSelection;

    /// <summary>The camp's side of the shared <see cref="RestScreen"/>, up while <see cref="Mode"/> is Resting.</summary>
    public IRestScreenHost RestScreenHost => restHost ??= new RestHost(this);

    /// <summary>True when the rest screen is to run Fix, else the Rest menu.</summary>
    public bool RestIsFix { get; private set; }

    /// <summary>The camp menu's word the Rest menu opens on: the Magic menu's Rest keeps that menu's highlight.</summary>
    public int RestActionSelection => restActionSelection;

    /// <summary>Plays a sound command an effect makes during a rest.</summary>
    public Action<ushort>? RestSound { get; set; }

    /// <summary>With no shared screen to rest on, the rest is given up.</summary>
    public void LeaveRest()
    {
        if (Mode == CampScreenMode.Resting)
        {
            Mode = restReturnMode;
        }
    }

    private void BeginRest()
    {
        restReturnMode = Mode == CampScreenMode.Magic
            ? CampScreenMode.Magic
            : CampScreenMode.Commands;
        restActionSelection = Mode == CampScreenMode.Magic
            ? Selection
            : 0;
        StartRestScreen(fix: false);
    }

    private void BeginFix()
    {
        restReturnMode = CampScreenMode.Commands;
        restActionSelection = Selection;
        StartRestScreen(fix: true);
    }

    private void StartRestScreen(bool fix)
    {
        RestIsFix = fix;
        CampEntryMessageVisible = false;
        Mode = CampScreenMode.Resting;
        Status = string.Empty;
    }

    // CoK's rest and Fix as the shared screen asks for them: CampRestProcess runs the steps and CampFixPlan the Fix stages.
    private sealed class RestHost(CampScreenSession owner) : IRestScreenHost
    {
        private CampRestProcess? process;
        private CampFixPlan? plan;

        private CampSession Camp => owner.Session;

        public ICampRestTime Time => Camp.RestTime;

        public byte TextDelay => (byte)Camp.Options.GameDelay;

        public bool Remaining => process is { Active: true };

        public void BeginPreparationRest()
        {
            plan = null;
            process = CampRestProcess.BeginSpellPreparation(Camp, owner.spellPreparation, owner.random);
        }

        // camp.pas:969-1130 CampFixMenu (shared rules: CampFixRules). The source prints no summary line.
        public bool BeginFix()
        {
            process = null;
            plan = new CampFixPlan(
                Camp.Party,
                owner.random,
                () =>
                {
                    var saved = Camp.RestTime.Snapshot();
                    return () => Camp.RestTime.Restore(saved);
                });
            return plan.Begin(owner.AntiMagicArea);
        }

        public void BeginFixRest()
        {
            Camp.RestTime.SetHoursAndMinutes(plan!.RestMinutes);
            process = new CampRestProcess(Camp, owner.spellPreparation, owner.random, interactive: false, fixRest: true);
        }

        public IReadOnlyList<RestNotice> Step(out bool interrupted)
        {
            var notices = process!.Step().Select(Notice).ToArray();
            interrupted = process.Interrupted;
            return notices;
        }

        public IReadOnlyList<RestNotice> FinishHealingRest()
        {
            plan!.FinishHealingRest();
            return FixNotices();
        }

        public IReadOnlyList<RestNotice> FinishCureRest()
        {
            plan!.FinishCureRest();
            return FixNotices();
        }

        public void End(bool fix, bool interrupted)
        {
            if (!fix)
            {
                process!.CompleteSpellPreparation();
                // camp.pas:429-430: after clearing the rest time, RestForSpellPrep redraws the line whether or not the rest was
                // interrupted.
                owner.PrintPositionAndTime();
            }

            process = null;
            plan = null;
            owner.Mode = owner.restReturnMode;
            owner.Selection = owner.restActionSelection < owner.Options.Count ? owner.restActionSelection : 0;
            owner.TextInput = string.Empty;
            owner.Status = string.Empty;
            if (interrupted)
            {
                owner.RestInterrupted = true;
                Camp.Exit();
            }
        }

        // The party panel is drawn from the session every frame.
        public void DrawParty(IndexedCanvas canvas)
        {
        }

        public void DrawPositionAndTime(IndexedCanvas canvas) => owner.PrintPositionAndTime();

        public void PlaySound(ushort command) => owner.RestSound?.Invoke(command);

        private RestNotice[] FixNotices()
        {
            RestNotice[] notices =
            [
                .. plan!.Messages.Select(message => new RestNotice.Creature(new PartyMemberView(message.Who), message.Text, false)),
                new RestNotice.Redraw(),
            ];
            plan.ClearMessages();
            return notices;
        }

        private RestNotice Notice(CampRestEvent restEvent)
        {
            switch (restEvent.Kind)
            {
                case CampRestEventKind.RestTimeDisplayed:
                    return new RestNotice.Time();
                case CampRestEventKind.PartyHealed:
                    return new RestNotice.PartyHealed(restEvent.PartyChanged);
                case CampRestEventKind.Interrupted:
                    return new RestNotice.Interrupted();
                case CampRestEventKind.SpellCompleted:
                    var completion = restEvent.Completion ??
                        throw new InvalidOperationException("A completed spell requires its details.");
                    return new RestNotice.SpellPrepared(
                        Member(completion.Character)!,
                        completion.Scribed,
                        KnownSpellDefinitions.All[completion.Spell.ChampionsNumber - 1].Name);
                case CampRestEventKind.CreatureMessage:
                    // An effect handler's PrintCreatureMessage (charhlp.pas:973-994) as an effect times out during the rest.
                    var message = restEvent.Message ??
                        throw new InvalidOperationException("A creature message requires its text.");
                    return message.Kind switch
                    {
                        CreatureMessageKind.BottomLine => new RestNotice.BottomLine(message.Text),
                        CreatureMessageKind.Sound => new RestNotice.Sound(message.Sound),
                        _ => new RestNotice.Creature(Member(message.Character), message.Text, true),
                    };
                default:
                    throw new InvalidOperationException($"Rest event {restEvent.Kind} has no notice.");
            }
        }

        private PartyMemberView? Member(CharacterId? id) =>
            Camp.Party.Members.FirstOrDefault(member => member.Identity.Id == id) is { } found ? new PartyMemberView(found) : null;
    }
}
