using Krynn.Core.Characters;
using Krynn.Core.Knights;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;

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
    private readonly StartupMenuServices? services;
    private readonly BaseItemCatalog? baseItems;
    private readonly CharacterTrainingService training = new();
    private readonly LevelUpSpellService levelUpSpells = new();
    private readonly KnightPromotionService promotion =
        new(new CharacterDerivedStatCalculator());
    private StartupMenuAction pendingAction;
    private Character? selectedCharacter;
    private CharacterModificationService? modification;
    private CharacterModificationSnapshot? modificationSnapshot;
    private CharacterTrainingResult? preparedTraining;
    private IReadOnlyList<string> savedCharacters = [];
    private IReadOnlyList<string> savedCharacterLabels = [];
    private readonly HashSet<string> addedSavedCharacters = [];
    private IReadOnlyList<char> partySaves = [];
    private string originalCharacterName = string.Empty;
    private char pendingPartySlot;
    private int dropConfirmation;
    private int exitConfirmation;
    private KnightPromotionEligibility knightPromotionEligibility;
    private int partyPickMenuSelection;
    public int PartyPickActionSelection { get; private set; }
    public IReadOnlyList<string> TrainingLines { get; private set; } = [];
    public int SavedCharacterActionSelection { get; private set; }
    public int ModificationActionSelection { get; private set; }
    public int ModificationCursor { get; private set; }
    public int PartyPickMenuSelection => partyPickMenuSelection;
    public string MainMenuConfirmationPrompt => Mode switch
    {
        StartupMenuMode.ConfirmDrop => dropConfirmation == 0
            ? $"Drop {selectedCharacter?.Identity.Name} forever? "
            : "Are you sure? ",
        StartupMenuMode.ConfirmExit => exitConfirmation == 0
            ? "Quit to DOS "
            : "Game NOT saved.  Quit anyway? ",
        StartupMenuMode.ConfirmCharacterSaveOverwrite =>
            $"Overwrite " +
            $"{CharacterCreationSession.SaveFileStem(selectedCharacter?.Identity.Name ?? string.Empty)}? ",
        _ => string.Empty,
    };

    public StartupMenuSession(
        IRandom random,
        StartupMenuServices? services = null,
        BaseItemCatalog? baseItems = null)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        this.services = services;
        this.baseItems = baseItems;
        Party = new();
        Camp = new(Party);
    }

    public GameLoopSession GameLoop { get; } =
        new(GameLoopPhase.MainMenu);

    public Party Party { get; private set; }

    public CampSession Camp { get; private set; }

    public (int First, int Second, int Third) TopJunctions =>
        Camp.WorldState?.TopJunctions ?? (2, 2, 2);

    public StartupMenuMode Mode { get; private set; }

    public int Selection { get; private set; }

    /// <summary>
    /// The Loading/Saving notice and the read or write waiting behind it
    /// (saveload.pas, lines 656-657 and 791-792). The host draws one frame
    /// with the notice, then calls <see cref="RunPendingWork"/>.
    /// </summary>
    public PleaseWaitStep PleaseWait { get; } = new();

    /// <summary>
    /// Runs the load or save waiting behind <see cref="PleaseWait"/>.
    /// Returns false when none was waiting.
    /// </summary>
    public bool RunPendingWork() => PleaseWait.RunPending();

    public string Status { get; private set; } =
        "UP/DOWN SELECT  ENTER ACTIVATE";

    public string TextInput { get; private set; } = string.Empty;

    public CharacterCreationSession? CharacterCreation { get; private set; }

    public Character? SelectedCharacter => selectedCharacter;

    public CharacterViewSession? CharacterView { get; private set; }

    /// <summary>
    /// The spell menu of chargen.pas:1811-1816 while training asks for a
    /// new spell (<see cref="StartupMenuMode.ChooseLevelUpSpell"/>).
    /// </summary>
    public LevelUpSpellMenuSession? LevelUpSpellMenu { get; private set; }

    public bool ExitRequested =>
        GameLoop.Phase == GameLoopPhase.Ended;

    public bool IsDemo { get; private set; }

    public void LoadSession(CampSession loaded)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        if (GameLoop.Phase != GameLoopPhase.MainMenu ||
            Party.Members.Count != 0)
        {
            throw new InvalidOperationException(
                "A restored session can only be loaded into an empty main menu.");
        }
        Camp = loaded;
        Party = loaded.Party;
        ReturnToMainMenu(
            "Loaded party save.");
        GameLoop.TrainingMask = 0;
    }

    public void BeginLoadedAdventure()
    {
        if (Mode != StartupMenuMode.MainMenu ||
            GameLoop.Phase != GameLoopPhase.MainMenu ||
            Party.Members.Count == 0)
        {
            throw new InvalidOperationException(
                "A loaded party is required at the main menu.");
        }
        GameLoop.BeginAdventuring();
        Mode = StartupMenuMode.Adventure;
    }

    public IReadOnlyList<StartupMenuOption> Options =>
        Party.Members.Count == 0
            ? EmptyPartyOptions
            : GameLoop.TrainingMask > 0
                ? TrainingPartyOptions
                : PartyOptions;

    public IReadOnlyList<string> DialogOptions =>
        Mode switch
        {
            StartupMenuMode.ChoosePartyMember =>
                Party.Members
                    .Select(member => member.Identity.Name)
                    .ToArray(),
            StartupMenuMode.ChooseSavedCharacter => savedCharacterLabels
                .Select((label, index) =>
                    IsSavedCharacterAdded(index)
                        ? $"* {label}"
                        : label)
                .ToArray(),
            StartupMenuMode.ChoosePartySave => partySaves
                .Select(slot => $"Slot {slot}")
                .ToArray(),
            StartupMenuMode.ChoosePartySaveSlot =>
                Enumerable.Range('A', 10)
                    .Select(value => ((char)value).ToString())
                    .ToArray(),
            StartupMenuMode.ModifyCharacter =>
                Enum.GetValues<Ability>()
                    .Select(AbilityLabel)
                    .Concat(
                    [
                        $"Maximum hit points: " +
                        selectedCharacter!.MaximumHitPoints,
                        $"Name: {selectedCharacter.Identity.Name}",
                        "Keep",
                        "Cancel",
                    ])
                    .ToArray(),
            StartupMenuMode.ConfirmDrop or
                StartupMenuMode.ConfirmCharacterSaveOverwrite or
                StartupMenuMode.ConfirmPartySaveOverwrite or
                    StartupMenuMode.ConfirmTraining or
                StartupMenuMode.ConfirmExit => ["Yes", "No"],
                StartupMenuMode.ConfirmKnightPromotion =>
                    knightPromotionEligibility ==
                        KnightPromotionEligibility.Qualified
                        ? ["Change", "Exit"]
                        : ["Exit"],
            _ => [],
        };

    public string DialogTitle =>
        Mode switch
        {
            StartupMenuMode.ChoosePartyMember => $"{ActionVerb(pendingAction)} which character?",
            StartupMenuMode.ChooseSavedCharacter => "Choose Saved Character",
            StartupMenuMode.ChoosePartySave => "Load Party Save",
            StartupMenuMode.ChoosePartySaveSlot => "Save Current Game",
            StartupMenuMode.ViewCharacter => "View Character",
            StartupMenuMode.ModifyCharacter => $"Modify {selectedCharacter?.Identity.Name}",
            StartupMenuMode.EnterModifiedName => "Enter New Character Name",
            StartupMenuMode.ConfirmDrop => dropConfirmation == 0
                ? $"Drop {selectedCharacter?.Identity.Name} forever?"
                : "Are you sure?",
            StartupMenuMode.ConfirmCharacterSaveOverwrite =>
                $"Overwrite {CharacterCreationSession.SaveFileStem(selectedCharacter?.Identity.Name ?? string.Empty)}?",
            StartupMenuMode.EnterCharacterSaveName => "Enter New Save Name",
            StartupMenuMode.ConfirmPartySaveOverwrite =>
                $"Overwrite party save {pendingPartySlot}?",
            StartupMenuMode.ConfirmTraining =>
                $"Train {selectedCharacter?.Identity.Name}?",
            StartupMenuMode.ChooseLevelUpSpell =>
                LevelUpSpellMenuSession.Title,
            StartupMenuMode.ConfirmKnightPromotion =>
                KnightPromotionQuestion(),
            StartupMenuMode.ConfirmExit => "Exit to DOS?",
            StartupMenuMode.Adventure => "Exploration",
            _ => "Startup",
        };

    /// <summary>
    /// Left and Right in the spell menu's bottom row (menucore.pas:253-264).
    /// </summary>
    public void MoveLevelUpSpellCommand(int amount) =>
        HandleLevelUpSpellKey(
            amount > 0 ? MenuKey.Right : MenuKey.Left);

    public void MoveSelection(int amount)
    {
        if (CharacterCreation is not null)
        {
            CharacterCreation.MoveSelection(amount);
            return;
        }
        if (Mode == StartupMenuMode.ModifyCharacter)
        {
            Selection = SelectionCursor.Move(
                Selection,
                amount,
                8);
            Status = string.Empty;
            return;
        }
        if (Mode == StartupMenuMode.ViewCharacter &&
            CharacterView is not null)
        {
            CharacterView.MoveSelection(amount);
            return;
        }
        if (Mode == StartupMenuMode.ChooseLevelUpSpell)
        {
            for (var step = 0; step < Math.Abs(amount); step++)
            {
                HandleLevelUpSpellKey(
                    amount > 0 ? MenuKey.Down : MenuKey.Up);
            }
            return;
        }
        if (Mode == StartupMenuMode.ChoosePartyMember)
        {
            if (Party.Members.Count == 0)
            {
                return;
            }
            Selection = SelectionCursor.Move(
                Selection,
                amount,
                Party.Members.Count);
            Party.TrySelectIndex(Selection);
            return;
        }

        var options = ActiveOptions();
        if (options.Count == 0)
        {
            return;
        }

        Selection = SelectionCursor.Move(
            Selection,
            amount,
            options.Count);
        Status = string.Empty;
    }

    public void Activate()
    {
        if (CharacterCreation is not null)
        {
            SubmitCharacterCreation();
            return;
        }

        switch (Mode)
        {
            case StartupMenuMode.MainMenu:
                ActivateMainMenu();
                return;
            case StartupMenuMode.ChoosePartyMember:
                if (PartyPickActionSelection == 0)
                {
                    SelectPartyMember();
                }
                else
                {
                    ReturnToMainMenu();
                }
                return;
            case StartupMenuMode.ChooseSavedCharacter:
                if (SavedCharacterActionSelection == 0)
                {
                    AddSavedCharacter();
                }
                else
                {
                    ReturnToMainMenu();
                }
                return;
            case StartupMenuMode.ChoosePartySave:
                LoadPartySave();
                return;
            case StartupMenuMode.ChoosePartySaveSlot:
                pendingPartySlot = (char)('A' + Selection);
                SaveParty(overwrite: false);
                return;
            case StartupMenuMode.ModifyCharacter:
                ActivateModification();
                return;
            case StartupMenuMode.EnterModifiedName or
                StartupMenuMode.EnterCharacterSaveName:
                SubmitText();
                return;
            case StartupMenuMode.ConfirmDrop:
                ConfirmDrop();
                return;
            case StartupMenuMode.ConfirmCharacterSaveOverwrite:
                if (Selection == 0)
                {
                    RemoveCharacter(overwrite: true);
                }
                else
                {
                    BeginCharacterSaveRename();
                }
                return;
            case StartupMenuMode.ConfirmPartySaveOverwrite:
                if (Selection == 0)
                {
                    SaveParty(overwrite: true);
                }
                else
                {
                    ReturnToMainMenu("Save canceled.");
                }
                return;
            case StartupMenuMode.ConfirmTraining:
                if (Selection == 0)
                {
                    CompleteTraining();
                }
                else
                {
                    ReturnToMainMenu("Training canceled.");
                }
                return;
            case StartupMenuMode.ChooseLevelUpSpell:
                HandleLevelUpSpellKey(MenuKey.Enter);
                return;
            case StartupMenuMode.ConfirmKnightPromotion:
                if (knightPromotionEligibility ==
                        KnightPromotionEligibility.Qualified &&
                    Selection == 0)
                {
                    var character = selectedCharacter!;
                    promotion.Advance(character);
                    ReturnToMainMenu(
                        $"{character.Identity.Name} changed orders.");
                }
                else
                {
                    ReturnToMainMenu("Promotion canceled.");
                }
                return;
            case StartupMenuMode.ConfirmExit:
                ConfirmExit();
                return;
            case StartupMenuMode.ViewCharacter or
                StartupMenuMode.Adventure:
                if (Mode == StartupMenuMode.Adventure)
                {
                    GameLoop.Quit();
                }
                else if (CharacterView is not null)
                {
                    HandleViewResult(CharacterView.Activate());
                }
                else
                {
                    ReturnToMainMenu();
                }
                return;
            default:
                throw new InvalidOperationException(
                    $"Cannot activate {Mode}.");
        }
    }

    public void Cancel()
    {
        if (CharacterCreation is not null)
        {
            CharacterCreation.Cancel();
            if (CharacterCreation.DiscardRequested)
            {
                CancelCharacterCreation();
            }
            return;
        }
        if (Mode == StartupMenuMode.ViewCharacter &&
            CharacterView is not null)
        {
            if (CharacterView.Cancel())
            {
                ReturnToMainMenu();
            }
            return;
        }

        if (Mode == StartupMenuMode.ChooseLevelUpSpell)
        {
            // chargen.pas:1813-1814 asks again when the menu ends empty.
            HandleLevelUpSpellKey(MenuKey.Escape);
            return;
        }

        if (Mode == StartupMenuMode.EnterModifiedName)
        {
            Mode = StartupMenuMode.ModifyCharacter;
            Selection = 0;
            Status = "Name change canceled.";
            return;
        }

        if (Mode == StartupMenuMode.ModifyCharacter &&
            selectedCharacter is not null &&
            modification is not null &&
            modificationSnapshot is not null)
        {
            modification.Cancel(
                selectedCharacter,
                modificationSnapshot);
        }

        if (Mode == StartupMenuMode.EnterCharacterSaveName &&
            selectedCharacter is not null)
        {
            selectedCharacter.Identity.Rename(originalCharacterName);
        }

        if (Mode == StartupMenuMode.MainMenu)
        {
            ActivateExit();
            return;
        }

        if (Mode == StartupMenuMode.Adventure)
        {
            GameLoop.Quit();
            return;
        }

        ReturnToMainMenu(
            Mode is StartupMenuMode.ConfirmDrop
                ? "Drop canceled; character remains in the party."
                : "Action canceled.");
    }

    public void Type(char character)
    {
        if (CharacterCreation is not null)
        {
            CharacterCreation.Type(character);
            if (CharacterCreation.DiscardRequested)
            {
                CancelCharacterCreation();
            }
            else if (CharacterCreation.ReadyToCommit)
            {
                SubmitCharacterCreation();
            }
            return;
        }
        if (Mode == StartupMenuMode.ChooseLevelUpSpell)
        {
            // Text input also reports Enter, Escape and Space; the host
            // sends those as keys (Activate, Cancel).
            if (char.IsLetterOrDigit(character))
            {
                HandleLevelUpSpellKey(MenuKey.Character(character));
            }
            return;
        }
        if (Mode == StartupMenuMode.MainMenu &&
            TrySelectHotkey(character, out var mainIndex))
        {
            Selection = mainIndex;
            ActivateMainMenu();
            return;
        }
        if (Mode == StartupMenuMode.ChoosePartyMember)
        {
            if (char.ToUpperInvariant(character) == 'S')
            {
                PartyPickActionSelection = 0;
                SelectPartyMember();
            }
            else if (char.ToUpperInvariant(character) == 'E')
            {
                ReturnToMainMenu();
            }
            return;
        }
        if (Mode == StartupMenuMode.ChooseSavedCharacter)
        {
            var normalized = char.ToUpperInvariant(character);
            if (normalized == 'A')
            {
                SavedCharacterActionSelection = 0;
                AddSavedCharacter();
            }
            else if (normalized == 'E')
            {
                ReturnToMainMenu();
            }
            return;
        }
        if (Mode == StartupMenuMode.ConfirmKnightPromotion)
        {
            var normalized = char.ToUpperInvariant(character);
            if (normalized == 'C' &&
                knightPromotionEligibility ==
                    KnightPromotionEligibility.Qualified)
            {
                Selection = 0;
                Activate();
            }
            else if (normalized == 'E')
            {
                Selection = DialogOptions.Count - 1;
                Activate();
            }
            return;
        }
        if (Mode is StartupMenuMode.ConfirmDrop or
            StartupMenuMode.ConfirmExit or
            StartupMenuMode.ConfirmCharacterSaveOverwrite or
            StartupMenuMode.ConfirmPartySaveOverwrite or
            StartupMenuMode.ConfirmTraining)
        {
            var normalized = char.ToUpperInvariant(character);
            if (normalized is 'Y' or 'N')
            {
                Selection = normalized == 'Y' ? 0 : 1;
                Activate();
            }
            return;
        }
        if (Mode == StartupMenuMode.ModifyCharacter)
        {
            if (Selection == 6)
            {
                if (TextInput.Length > 0 &&
                    ModificationCursor < TextInput.Length &&
                    character is >= ' ' and <= 'z')
                {
                    TextInput =
                        TextInput[..ModificationCursor] +
                        character +
                        TextInput[(ModificationCursor + 1)..];
                    ModificationCursor++;
                }
                else if (character is >= ' ' and <= 'z' &&
                         TextInput.Length < 15)
                {
                    TextInput += character;
                    ModificationCursor = TextInput.Length;
                }
            }
            else
            {
                switch (char.ToUpperInvariant(character))
                {
                    case 'A':
                        AdjustModification(true);
                        break;
                    case 'S':
                        AdjustModification(false);
                        break;
                    case 'K':
                        KeepModification();
                        break;
                    case 'E':
                        CancelModification();
                        break;
                }
            }
            Status = string.Empty;
            return;
        }
        if ((Mode is StartupMenuMode.ChoosePartySave or
            StartupMenuMode.ChoosePartySaveSlot) &&
            TrySelectSaveSlot(character, out var slotIndex))
        {
            Selection = slotIndex;
            Activate();
            return;
        }
        if (Mode == StartupMenuMode.ViewCharacter &&
            CharacterView is not null)
        {
            HandleViewResult(CharacterView.Type(character));
            return;
        }
        if (Mode is StartupMenuMode.EnterModifiedName)
        {
            if (TextInput.Length < 15 &&
                character is >= ' ' and <= 'z')
            {
                TextInput += character;
                Status = string.Empty;
            }
            return;
        }

        if (Mode is StartupMenuMode.EnterCharacterSaveName)
        {
            if (TextInput.Length < 8 &&
                (char.IsAsciiLetterOrDigit(character) ||
                 character is '-' or '_'))
            {
                TextInput += character;
                Status = string.Empty;
            }
        }
    }

    public void Backspace()
    {
        if (CharacterCreation is not null)
        {
            CharacterCreation.Backspace();
            return;
        }
        if (Mode == StartupMenuMode.ModifyCharacter &&
            Selection == 6 &&
            ModificationCursor > 0)
        {
            TextInput = TextInput.Remove(
                ModificationCursor - 1,
                1);
            ModificationCursor--;
            return;
        }
        if (Mode == StartupMenuMode.ViewCharacter &&
            CharacterView is not null)
        {
            CharacterView.Backspace();
            return;
        }

        if (Mode is StartupMenuMode.EnterModifiedName or
                StartupMenuMode.EnterCharacterSaveName &&
            TextInput.Length > 0)
        {
            TextInput = TextInput[..^1];
            Status = string.Empty;
        }
    }

    public void AdjustModification(bool increase)
    {
        if (Mode != StartupMenuMode.ModifyCharacter ||
            selectedCharacter is null ||
            modification is null)
        {
            return;
        }

        if (Selection == 6)
        {
            if (increase)
            {
                ModificationCursor =
                    TextInput.Length == 0 ||
                    ModificationCursor >= TextInput.Length - 1
                        ? 0
                        : ModificationCursor + 1;
            }
            else
            {
                ModificationCursor =
                    TextInput.Length == 0
                        ? 0
                        : ModificationCursor == 0
                            ? TextInput.Length - 1
                            : ModificationCursor - 1;
            }
        }
        else if (Selection < 6)
        {
            modification.AdjustAbility(
                selectedCharacter,
                (Ability)Selection,
                increase);
        }
        else if (Selection == 7)
        {
            modification.SetMaximumHitPoints(
                selectedCharacter,
                selectedCharacter.MaximumHitPoints +
                (increase ? 1 : -1));
        }
        Status = string.Empty;
    }

    public void BeginCharacterCreation()
    {
        if (CharacterCreation is not null)
        {
            return;
        }

        GameLoop.BeginCharacterCreation();
        CharacterCreation = new(NextCharacterId(), random);
        Mode = StartupMenuMode.CharacterCreation;
        Status = "Character creation started.";
    }

    public void BeginDemo()
    {
        if (Party.Members.Count != 0 ||
            CharacterCreation is not null)
        {
            throw new InvalidOperationException(
                "Demo can only start from an empty main menu.");
        }

        IsDemo = true;
        // fixmain.pas:107: the demo runs at game speed 9, the slowest
        // (gameinit.pas:158, 269 sets 4 again when the demo ends). The
        // speed paces the typed text and every pause in the script.
        Camp.Options.SetGameDelay(9);
        Camp.GetOrCreateKrynnWorld().SetGameDelay(9);
        Mode = StartupMenuMode.Adventure;
        GameLoop.BeginAdventuring();
        Selection = 0;
        Status = "Playing demo.";
    }

    public void ReturnFromDemo(
        string? status = null)
    {
        Party = new();
        Camp = new(Party);
        IsDemo = false;
        if (GameLoop.Phase != GameLoopPhase.MainMenu)
        {
            GameLoop.ReturnToMainMenu();
        }
        GameLoop.TrainingMask = 0;
        ReturnToMainMenu(status);
    }

    public void CompletePostCombat(CombatOutcome outcome)
    {
        // PORT DEFECT: eclvm.pas:GameLoop, lines 2082-2087: the demo's script
        // goes on after its lost battle and the demo ends only when the
        // script does; the loop never reaches the main menu. The port's
        // game loop sends a defeat to the main menu, so the demo's defeat
        // is passed on as a draw to keep it in exploration.
        var transition = GameLoop.CompletePostCombat(
            IsDemo && outcome == CombatOutcome.PlayerDefeat
                ? CombatOutcome.Draw
                : outcome);
        if (transition.Current != GameLoopPhase.MainMenu || IsDemo)
        {
            return;
        }

        ResetDefeatedParty();
    }

    public void ReturnAfterPartyDefeat()
    {
        if (GameLoop.Phase != GameLoopPhase.Exploration || IsDemo)
        {
            throw new InvalidOperationException(
                "A non-demo exploration session is required.");
        }
        GameLoop.ReturnToMainMenu();
        ResetDefeatedParty();
    }

    public void ReturnFromActiveAdventure(ushort trainingMask)
    {
        if (GameLoop.Phase != GameLoopPhase.Exploration || IsDemo)
        {
            throw new InvalidOperationException(
                "A non-demo exploration session is required.");
        }
        GameLoop.ReturnToMainMenu();
        GameLoop.TrainingMask = trainingMask;
        ReturnToMainMenu();
    }

    private void ResetDefeatedParty()
    {
        Party.RemoveWhere(_ => true);
        Party = new();
        Camp = new(Party);
        GameLoop.TrainingMask = 0;
        ReturnToMainMenu("The party has been defeated.");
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
        if (CharacterCreation.DiscardRequested)
        {
            CancelCharacterCreation();
            return true;
        }

        if (submittedStep is not CharacterCreationStep.Save and not
                CharacterCreationStep.SaveConflict ||
            CharacterCreation.Candidate is not { } character)
        {
            return true;
        }

        var stem = CharacterCreationSession.SaveFileStem(
            character.Identity.Name);
        if (services is not null)
        {
            try
            {
                services.SaveCharacter(
                    character,
                    stem,
                    CharacterCreation.OverwriteRequested);
            }
            catch (CharacterSaveConflictException)
            {
                CharacterCreation.ShowSaveConflict();
                return false;
            }
            catch (Exception exception) when (
                IsSaveException(exception))
            {
                CharacterCreation = null;
                Mode = StartupMenuMode.MainMenu;
                GameLoop.ReturnToMainMenu();
                Status = $"Save failed: {exception.Message}";
                return false;
            }
        }

        CharacterCreation = null;
        Mode = StartupMenuMode.MainMenu;
        GameLoop.ReturnToMainMenu();
        Selection = 0;
        Status = string.Empty;
        return true;
    }

    public void CancelCharacterCreation()
    {
        if (CharacterCreation is null)
        {
            return;
        }

        CharacterCreation = null;
        Mode = StartupMenuMode.MainMenu;
        GameLoop.ReturnToMainMenu();
        Status = "Character creation canceled.";
    }

    public void ActivateExit()
    {
        if (Mode != StartupMenuMode.MainMenu ||
            CharacterCreation is not null ||
            ExitRequested)
        {
            return;
        }

        partyPickMenuSelection = Selection;
        exitConfirmation = 0;
        Mode = StartupMenuMode.ConfirmExit;
        Selection = 1;
        Status = string.Empty;
    }

    private void ActivateMainMenu()
    {
        var action = Options[Selection].Action;
        pendingAction = action;
        if (action is not StartupMenuAction.Exit and not
            StartupMenuAction.SaveCurrentGame)
        {
            Camp.RecentlySaved = false;
        }
        switch (action)
        {
            case StartupMenuAction.CreateCharacter:
                BeginCharacterCreation();
                return;
            case StartupMenuAction.AddCharacter:
                if (!RequireServices())
                {
                    return;
                }
                DiscoverCharacters();
                return;
            case StartupMenuAction.LoadSavedGame:
                if (!RequireServices())
                {
                    return;
                }
                DiscoverPartySaves();
                return;
            case StartupMenuAction.InitializeInput:
                Status = "Keyboard and mouse initialized.";
                return;
            case StartupMenuAction.DropCharacter or
                StartupMenuAction.ModifyCharacter or
                StartupMenuAction.ViewCharacter or
                StartupMenuAction.RemoveCharacter or
                StartupMenuAction.TrainCharacter or
                StartupMenuAction.ChangeKnightClass:
                BeginPartyMemberChoice();
                return;
            case StartupMenuAction.SaveCurrentGame:
                Mode = StartupMenuMode.ChoosePartySaveSlot;
                Selection = 0;
                Status = string.Empty;
                return;
            case StartupMenuAction.BeginAdventuring:
                // chargen.pas:220: ClearBottomLine as the main menu ends;
                // the map menu's draw clears row 24 (BottomLine.Clear in
                // MonoGameExploration).
                GameLoop.BeginAdventuring();
                Mode = StartupMenuMode.Adventure;
                Status = "Exploration renderer is the next adapter slice.";
                return;
            case StartupMenuAction.Exit:
                ActivateExit();
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown main menu action {action}.");
        }
    }

    private void BeginPartyMemberChoice()
    {
        if (Party.Members.Count == 0)
        {
            Status = "The party is empty.";
            return;
        }

        partyPickMenuSelection = Selection;
        Mode = StartupMenuMode.ChoosePartyMember;
        Selection = Party.Current is null
            ? 0
            : Party.Members
                .Select((member, index) => (member, index))
                .First(pair =>
                    ReferenceEquals(pair.member, Party.Current))
                .index;
        PartyPickActionSelection = 0;
        Status = string.Empty;
    }

    public void MovePartyPickAction(int amount)
    {
        if (Mode != StartupMenuMode.ChoosePartyMember)
        {
            return;
        }
        PartyPickActionSelection = SelectionCursor.Move(
            PartyPickActionSelection,
            amount,
            2);
    }

    private void SelectPartyMember()
    {
        selectedCharacter = Party.Members[Selection];
        Party.Select(selectedCharacter.Identity.Id);
        switch (pendingAction)
        {
            case StartupMenuAction.ViewCharacter:
                Mode = StartupMenuMode.ViewCharacter;
                CharacterView = new(
                    Party,
                    selectedCharacter,
                    baseItems,
                    random: random);
                return;
            case StartupMenuAction.DropCharacter:
                Mode = StartupMenuMode.ConfirmDrop;
                dropConfirmation = 0;
                Selection = 1;
                return;
            case StartupMenuAction.RemoveCharacter:
                originalCharacterName = selectedCharacter.Identity.Name;
                RemoveCharacter(overwrite: false);
                return;
            case StartupMenuAction.ModifyCharacter:
                BeginModification();
                return;
            case StartupMenuAction.TrainCharacter:
                PrepareTraining();
                return;
            case StartupMenuAction.ChangeKnightClass:
                PreparePromotion();
                return;
            default:
                throw new InvalidOperationException(
                    $"Cannot select a character for {pendingAction}.");
        }
    }

    private void DiscoverCharacters()
    {
        try
        {
            savedCharacters = services!.DiscoverCharacters();
            if (savedCharacters.Count == 0)
            {
                Status = "No saved characters found.";
                return;
            }
            savedCharacterLabels = services.SavedCharacterDisplayName is null
                ? savedCharacters
                : savedCharacters
                    .Select(
                        services.SavedCharacterDisplayName)
                    .ToArray();
            addedSavedCharacters.Clear();
            Mode = StartupMenuMode.ChooseSavedCharacter;
            Selection = 0;
            SavedCharacterActionSelection = 0;
        }
        catch (Exception exception) when (
            IsSaveException(exception))
        {
            Status = $"Could not list saved characters: {exception.Message}";
        }
    }

    /// <summary>
    /// True for a saved character marked with '*': one added in this menu, or one already in the party.
    /// </summary>
    // PORT DEFECT: saveload.pas:LoadCharlist (CoK 155-160, DKK 131-140) leaves a character already in the party out of the list, and
    // chargen.pas:1193-1200 marks only the characters added in this menu. The port follows DKK's port (user request, 2026-12-23, see
    // CampParty.AddCharacterFlow): it lists a character already in the party, marked, so it cannot be added again. The match is by name,
    // the only thing the list knows of a character before it is read; DKK's also compares the creature id.
    private bool IsSavedCharacterAdded(int index) =>
        addedSavedCharacters.Contains(savedCharacters[index]) ||
        Party.Members.Any(member =>
            string.Equals(
                member.Identity.Name,
                savedCharacterLabels[index],
                StringComparison.Ordinal));

    private void AddSavedCharacter()
    {
        var stem = savedCharacters[Selection];
        if (IsSavedCharacterAdded(Selection))
        {
            return;
        }
        // chargen.pas:1193: ClearBottomLine before LoadChar reads the
        // character. The port reads it within one frame and the menu's
        // row 24 is drawn again on the next, so no frame shows the
        // cleared row.
        try
        {
            var failure = services!.AddCharacter(Party, stem);
            if (failure != PartyAdditionFailure.None)
            {
                Status = AdditionFailureMessage(failure);
                return;
            }
            addedSavedCharacters.Add(stem);
            Status = string.Empty;
            if (Party.Members.Count >= Party.MaximumMembers ||
                Party.Members.Count(member =>
                    member.Identity.Npc < 0x80) >= 6)
            {
                ReturnToMainMenu();
            }
        }
        catch (Exception exception) when (
            IsSaveException(exception))
        {
            Status = $"Could not load {stem}: {exception.Message}";
        }
    }

    public void MoveSavedCharacterAction(int amount)
    {
        if (Mode != StartupMenuMode.ChooseSavedCharacter)
        {
            return;
        }

        SavedCharacterActionSelection = SelectionCursor.Move(
            SavedCharacterActionSelection,
            amount,
            2);
    }

    public void MoveModificationAction(int amount)
    {
        if (Mode != StartupMenuMode.ModifyCharacter)
        {
            return;
        }
        ModificationActionSelection = SelectionCursor.Move(
            ModificationActionSelection,
            amount,
            4);
    }

    private string AdditionFailureMessage(
        PartyAdditionFailure failure) =>
        failure switch
        {
            PartyAdditionFailure.PaladinWithEvil =>
                "paladins do not join with evil scum",
            PartyAdditionFailure.RangerLimit =>
                "too many rangers in party",
            PartyAdditionFailure.EvilWithPaladin =>
                $"{Party.Members.First(member =>
                    member.Progression.ClassLevels[3] > 0)
                    .Identity.Name} " +
                "will tolerate no evil!",
            _ => string.Empty,
        };

    private void DiscoverPartySaves()
    {
        try
        {
            partySaves = services!.DiscoverPartySaves();
            if (partySaves.Count == 0)
            {
                Status = "No saved games found.";
                return;
            }
            Mode = StartupMenuMode.ChoosePartySave;
            Selection = 0;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            Status = $"Could not list party saves: {exception.Message}";
        }
    }

    private void LoadPartySave()
    {
        var slot = partySaves[Selection];
        // saveload.pas:LoadGame, lines 656-657: ClearBottomLine and
        // 'Loading...Please Wait' on row 24 while the save is read. Line
        // 710's ClearBottomLine before the main menu returns is the main
        // menu's redraw of row 24.
        PleaseWait.Begin(
            PleaseWaitStep.LoadingText,
            () => ReadPartySave(slot));
    }

    private void ReadPartySave(char slot)
    {
        try
        {
            var loaded = services!.LoadParty(slot);
            if (loaded.Party.Members.Count == 0 ||
                loaded.Party.Current is null)
            {
                throw new InvalidDataException(
                    "The selected save contains no selected party member.");
            }
            Camp = loaded;
            Party = loaded.Party;
            Camp.RecentlySaved = false;
            ReturnToMainMenu($"Loaded party save {slot}.");
        }
        catch (Exception exception) when (
            IsLoadException(exception))
        {
            Status = $"Load failed: {exception.Message}";
        }
    }

    private void SaveParty(bool overwrite)
    {
        if (!RequireServices())
        {
            return;
        }

        // saveload.pas:SaveGame, lines 791-792: ClearBottomLine and
        // 'Saving...Please Wait' on row 24 while the files are written.
        // Line 830's ClearBottomLine at the end is the next menu's redraw
        // of row 24.
        PleaseWait.Begin(
            PleaseWaitStep.SavingText,
            () => WritePartySave(overwrite));
    }

    private void WritePartySave(bool overwrite)
    {
        try
        {
            var path = services!.SaveParty(
                Camp,
                pendingPartySlot,
                overwrite);
            Camp.RecentlySaved = true;
            ReturnToMainMenu();
        }
        catch (PartySaveConflictException)
        {
            if (!overwrite)
            {
                WritePartySave(overwrite: true);
                return;
            }
            Status = $"Save failed: slot {pendingPartySlot} could not be overwritten.";
        }
        catch (Exception exception) when (
            IsSaveException(exception))
        {
            Status = $"Save failed: {exception.Message}";
        }
    }

    private void ConfirmDrop()
    {
        if (Selection != 0)
        {
            ReturnToMainMenu(
                "Drop canceled; character remains in the party.");
            return;
        }

        if (dropConfirmation == 0)
        {
            dropConfirmation++;
            Selection = 1;
            Status = string.Empty;
            return;
        }

        var character = selectedCharacter!;
        var stem = CharacterCreationSession.SaveFileStem(
            character.Identity.Name);
        if (!RequireServices())
        {
            return;
        }
        try
        {
            services!.DeleteCharacter(character, stem);
        }
        catch (Exception exception) when (
            IsSaveException(exception))
        {
            ReturnToMainMenu(
                $"Drop failed; character remains in the party: {exception.Message}");
            return;
        }

        RemoveSelectedCharacter();
        ReturnToMainMenu(
            $"{character.Identity.Name} was dropped from the party.");
    }

    private void ConfirmExit()
    {
        if (Selection != 0)
        {
            if (exitConfirmation == 1 &&
                Party.Members.Count > 0 &&
                services is not null)
            {
                Mode = StartupMenuMode.ChoosePartySaveSlot;
                Selection = 0;
                Status = string.Empty;
                return;
            }
            ReturnToMainMenu("Exit canceled.");
            return;
        }
        if (exitConfirmation == 0 &&
            Party.Members.Count > 0 &&
            !Camp.RecentlySaved)
        {
            exitConfirmation = 1;
            Selection = 1;
            return;
        }
        GameLoop.Quit();
    }

    private void RemoveCharacter(bool overwrite)
    {
        var character = selectedCharacter!;
        if (character.Identity.Npc >= 0x80)
        {
            Mode = StartupMenuMode.ConfirmDrop;
            dropConfirmation = 0;
            Selection = 1;
            return;
        }
        if (!RequireServices())
        {
            return;
        }

        var stem = CharacterCreationSession.SaveFileStem(
            character.Identity.Name);
        try
        {
            services!.SaveCharacter(character, stem, overwrite);
        }
        catch (CharacterSaveConflictException)
        {
            Mode = StartupMenuMode.ConfirmCharacterSaveOverwrite;
            Selection = 1;
            return;
        }
        catch (Exception exception) when (
            IsSaveException(exception))
        {
            character.Identity.Rename(originalCharacterName);
            ReturnToMainMenu(
                $"Save failed; character remains in the party: {exception.Message}");
            return;
        }

        RemoveSelectedCharacter();
        ReturnToMainMenu();
    }

    private void BeginCharacterSaveRename()
    {
        Mode = StartupMenuMode.EnterCharacterSaveName;
        TextInput = string.Empty;
        Selection = 0;
        Status = string.Empty;
    }

    private void SubmitText()
    {
        if (Mode == StartupMenuMode.EnterModifiedName)
        {
            if (selectedCharacter is null ||
                TextInput.Length is < 1 or > 15 ||
                CharacterCreationSession.SaveFileStem(TextInput).Length == 0)
            {
                Status = "Enter 1-15 characters with a valid file name.";
                return;
            }
            selectedCharacter.Identity.Rename(TextInput);
            Mode = StartupMenuMode.ModifyCharacter;
            Selection = 7;
            Status = string.Empty;
            return;
        }

        if (TextInput.Length is < 1 or > 8)
        {
            Status = "Enter 1-8 valid filename characters.";
            return;
        }

        selectedCharacter!.Identity.Rename(TextInput);
        RemoveCharacter(overwrite: false);
    }

    private void BeginModification()
    {
        var character = selectedCharacter!;
        // chargen.pas:1111-1126: RecalcStats, the equipment part of which
        // needs the item catalog.
        var service = new CharacterModificationService(
            baseItems: baseItems);
        modification = service;
        if (!service.CanModify(character))
        {
            ReturnToMainMenu(
                $"{character.Identity.Name} can't be modified.");
            return;
        }

        modificationSnapshot = service.Capture(character);
        Mode = StartupMenuMode.ModifyCharacter;
        Selection = 0;
        ModificationActionSelection = 0;
        TextInput = character.Identity.Name;
        ModificationCursor = 0;
        Status = string.Empty;
    }

    public void ActivateModification()
    {
        switch (ModificationActionSelection)
        {
            case 0:
                AdjustModification(true);
                return;
            case 1:
                AdjustModification(false);
                return;
            case 2:
                KeepModification();
                return;
            case 3:
                CancelModification();
                return;
        }
    }

    private void KeepModification()
    {
        if (CharacterCreationSession
            .SaveFileStem(TextInput).Length == 0)
        {
            Status = "Enter a valid character name.";
            return;
        }
        selectedCharacter!.Identity.Rename(TextInput);
        modification!.Finalize(selectedCharacter);
        ReturnToMainMenu();
    }

    private void CancelModification()
    {
        modification!.Cancel(
            selectedCharacter!,
            modificationSnapshot!);
        ReturnToMainMenu();
    }

    private void PrepareTraining()
    {
        var character = selectedCharacter!;
        preparedTraining = training.Prepare(
            character,
            unchecked((byte)GameLoop.TrainingMask),
            creationMode: false,
            freeTraining: false);
        if (preparedTraining.Kind != CharacterTrainingResultKind.Trained)
        {
            ReturnToMainMenu(
                TrainingMessage(preparedTraining.Kind));
            return;
        }

        Mode = StartupMenuMode.ConfirmTraining;
        Selection = 1;
        Status = string.Join(
            ", ",
            CharacterTrainingService.TrainedClassIndexes(
                    character,
                    preparedTraining.TrainedClassMask)
                .Select(index =>
                    $"level {character.Progression.ClassLevels[index] + 1}"));
        TrainingLines =
            CharacterTrainingService.TrainedClassIndexes(
                    character,
                    preparedTraining.TrainedClassMask)
                .Select((index, position) =>
                    $"{(position == 0 ? "a" : "and a")} level " +
                    $"{character.Progression.ClassLevels[index] + 1} " +
                    $"{(CharacterClass)index}")
                .ToArray();
    }

    private void CompleteTraining()
    {
        var character = selectedCharacter!;
        var result = training.Complete(
            character,
            preparedTraining!.TrainedClassMask,
            creationMode: false,
            random);
        if (result.SpellSelectionRequired)
        {
            LevelUpSpellMenu = LevelUpSpellMenuSession.Begin(
                character,
                new SpellMenuListBuilder(levelUpSpells));
            if (LevelUpSpellMenu is not null)
            {
                Mode = StartupMenuMode.ChooseLevelUpSpell;
                Selection = 0;
                Status = string.Empty;
                return;
            }
        }

        ReturnToMainMenu("Congratulations...");
    }

    /// <summary>
    /// One key in the spell menu. Choosing a spell sets spellsKnown for it
    /// (chargen.pas:1815-1816) and ends training; any other answer leaves
    /// the menu up, as the repeat at chargen.pas:1813-1814 does.
    /// </summary>
    public void HandleLevelUpSpellKey(MenuKey key)
    {
        if (Mode != StartupMenuMode.ChooseLevelUpSpell ||
            LevelUpSpellMenu is not { } menu)
        {
            return;
        }
        if (menu.HandleKey(key) is { } spell)
        {
            levelUpSpells.Learn(selectedCharacter!, spell);
            ReturnToMainMenu("Congratulations...");
        }
    }

    private void PreparePromotion()
    {
        var character = selectedCharacter!;
        var eligibility = promotion.Eligibility(character);
        switch (eligibility)
        {
            case KnightPromotionEligibility.Unavailable:
                ReturnToMainMenu();
                return;
            case KnightPromotionEligibility.Inexperienced:
                knightPromotionEligibility = eligibility;
                Mode = StartupMenuMode.ConfirmKnightPromotion;
                Selection = 0;
                Status = $"{character.Identity.Name} is too inexperienced.";
                return;
            case KnightPromotionEligibility.Unqualified:
                knightPromotionEligibility = eligibility;
                Mode = StartupMenuMode.ConfirmKnightPromotion;
                Selection = 0;
                Status = $"{character.Identity.Name} does not qualify.";
                return;
            case KnightPromotionEligibility.Qualified:
                knightPromotionEligibility = eligibility;
                Mode = StartupMenuMode.ConfirmKnightPromotion;
                Selection = 0;
                Status = $"{character.Identity.Name} may become a";
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown promotion eligibility {eligibility}.");
        }
    }

    private void RemoveSelectedCharacter()
    {
        Party.Select(selectedCharacter!.Identity.Id);
        if (!Party.RemoveCurrentCreature())
        {
            throw new InvalidOperationException(
                "The selected character could not be removed.");
        }
    }

    /// <summary>
    /// Runs what a View input asked for, whether Enter or a hotkey chose
    /// it. The main-menu view is opened without Use (viewchar.pas:485-489
    /// offers it only camping, exploring or in combat).
    /// </summary>
    private void HandleViewResult(CharacterViewResult result)
    {
        switch (result.Kind)
        {
            case CharacterViewResultKind.Continue:
                return;
            case CharacterViewResultKind.Exit:
                ReturnToMainMenu();
                return;
            case CharacterViewResultKind.UseItem:
                throw new InvalidOperationException(
                    "The main-menu view does not offer Use.");
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(result),
                    result.Kind,
                    "Unknown character view result.");
        }
    }

    private void ReturnToMainMenu(string? status = null)
    {
        if (CharacterCreation is not null)
        {
            GameLoop.ReturnToMainMenu();
            CharacterCreation = null;
        }
        Mode = StartupMenuMode.MainMenu;
        Selection = 0;
        TextInput = string.Empty;
        Status = status ?? "UP/DOWN SELECT  ENTER ACTIVATE";
        selectedCharacter = null;
        CharacterView = null;
        modification = null;
        modificationSnapshot = null;
        preparedTraining = null;
        LevelUpSpellMenu = null;
        originalCharacterName = string.Empty;
    }

    private IReadOnlyList<string> ActiveOptions() =>
        Mode == StartupMenuMode.MainMenu
            ? Options.Select(option => option.Label).ToArray()
            : DialogOptions;

    private bool TrySelectHotkey(
        char value,
        out int index)
    {
        var normalized = char.ToUpperInvariant(value);
        for (index = 0; index < Options.Count; index++)
        {
            var label = Options[index].Label;
            if (label.Length > 0 &&
                char.ToUpperInvariant(label[0]) == normalized)
            {
                return true;
            }
        }
        return false;
    }

    private bool TrySelectSaveSlot(
        char value,
        out int index)
    {
        var normalized = char.ToUpperInvariant(value);
        var slots = DialogOptions;
        for (index = 0; index < slots.Count; index++)
        {
            var text = slots[index];
            if (text.Length > 0 &&
                char.ToUpperInvariant(text[^1]) == normalized)
            {
                return true;
            }
        }
        return false;
    }

    private bool RequireServices()
    {
        if (services is not null)
        {
            return true;
        }

        Status = "Save services are not configured.";
        return false;
    }

    private CharacterId NextCharacterId()
    {
        var value = 1;
        while (Party.Members.Any(
                   member => member.Identity.Id.Value == value))
        {
            value = checked(value + 1);
        }
        return new(value);
    }

    private string AbilityLabel(Ability ability)
    {
        var exceptional = ability == Ability.Strength &&
            selectedCharacter?.Progression.ExceptionalStrength > 0
            ? $" ({selectedCharacter.Progression.ExceptionalStrength})"
            : string.Empty;
        return $"{ability}: {selectedCharacter?.Abilities[ability].Current}" +
            exceptional;
    }

    private string KnightPromotionQuestion()
    {
        var next = KnightRules.Names[
            selectedCharacter?.Identity.KnightOrder == 1
                ? (int)KnightOrder.Sword
                : (int)KnightOrder.Rose];
        return $"{selectedCharacter?.Identity.Name}: become Knight of the {next}?";
    }

    private static string ActionVerb(StartupMenuAction action) =>
        action switch
        {
            StartupMenuAction.DropCharacter => "Drop",
            StartupMenuAction.ModifyCharacter => "Modify",
            StartupMenuAction.ViewCharacter => "View",
            StartupMenuAction.RemoveCharacter => "Remove",
            StartupMenuAction.TrainCharacter => "Train",
            StartupMenuAction.ChangeKnightClass => "Change",
            _ => "Select",
        };

    private static string TrainingMessage(
        CharacterTrainingResultKind kind) =>
        kind switch
        {
            CharacterTrainingResultKind.Unconscious =>
                "We only train conscious people.",
            CharacterTrainingResultKind.ClassUnavailable =>
                "We don't train that class here.",
            CharacterTrainingResultKind.InsufficientExperience =>
                "Not Enough Experience.",
            _ => "Training unavailable.",
        };

    private static bool IsSaveException(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or
            InvalidDataException or FormatException or ArgumentException or
            InvalidOperationException or OverflowException;

    private static bool IsLoadException(Exception exception) =>
        IsSaveException(exception) ||
        exception is System.Text.Json.JsonException;
}
