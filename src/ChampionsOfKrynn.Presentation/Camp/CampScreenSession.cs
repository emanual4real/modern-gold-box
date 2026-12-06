using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Camp;

public sealed class CampScreenSession
{
    private readonly CampCommandService commands;
    private readonly CampRestCommand rest;
    private readonly CampFixCommand fix;
    private readonly CampMemorizeCommand memorize;
    private readonly CampScribeCommand scribe;
    private IReadOnlyList<SpellMenuEntry> spellEntries = [];

    public CampScreenSession(
        CampSession session,
        IRandom random,
        ICampCopyProtectionChallenge? challenge = null)
    {
        Session = session ??
            throw new ArgumentNullException(nameof(session));
        ArgumentNullException.ThrowIfNull(random);
        commands = new(
            challenge ?? new RejectingCampChallenge());
        var restService = new ImmediateCampRestService();
        rest = new(
            new CampSpellPreparation(KnownSpellDefinitions.All),
            restService);
        fix = new(random, restService);
        memorize = new(KnownSpellDefinitions.All);
        scribe = new(KnownSpellDefinitions.All);
        if (!Session.IsActive)
        {
            Session.Enter();
        }
    }

    public CampSession Session { get; }

    public CampScreenMode Mode { get; private set; }

    public int Selection { get; private set; }

    public bool ExitRequested => !Session.IsActive;

    public string Status { get; private set; } =
        "The party makes camp.";

    public IReadOnlyList<string> Options =>
        Mode switch
        {
            CampScreenMode.Commands =>
            [
                "View",
                "Cast",
                "Memorize",
                "Scribe",
                "Rest",
                "Fix",
                "Alter",
                "Save",
                "Exit",
            ],
            CampScreenMode.Alter =>
            [
                "Move Up",
                "Move Down",
                "Drop Current",
                "Return",
            ],
            CampScreenMode.Memorize or
                CampScreenMode.Scribe =>
                spellEntries.Select(SpellLabel).ToArray(),
            _ => [],
        };

    public void MoveSelection(int amount)
    {
        if (Options.Count == 0)
        {
            return;
        }
        Selection =
            (Selection + amount % Options.Count + Options.Count) %
            Options.Count;
    }

    public void Activate()
    {
        if (Mode == CampScreenMode.Commands)
        {
            ActivateCommand((CampCommand)Selection);
            return;
        }
        if (Mode == CampScreenMode.Alter)
        {
            ActivateAlter();
            return;
        }
        if (Mode == CampScreenMode.Memorize)
        {
            ActivateMemorize();
            return;
        }
        if (Mode == CampScreenMode.Scribe)
        {
            ActivateScribe();
        }
    }

    public void Cancel()
    {
        if (Mode != CampScreenMode.Commands)
        {
            Mode = CampScreenMode.Commands;
            Selection = 0;
            Status = "Returned to camp.";
            return;
        }
        commands.Execute(Session, CampCommand.Exit);
    }

    public void SelectPrevious()
    {
        if (Mode == CampScreenMode.View)
        {
            Session.Party.SelectPrevious();
            Status = $"Viewing {Session.Party.Current?.Identity.Name}.";
        }
    }

    public void SelectNext()
    {
        if (Mode == CampScreenMode.View)
        {
            Session.Party.SelectNext();
            Status = $"Viewing {Session.Party.Current?.Identity.Name}.";
        }
    }

    private void ActivateCommand(CampCommand command)
    {
        var result = commands.Execute(Session, command);
        if (result.Request is null)
        {
            Status = result.Message ?? "Camp command failed.";
            return;
        }

        switch (result.Request.Command)
        {
            case CampCommand.View:
                Mode = CampScreenMode.View;
                Status =
                    $"Viewing {Session.Party.Current?.Identity.Name}.";
                return;
            case CampCommand.Rest:
                var restResult = rest.Execute(Session.Party);
                Session.AdvanceRestTime(restResult.ElapsedMinutes);
                Status =
                    $"Rested {restResult.ElapsedMinutes} minutes.";
                return;
            case CampCommand.Fix:
                var fixResult = fix.Execute(Session.Party);
                Session.AdvanceRestTime(fixResult.ElapsedMinutes);
                Status =
                    $"Fix applied {fixResult.HealingApplied} HP.";
                return;
            case CampCommand.Alter:
                Mode = CampScreenMode.Alter;
                Selection = 0;
                Status = "Alter party.";
                return;
            case CampCommand.Exit:
                Status = "Exited camp.";
                return;
            case CampCommand.Memorize:
                BeginSpell(
                    SpellMenuMode.KnownNotMemorized,
                    SpellActivity.Memorize,
                    CampScreenMode.Memorize);
                return;
            case CampCommand.Scribe:
                BeginSpell(
                    SpellMenuMode.AllScrolls,
                    SpellActivity.Scribe,
                    CampScreenMode.Scribe);
                return;
            case CampCommand.Cast:
            case CampCommand.Save:
                Status =
                    $"{result.Request.Command} is not yet connected in MonoGame.";
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown camp request {result.Request.Command}.");
        }
    }

    private void ActivateAlter()
    {
        switch (Selection)
        {
            case 0:
                Status = commands.MoveUp(Session).Message ??
                    "Move failed.";
                return;
            case 1:
                Status = commands.MoveDown(Session).Message ??
                    "Move failed.";
                return;
            case 2:
                Status = commands.DropCurrent(Session).Message ??
                    "Drop failed.";
                return;
            case 3:
                Mode = CampScreenMode.Commands;
                Selection = 0;
                Status = "Returned to camp.";
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown alter selection {Selection}.");
        }
    }

    private void BeginSpell(
        SpellMenuMode menu,
        SpellActivity activity,
        CampScreenMode mode)
    {
        var character = Session.Party.Current;
        if (character is null)
        {
            Status = "The party has no current character.";
            return;
        }
        var policy = SpellActivityPolicy.Check(
            character,
            activity);
        if (!policy.Allowed)
        {
            Status = $"Cannot {activity.ToString().ToLowerInvariant()}: " +
                policy.FailureReason;
            return;
        }

        spellEntries = new SpellMenuListBuilder()
            .Build(character, menu, false)
            .Entries!
            .Where(entry =>
                entry.Spell.Value > 0 &&
                KnownSpellDefinitions.All.Any(
                    definition => definition.Id == entry.Spell))
            .ToArray();
        if (spellEntries.Count == 0)
        {
            Status = $"No spells are available to {activity.ToString().ToLowerInvariant()}.";
            return;
        }
        Mode = mode;
        Selection = 0;
        Status =
            $"Choose a spell to {activity.ToString().ToLowerInvariant()}.";
    }

    private void ActivateMemorize()
    {
        var result = memorize.Execute(
            Session.Party.Current!,
            spellEntries[Selection].Spell);
        Status = result.Succeeded
            ? "Memorization started."
            : result.FailureReason ?? "Memorization failed.";
        ReturnAfterSpell();
    }

    private void ActivateScribe()
    {
        var entry = spellEntries[Selection];
        var result = scribe.Execute(
            Session.Party.Current!,
            entry.Spell,
            entry.SourceItem,
            entry.SourceSlot);
        Status = result.Succeeded
            ? "Scribing started."
            : result.FailureReason ?? "Scribing failed.";
        ReturnAfterSpell();
    }

    private void ReturnAfterSpell()
    {
        Mode = CampScreenMode.Commands;
        Selection = 0;
        spellEntries = [];
    }

    private static string SpellLabel(SpellMenuEntry entry)
    {
        var definition = KnownSpellDefinitions.All[
            entry.Spell.Value - 1];
        var name = string.IsNullOrEmpty(definition.Name)
            ? "Unnamed spell"
            : definition.Name;
        var source = entry.SourceItem is null
            ? string.Empty
            : $" from {entry.SourceItem.Name} " +
              $"slot {entry.SourceSlot!.Value + 1}";
        var pending = entry.Pending ? " *" : string.Empty;
        return $"{name}{source}{pending}";
    }
}
