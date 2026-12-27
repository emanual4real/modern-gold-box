using ModernGoldBox.Core.Characters;
using ChampionsOfKrynn.Presentation.Shop;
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
using Krynn.Presentation;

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
    private IReadOnlyList<string> savedCharacters = [];
    private IReadOnlyList<string> savedCharacterLabels = [];
    private readonly HashSet<string> addedSavedCharacters = [];
    private IReadOnlyList<char> partySaves = [];
    private string originalCharacterName = string.Empty;
    private char pendingPartySlot;
    private int dropConfirmation;
    private int exitConfirmation;
    private int partyPickMenuSelection;
    public int PartyPickActionSelection { get; private set; }
    public int SavedCharacterActionSelection { get; private set; }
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
            $"{CharacterSaveFileName.CreateStem(selectedCharacter?.Identity.Name ?? string.Empty)}? ",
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

    public bool IsCreatingCharacter => Mode == StartupMenuMode.CharacterCreation;

    public Character? SelectedCharacter => selectedCharacter;

    public CharacterViewSession? CharacterView { get; private set; }

    /// <summary>
    /// The spell menu of chargen.pas:1811-1816 while training asks for a
    /// new spell (<see cref="StartupMenuMode.ChooseLevelUpSpell"/>).
    /// </summary>
    public LevelUpSpellMenuSession? LevelUpSpellMenu { get; private set; }

    /// <summary>The shared screen up in <see cref="StartupMenuMode.Training"/> and <see cref="StartupMenuMode.KnightOrder"/>.</summary>
    public PartyScreenSession? PartyScreen { get; private set; }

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
            StartupMenuMode.ConfirmDrop or
                StartupMenuMode.ConfirmCharacterSaveOverwrite or
                StartupMenuMode.ConfirmPartySaveOverwrite or
                StartupMenuMode.ConfirmExit => ["Yes", "No"],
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
            StartupMenuMode.ConfirmDrop => dropConfirmation == 0
                ? $"Drop {selectedCharacter?.Identity.Name} forever?"
                : "Are you sure?",
            StartupMenuMode.ConfirmCharacterSaveOverwrite =>
                $"Overwrite {CharacterSaveFileName.CreateStem(selectedCharacter?.Identity.Name ?? string.Empty)}?",
            StartupMenuMode.EnterCharacterSaveName => "Enter New Save Name",
            StartupMenuMode.ConfirmPartySaveOverwrite =>
                $"Overwrite party save {pendingPartySlot}?",
            StartupMenuMode.ChooseLevelUpSpell =>
                LevelUpSpellMenuSession.Title,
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
            case StartupMenuMode.EnterCharacterSaveName:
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
            case StartupMenuMode.ChooseLevelUpSpell:
                HandleLevelUpSpellKey(MenuKey.Enter);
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
                    // The view takes its own keys (ViewAnswered).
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
        if (Mode == StartupMenuMode.ViewCharacter &&
            CharacterView is not null)
        {
            return;
        }

        if (Mode == StartupMenuMode.ChooseLevelUpSpell)
        {
            // chargen.pas:1813-1814 asks again when the menu ends empty.
            HandleLevelUpSpellKey(MenuKey.Escape);
            return;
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
        if (Mode is StartupMenuMode.ConfirmDrop or
            StartupMenuMode.ConfirmExit or
            StartupMenuMode.ConfirmCharacterSaveOverwrite or
            StartupMenuMode.ConfirmPartySaveOverwrite)
        {
            var normalized = char.ToUpperInvariant(character);
            if (normalized is 'Y' or 'N')
            {
                Selection = normalized == 'Y' ? 0 : 1;
                Activate();
            }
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
        if (Mode is StartupMenuMode.EnterCharacterSaveName &&
            TextInput.Length > 0)
        {
            TextInput = TextInput[..^1];
            Status = string.Empty;
        }
    }

    // chargen.pas:CreateCharacterMenu on the shared screen.
    public void BeginCharacterCreation()
    {
        if (IsCreatingCharacter)
        {
            return;
        }

        GameLoop.BeginCharacterCreation();
        Mode = StartupMenuMode.CharacterCreation;
        Status = string.Empty;
        var id = NextCharacterId();
        ChampionsCreationHost? host = null;
        PartyScreen = new(
            context =>
            {
                host = new(
                    context,
                    new ChampionsSheet(context, ShowParty(context.Text, context.Canvas), baseItems),
                    id,
                    random,
                    services is null ? null : services.SaveCharacter);
                CanvasText.ClearRect(context.Canvas, 0, 0, 39, 24);
                return new CharacterCreationScreen(
                    context.Text, ModernGoldBox.Presentation.Menus.InterfaceState.MainMenu, host);
            },
            _ =>
            {
                PartyScreen = null;
                GameLoop.ReturnToMainMenu();
                ReturnToMainMenu(host?.SaveFailure is { } failure ? $"Save failed: {failure}" : string.Empty);
            },
            coversScreen: true);
    }

    public void BeginDemo()
    {
        if (Party.Members.Count != 0 ||
            IsCreatingCharacter)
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

    public void ActivateExit()
    {
        if (Mode != StartupMenuMode.MainMenu ||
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
                    random: random)
                {
                    TextDelay = Camp.Options.GameDelay,
                };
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
                BeginTraining();
                return;
            case StartupMenuAction.ChangeKnightClass:
                BeginPromotion();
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

    private string AdditionFailureMessage(
        PartyAdditionFailure failure) =>
        failure switch
        {
            PartyAdditionFailure.PaladinWithEvil =>
                PartyAdditionRules.PaladinWithEvilText,
            PartyAdditionFailure.RangerLimit =>
                "too many rangers in party",
            PartyAdditionFailure.EvilWithPaladin =>
                PartyAdditionRules.NoEvilText(Party.Members.First(member =>
                    member.Progression.ClassLevels[3] > 0)
                    .Identity.Name),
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
        var stem = CharacterSaveFileName.CreateStem(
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

        var stem = CharacterSaveFileName.CreateStem(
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
        if (TextInput.Length is < 1 or > 8)
        {
            Status = "Enter 1-8 valid filename characters.";
            return;
        }

        selectedCharacter!.Identity.Rename(TextInput);
        RemoveCharacter(overwrite: false);
    }

    // chargen.pas:ModifyCharacterMenu on the shared screen.
    private void BeginModification()
    {
        var character = selectedCharacter!;
        // chargen.pas:1111-1126: RecalcStats, the equipment part of which needs the item catalog.
        var service = new CharacterModificationService(baseItems: baseItems);
        Mode = StartupMenuMode.ModifyCharacter;
        Status = string.Empty;
        PartyScreen = new(
            context => new CharacterModifyScreen(
                context.Text,
                ModernGoldBox.Presentation.Menus.InterfaceState.MainMenu,
                new ChampionsModifyHost(
                    new ChampionsSheet(context, ShowParty(context.Text, context.Canvas), baseItems),
                    character,
                    service,
                    MessageMilliseconds)),
            _ =>
            {
                PartyScreen = null;
                ReturnToMainMenu();
            },
            coversScreen: service.CanModify(character));
    }

    // chargen.pas:TrainingMenu on the shared screen.
    private void BeginTraining()
    {
        var character = selectedCharacter!;
        Mode = StartupMenuMode.Training;
        PartyScreen = new(
            context => new TrainingScreen(
                context.Text,
                ModernGoldBox.Presentation.Menus.InterfaceState.MainMenu,
                new ChampionsTrainingHost(
                    character,
                    ShowParty(context.Text, context.Canvas),
                    training,
                    unchecked((byte)GameLoop.TrainingMask),
                    random,
                    MessageMilliseconds)),
            screen =>
            {
                if (((TrainingScreen)screen).Request == TrainingRequest.ChooseSpell)
                {
                    ChooseLevelUpSpell(character);
                    return;
                }
                ReturnToMainMenu();
            });
    }

    // The party list stays behind a screen until the screen clears it.
    private PartyRosterPanel ShowParty(CanvasText text, IndexedCanvas canvas)
    {
        var panel = new PartyRosterPanel(text);
        var members = Party.Members.Select(member => (IPartyMember)new PartyMemberView(member)).ToArray();
        var highlight = Party.Current is { } current ? Party.Members.ToList().IndexOf(current) : -1;
        panel.DisplayParty(canvas, members, highlight, ModernGoldBox.Presentation.Menus.InterfaceState.MainMenu, false);
        return panel;
    }

    private double MessageMilliseconds =>
        Math.Max(ShopScreenSession.MinimumMessageSeconds, Camp.Options.GameDelay / 10.0) * 1000;

    private void ChooseLevelUpSpell(Character character)
    {
        PartyScreen = null;
        LevelUpSpellMenu = LevelUpSpellMenuSession.Begin(
            character,
            new SpellMenuListBuilder(levelUpSpells));
        if (LevelUpSpellMenu is null)
        {
            ReturnToMainMenu();
            return;
        }
        Mode = StartupMenuMode.ChooseLevelUpSpell;
        Selection = 0;
        Status = string.Empty;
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
            ReturnToMainMenu();
        }
    }

    // chargen.pas:KnightPromotionMenu on the shared screen.
    private void BeginPromotion()
    {
        var character = selectedCharacter!;
        Mode = StartupMenuMode.KnightOrder;
        PartyScreen = new(
            context => new KnightOrderScreen(
                context.Text,
                ModernGoldBox.Presentation.Menus.InterfaceState.MainMenu,
                new ChampionsKnightOrderHost(character, promotion)),
            _ => ReturnToMainMenu());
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

    /// <summary>After the view has had a key, a click or time: acts on what it asks for.</summary>
    public void ViewAnswered()
    {
        if (CharacterView is { } view)
        {
            HandleViewResult(view.Result);
        }
    }

    private void ReturnToMainMenu(string? status = null)
    {
        Mode = StartupMenuMode.MainMenu;
        Selection = 0;
        TextInput = string.Empty;
        Status = status ?? "UP/DOWN SELECT  ENTER ACTIVATE";
        selectedCharacter = null;
        CharacterView = null;
        PartyScreen = null;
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

    private static bool IsSaveException(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or
            InvalidDataException or FormatException or ArgumentException or
            InvalidOperationException or OverflowException;

    private static bool IsLoadException(Exception exception) =>
        IsSaveException(exception) ||
        exception is System.Text.Json.JsonException;
}
