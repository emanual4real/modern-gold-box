using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed class StartupMenuSession
{
    private static readonly StartupMenuOption[] EmptyPartyOptions =
    [
        new("Create New Character", StartupMenuAction.CreateCharacter),
        new("Add Character to Party", StartupMenuAction.AddCharacter),
        new("Load Saved Game", StartupMenuAction.LoadSavedGame),
        new(
            "Initialize Mouse/Joystick",
            StartupMenuAction.InitializeInput),
        new("Exit to DOS", StartupMenuAction.Exit),
    ];

    private static readonly StartupMenuOption[] PartyOptions =
    [
        new("Create New Character", StartupMenuAction.CreateCharacter),
        new("Drop Character", StartupMenuAction.DropCharacter),
        new("Modify Character", StartupMenuAction.ModifyCharacter),
        new("View Character", StartupMenuAction.ViewCharacter),
        new("Add Character to Party", StartupMenuAction.AddCharacter),
        new(
            "Remove Character from Party",
            StartupMenuAction.RemoveCharacter),
        new("Save Current Game", StartupMenuAction.SaveCurrentGame),
        new("Begin Adventuring", StartupMenuAction.BeginAdventuring),
        new("Exit to DOS", StartupMenuAction.Exit),
    ];

    private static readonly StartupMenuOption[] TrainingPartyOptions =
    [
        new("Create New Character", StartupMenuAction.CreateCharacter),
        new("Drop Character", StartupMenuAction.DropCharacter),
        new("Modify Character", StartupMenuAction.ModifyCharacter),
        new("Train Character", StartupMenuAction.TrainCharacter),
        new("Knight Change Classes", StartupMenuAction.ChangeKnightClass),
        new("View Character", StartupMenuAction.ViewCharacter),
        new("Add Character to Party", StartupMenuAction.AddCharacter),
        new(
            "Remove Character from Party",
            StartupMenuAction.RemoveCharacter),
        new("Save Current Game", StartupMenuAction.SaveCurrentGame),
        new("Begin Adventuring", StartupMenuAction.BeginAdventuring),
        new("Exit to DOS", StartupMenuAction.Exit),
    ];

    private readonly IRandom random;

    public StartupMenuSession(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public GameLoopSession GameLoop { get; } =
        new(GameLoopPhase.MainMenu);

    public Party Party { get; } = new();

    public int Selection { get; private set; }

    public string Status { get; private set; } =
        "F1 CHARGEN  F2 MENU  ESC EXIT";

    public CharacterCreationSession? CharacterCreation { get; private set; }

    public bool ConfirmingExit { get; private set; }

    public bool ExitRequested =>
        GameLoop.Phase == GameLoopPhase.Ended;

    public IReadOnlyList<StartupMenuOption> Options =>
        Party.Members.Count == 0
            ? EmptyPartyOptions
            : GameLoop.TrainingMask > 0
                ? TrainingPartyOptions
                : PartyOptions;

    public void MoveSelection(int amount)
    {
        Selection =
            (Selection + amount % Options.Count + Options.Count) %
            Options.Count;
        Status = string.Empty;
    }

    public void Activate()
    {
        var option = Options[Selection];
        if (option.Action == StartupMenuAction.CreateCharacter)
        {
            BeginCharacterCreation();
            return;
        }

        if (option.Action == StartupMenuAction.Exit)
        {
            if (Party.Members.Count == 0)
            {
                GameLoop.Quit();
            }
            else
            {
                ConfirmingExit = true;
                Status = "Exit without saving? (Y/N)";
            }
            return;
        }

        Status = $"{option.Label} is not yet available.";
    }

    public void BeginCharacterCreation()
    {
        if (CharacterCreation is not null)
        {
            return;
        }

        GameLoop.BeginCharacterCreation();
        var id = 1;
        while (Party.Members.Any(
                   member => member.Identity.Id.Value == id))
        {
            id = checked(id + 1);
        }

        CharacterCreation = new(new(id), random);
        Status = "Character creation started.";
    }

    public bool SubmitCharacterCreation()
    {
        if (CharacterCreation is null)
        {
            return false;
        }

        var submittedStep = CharacterCreation.Step;
        if (!CharacterCreation.Submit())
        {
            return false;
        }

        if (submittedStep != CharacterCreationStep.Confirm ||
            CharacterCreation.Candidate is not { } character)
        {
            return true;
        }

        var failure = Party.Members.Count >= Party.MaximumMembers
            ? PartyAdditionFailure.PartyLimit
            : PartyAdditionPolicy.Check(Party, character);
        if (failure != PartyAdditionFailure.None)
        {
            CharacterCreation = null;
            GameLoop.ReturnToMainMenu();
            Status = $"Character could not join the party: {failure}.";
            return false;
        }

        Party.Add(character);
        Party.Select(character.Identity.Id);
        CharacterCreation = null;
        GameLoop.ReturnToMainMenu();
        Selection = 0;
        Status = $"{character.Identity.Name} joined the party.";
        return true;
    }

    public void ActivateExit()
    {
        if (ConfirmingExit ||
            CharacterCreation is not null ||
            ExitRequested)
        {
            return;
        }

        if (Party.Members.Count == 0)
        {
            GameLoop.Quit();
        }
        else
        {
            ConfirmingExit = true;
            Status = "Exit without saving? (Y/N)";
        }
    }

    public void CancelCharacterCreation()
    {
        if (CharacterCreation is null)
        {
            return;
        }

        CharacterCreation = null;
        GameLoop.ReturnToMainMenu();
        Status = "Character creation canceled.";
    }

    public void ConfirmExit()
    {
        if (!ConfirmingExit)
        {
            return;
        }

        ConfirmingExit = false;
        GameLoop.Quit();
    }

    public void CancelExit()
    {
        ConfirmingExit = false;
        Status = "Exit canceled.";
    }
}
