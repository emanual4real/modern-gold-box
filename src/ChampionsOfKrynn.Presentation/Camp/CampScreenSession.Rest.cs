using Krynn.Core.Camp;
using ModernGoldBox.Core.Camp;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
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

    // CoK's rest and Fix as the shared screen asks for them: CampRestProcess runs the steps and CampFixRules the Fix stages.
    private sealed class RestHost(CampScreenSession owner) : IRestScreenHost
    {
        private CampRestProcess? process;
        private CampFixRules? fixRules;

        private CampSession Camp => owner.Session;

        public ICampRestTime Time => Camp.RestTime;

        public byte TextDelay => (byte)Camp.Options.GameDelay;

        public bool Remaining => process is { Active: true };

        public void BeginPreparationRest()
        {
            fixRules = null;
            process = CampRestProcess.BeginSpellPreparation(Camp, owner.spellPreparation, owner.random);
        }

        // camp.pas:969-1130 CampFixMenu (shared rules: CampFixRules). The source prints no summary line.
        public bool BeginFix()
        {
            process = null;
            fixRules = CampFixMember.CreateRules(Camp.Party, Camp.RestTime, owner.random);
            return fixRules.Begin(owner.AntiMagicArea);
        }

        public void BeginFixRest()
        {
            process = new CampRestProcess(Camp, owner.spellPreparation, owner.random, interactive: false, fixRest: true);
        }

        public IReadOnlyList<RestNotice> Step(out bool interrupted)
        {
            var notices = process!.Step();
            interrupted = process.Interrupted;
            return notices;
        }

        public IReadOnlyList<RestNotice> FinishHealingRest() => fixRules!.FinishHealingRest();

        public IReadOnlyList<RestNotice> FinishCureRest() => fixRules!.FinishCureRest();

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
            fixRules = null;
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
    }
}
