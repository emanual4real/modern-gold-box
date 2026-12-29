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

/// <summary>CoK's party menu (chargen.pas:MainMenu, the shared <see cref="PartyMenuScreen"/>) and the screens it opens.</summary>
public sealed partial class StartupMenuSession
{
    private readonly IRandom random;
    private readonly StartupMenuServices? services;
    private readonly BaseItemCatalog? baseItems;
    private readonly CharacterTrainingService training = new();
    private readonly LevelUpSpellService levelUpSpells = new();
    private readonly KnightPromotionService promotion =
        new(new CharacterDerivedStatCalculator());

    // The party menu, made when first asked for, and the screen it waits on.
    private PartyScreenSession? menu;
    private PartyScreenSession? opened;

    // chargen.pas:138 (stingMode): "Free training", off whenever the party menu is entered.
    private bool freeTraining;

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

    /// <summary>Developer mode, in which the party menu takes the 'J' "Free training" switch.</summary>
    public bool DeveloperUnlocked { get; set; }

    public CampSession Camp { get; private set; }

    public (int First, int Second, int Third) TopJunctions =>
        Camp.WorldState?.TopJunctions ?? (2, 2, 2);

    public StartupMenuMode Mode { get; private set; }

    /// <summary>A passing notice: a loaded or defeated party, a stopped demo, a list that could not be read.</summary>
    public string Status { get; private set; } = string.Empty;

    public bool IsCreatingCharacter => Mode == StartupMenuMode.CharacterCreation;

    public CharacterViewSession? CharacterView { get; private set; }

    /// <summary>The shared screen that is up: the party menu, or the one it opened. Null in View Character and on adventure.</summary>
    public PartyScreenSession? PartyScreen => Mode switch
    {
        StartupMenuMode.MainMenu => menu ??= OpenMenu(),
        StartupMenuMode.ViewCharacter or StartupMenuMode.Adventure => null,
        _ => opened,
    };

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
        menu = null;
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
        menu = null;
        Mode = StartupMenuMode.Adventure;
    }

    // chargen.pas:CreateCharacterMenu on the shared screen.
    private void BeginCharacterCreation()
    {
        GameLoop.BeginCharacterCreation();
        Mode = StartupMenuMode.CharacterCreation;
        Status = string.Empty;
        var id = NextCharacterId();
        ChampionsCreationHost? host = null;
        opened = new(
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
                GameLoop.ReturnToMainMenu();
                ReturnToMainMenu(host?.SaveFailure is { } failure ? $"Save failed: {failure}" : string.Empty);
            },
            coversScreen: true);
    }

    public void BeginDemo()
    {
        if (Party.Members.Count != 0 ||
            Mode != StartupMenuMode.MainMenu)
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
        menu = null;
        Mode = StartupMenuMode.Adventure;
        GameLoop.BeginAdventuring();
        Status = "Playing demo.";
    }

    public void ReturnFromDemo(
        string? status = null)
    {
        Party = new();
        Camp = new(Party);
        IsDemo = false;
        menu = null;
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
        ResetGame();
        menu = null;
        ReturnToMainMenu("The party has been defeated.");
    }

    // gameinit.pas:ResetGameState: a new world for the next party.
    private void ResetGame()
    {
        Party = new();
        Camp = new(Party);
        GameLoop.TrainingMask = 0;
    }

    private PartyScreenSession OpenMenu()
    {
        freeTraining = false;
        return new(
            context => new PartyMenuScreen(
                context.Text,
                ModernGoldBox.Presentation.Menus.InterfaceState.MainMenu,
                new PartyRosterPanel(context.Text),
                new MenuHost(this)),
            _ =>
            {
                // The menu is over: the party began adventuring, or the game ended.
                menu = null;
            },
            waiting: screen => Run(((PartyMenuScreen)screen).Task));
    }

    private void Run(PartyMenuTask task)
    {
        Status = string.Empty;
        switch (task)
        {
            case PartyMenuTask.Create:
                BeginCharacterCreation();
                return;
            case PartyMenuTask.Modify:
                BeginModification();
                return;
            case PartyMenuTask.Train:
                BeginTraining();
                return;
            case PartyMenuTask.Promote:
                BeginPromotion();
                return;
            case PartyMenuTask.View:
                Mode = StartupMenuMode.ViewCharacter;
                CharacterView = new(Party, Party.Current!, baseItems, random: random)
                {
                    TextDelay = Camp.Options.GameDelay,
                };
                return;
            default:
                throw new InvalidOperationException($"Unknown party menu task {task}.");
        }
    }

    // chargen.pas:ModifyCharacterMenu on the shared screen.
    private void BeginModification()
    {
        var character = Party.Current!;
        // chargen.pas:1111-1126: RecalcStats, the equipment part of which needs the item catalog.
        var service = new CharacterModificationService(baseItems: baseItems);
        Mode = StartupMenuMode.ModifyCharacter;
        Status = string.Empty;
        opened = new(
            context => new CharacterModifyScreen(
                context.Text,
                ModernGoldBox.Presentation.Menus.InterfaceState.MainMenu,
                new ChampionsModifyHost(
                    new ChampionsSheet(context, ShowParty(context.Text, context.Canvas), baseItems),
                    character,
                    service,
                    MessageMilliseconds)),
            _ => ReturnToMainMenu(),
            coversScreen: service.CanModify(character));
    }

    // chargen.pas:TrainingMenu on the shared screen.
    private void BeginTraining()
    {
        var character = Party.Current!;
        Mode = StartupMenuMode.Training;
        opened = new(
            context => new TrainingScreen(
                context.Text,
                ModernGoldBox.Presentation.Menus.InterfaceState.MainMenu,
                new ChampionsTrainingHost(
                    character,
                    ShowParty(context.Text, context.Canvas),
                    training,
                    unchecked((byte)GameLoop.TrainingMask),
                    random,
                    MessageMilliseconds,
                    context.Frames,
                    levelUpSpells,
                    freeTraining)),
            _ => ReturnToMainMenu());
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

    // chargen.pas:KnightPromotionMenu on the shared screen.
    private void BeginPromotion()
    {
        var character = Party.Current!;
        Mode = StartupMenuMode.KnightOrder;
        opened = new(
            context => new KnightOrderScreen(
                context.Text,
                ModernGoldBox.Presentation.Menus.InterfaceState.MainMenu,
                new ChampionsKnightOrderHost(character, promotion)),
            _ => ReturnToMainMenu());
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
        Status = status ?? string.Empty;
        CharacterView = null;
        opened = null;
        menu?.Resume();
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

    private static bool IsSaveException(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or
            InvalidDataException or FormatException or ArgumentException or
            InvalidOperationException or OverflowException;

    private static bool IsLoadException(Exception exception) =>
        IsSaveException(exception) ||
        exception is System.Text.Json.JsonException;
}
