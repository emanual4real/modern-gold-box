using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Magic;
using Krynn.Core.Deities;
using Krynn.Core.Characters;
using Krynn.Core.Moons;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using ChampionsOfKrynn.Presentation.Status;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Camp;

public sealed partial class CampScreenSession
{
    private readonly CampCommandService commands;
    private readonly CampSpellPreparation spellPreparation =
        new(KnownSpellDefinitions.All);
    private readonly IRandom random;
    private Action? afterCastMessages;
    private readonly CampCastCommand cast;
    private readonly CampMemorizeCommand memorize;
    private readonly CampScribeCommand scribe;
    private readonly CampScreenServices? services;
    private readonly RuleBookSession copyProtection;
    // The pending-spell list that precedes each Memorize / Scribe Yes/No
    // prompt (camp.pas:468, 505, 536, 594).
    private bool placingPartyMember;
    private readonly BaseItemCatalog? baseItems;
    private readonly bool skipSaveRuleBookCheck;

    public CampScreenSession(
        CampSession session,
        IRandom random,
        ICampCopyProtectionChallenge? challenge = null,
        CampScreenServices? services = null,
        BaseItemCatalog? baseItems = null,
        CampMapCommand? mapCommand = null,
        bool skipSaveRuleBookCheck = false)
    {
        this.skipSaveRuleBookCheck = skipSaveRuleBookCheck;
        MapCommand = mapCommand;
        Session = session ??
            throw new ArgumentNullException(nameof(session));
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        commands = new(
            challenge ?? new RejectingCampChallenge());
        // viewchar.pas:UseItem casts an effect item's spell, spending a
        // charge, so the cast needs the item-use service.
        cast = new(
            random,
            baseItems is null
                ? null
                : new ItemUseService(
                    new ItemInventoryService(
                        new CharacterInventoryCalculator(baseItems))),
            baseItems is null
                ? null
                : new EquipmentRecalculationService(baseItems),
            // The world is adopted after the screen is built, so the moon is
            // read through the session when a spell is cast.
            new FuncRobeMoonSource(order =>
                Session.WorldState?.RobeMoonPhase(order) ?? 1));
        if (baseItems is not null)
        {
            var recalculation =
                new EquipmentRecalculationService(baseItems);
            Session.StatsRecalculation =
                character => recalculation.Recalculate(character);
        }
        // Dice the rest loop's effect expiry rolls (CampSession.EffectRandom).
        Session.EffectRandom ??= random;
        copyProtection = new(() => RuleBookTable.Choose(random));
        memorize = new(KnownSpellDefinitions.All);
        scribe = new(KnownSpellDefinitions.All);
        this.services = services;
        this.baseItems = baseItems;
        if (mapCommand is not null)
        {
            // explore.pas:MapMainMenu, lines 346-353: Cast and View call
            // Camp.NoncombatCastMenu and ViewChar.ViewCharMenu straight
            // from the map: no PrimeCamp, no CAMPING interface, so the
            // camp is not entered and the host keeps the map's position
            // line.
            CampEntryMessageVisible = false;
            Status = string.Empty;
            if (mapCommand == CampMapCommand.Cast)
            {
                BeginCast();
            }
            else
            {
                BeginView();
            }
            return;
        }
        if (!Session.IsActive)
        {
            Session.Enter();
        }
        // charhlp.pas:1546-1549: the CAMPING interface draws the line.
        PrintPositionAndTime();
    }

    private CampScreenMode mode;

    /// <summary>
    /// The map menu command this session runs over the map
    /// (<see cref="CampMapCommand"/>), or null for the camp itself.
    /// </summary>
    public CampMapCommand? MapCommand { get; }

    /// <summary>
    /// The map's command has returned: NoncombatCastMenu has ended
    /// (camp.pas:294-308), or
    /// ViewCharMenu was exited (viewchar.pas:339-381). Pending
    /// <see cref="CastMessages"/> still show first.
    /// </summary>
    public bool MapCommandEnded { get; private set; }

    /// <summary>
    /// Whether CharHlp.DisplayNoncombatInterface redraws the map as the
    /// command returns: NoncombatCastMenu's needsRedraw (camp.pas:296-308,
    /// set once the spell list showed), and always after ViewCharMenu
    /// (viewchar.pas:383).
    /// </summary>
    public bool MapCommandRedraw { get; private set; }

    private void EndMapCommand() => MapCommandEnded = true;

    /// <summary>
    /// The modes the map's command runs through; leaving them returns to
    /// the map, as there is no camp menu to go back to.
    /// </summary>
    private bool IsMapCommandMode(CampScreenMode value) =>
        value is CampScreenMode.Cast ||
        (MapCommand == CampMapCommand.View &&
            value == CampScreenMode.View);

    public CampSession Session { get; }

    public CampScreenMode Mode
    {
        get => mode;
        private set
        {
            mode = value;
            if (MapCommand is not null && !IsMapCommandMode(value))
            {
                // Every way out (Exit, Escape, a refusal) ends the map's
                // command (NoncombatCastMenu or ViewCharMenu).
                EndMapCommand();
            }
        }
    }

    public int Selection { get; private set; }
    public CharacterViewSession? CharacterView { get; private set; }

    // The sheet a View, Items, Use cast returns to (viewchar.pas:525-526).
    private CharacterViewSession? itemUseView;
    // viewchar.pas:782-791: the "uses an item" message is acknowledged
    // before CastSpell starts, so the cast waits for it.
    private bool itemUseCastPending;
    /// <summary>The character whose icon the host's editor is to show, in <see cref="CampScreenMode.Icon"/>.</summary>
    public Character? IconTarget { get; private set; }
    public bool PlacingPartyMember => placingPartyMember;

    public bool ExitRequested => MapCommand is null && !Session.IsActive;

    public bool RestInterrupted { get; private set; }
    public bool QuitRequested { get; private set; }

    private CampPictureAnimation? picture;
    private bool pictureMenuStarting = true;

    /// <summary>
    /// Gives the camp picture's frame durations, PIC 59 loaded by
    /// DisplayNoncombatInterface (charhlp.pas:1540). Its first frame is
    /// shown (portrait.pas:140).
    /// </summary>
    // PORT DEFECT: LoadAnimation keeps the frame of a picture already
    // loaded (portrait.pas:122); the port does not track the loaded
    // picture (see CampPictureLoadSounds), so every camp starts on the
    // first frame.
    public void SetPicture(IReadOnlyList<long> frameDurations)
    {
        picture = new(frameDurations);
        pictureMenuStarting = true;
    }

    /// <summary>The camp picture's frame shown, counting from 0.</summary>
    public int PictureFrame => picture?.Frame ?? 0;

    /// <summary>
    /// True while the menu waiting for a key animates the camp picture:
    /// MenuHorizontal's animate argument (menucore.pas:222-237). The camp,
    /// Magic, Alter, Party Order, Level and Game Speed menus pass True
    /// (camp.pas:717, 803, 866, 899, 926, 1153), and SaveGame's slot menu
    /// passes True while camping (saveload.pas:762-763). YesNoMenu
    /// (menucore.pas:749), the rest menu (gametime.pas:289-290), View's
    /// menus (viewchar.pas:366, 1202) and MenuVertical do not, so the
    /// picture keeps its frame there.
    /// </summary>
    public bool PictureAnimates =>
        CastMessages.Count == 0 &&
        PleaseWait.Text is null &&
        SaveMessage is null &&
        Mode is CampScreenMode.Commands or
            CampScreenMode.Magic or
            CampScreenMode.Alter or
            CampScreenMode.PartyOrder or
            CampScreenMode.Difficulty or
            CampScreenMode.Speed or
            CampScreenMode.SaveSlot;

    /// <summary>
    /// One pass of the waiting menu's loop at <paramref name="ticks"/>,
    /// in hundredths of a second. The first pass of a menu call restarts
    /// the frame timer (menucore.pas:215); later passes advance the frame
    /// once its duration has passed.
    /// </summary>
    public void AdvancePicture(long ticks)
    {
        if (picture is null)
        {
            return;
        }
        if (!PictureAnimates)
        {
            pictureMenuStarting = true;
            return;
        }
        if (pictureMenuStarting)
        {
            picture.BeginMenu(ticks);
            pictureMenuStarting = false;
            return;
        }
        picture.Poll(ticks);
    }

    /// <summary>
    /// A key that ends MenuHorizontal: the caller's loop calls it again,
    /// which restarts the frame timer (menucore.pas:215). Left and right,
    /// which move the highlight inside the call (lines 253-264), do not.
    /// </summary>
    private void RestartPictureTimer() => pictureMenuStarting = true;
    /// <summary>
    /// Creature messages shown in the message window, one per pause.
    /// <c>Item</c>, when set, is the item line printed on row 22
    /// (viewchar.pas:790 PrintItemString).
    /// </summary>
    public IReadOnlyList<(bool Cast, string Character, string Detail, string Spell, string? Item)> CastMessages { get; private set; } = [];
    public int CastMessageIndex { get; private set; }
    public (int First, int Second, int Third) TopJunctions =>
        Session.WorldState?.TopJunctions ?? (2, 2, 2);
    public bool CampEntryMessageVisible { get; private set; } = true;
    public double MessagePauseSeconds =>
        Session.Options.GameDelay * 0.1;

    /// <summary>
    /// The position and time line as last printed. The source prints it
    /// only at set points (charhlp.pas:1546-1549 on entry, camp.pas:430
    /// after RestForSpellPrep, camp.pas:1116 and 1125 after an
    /// uninterrupted Fix), and gametime.pas:CampRest (lines 484-557)
    /// never prints it, so the time stays at its pre-rest value until the
    /// rest ends. Other redraws in camp (DisplayNoncombatInterface) print
    /// the same text, because only CampRest moves the clock in camp.
    /// </summary>
    public string PositionAndTime { get; private set; } = string.Empty;

    // charhlp.pas:PrintPositionAndTime, lines 1562-1598, in the CAMPING
    // interface.
    private void PrintPositionAndTime() =>
        PositionAndTime = FormatPositionAndTime();

    private string FormatPositionAndTime()
    {
        var world = Session.WorldState;
        return PositionAndTimeLine.Format(
            world?.MapX ?? 0,
            world?.MapY ?? 0,
            world?.Facing ?? 0,
            world?.FacingOffset ?? 0,
            world?.View3D ?? false,
            world?.AreaLocked ?? true,
            Session.Clock[GameClockUnit.Hour],
            Session.Clock[GameClockUnit.TenMinutes] * 10 +
                Session.Clock[GameClockUnit.Minute],
            PositionAndTimeSuffix.Camping);
    }

    public void AdvanceCastMessage()
    {
        CastMessageIndex++;
        if (CastMessageIndex >= CastMessages.Count)
        {
            CastMessageIndex = 0;
            CastMessages = [];
            if (afterCastMessages is { } next)
            {
                afterCastMessages = null;
                next();
            }
            else if (itemUseCastPending)
            {
                // viewchar.pas:791-813: after the pause the message
                // window clears and CastSpell runs.
                itemUseCastPending = false;
                CharacterView = null;
                StartCast(CampCastKind.Item);
            }
        }
    }

    public string Status { get; private set; } =
        "The party makes camp.";

    public string TextInput { get; private set; } = string.Empty;

    /// <summary>Display's list (<see cref="EffectListRows"/>) with CoK's effect names.</summary>
    public IReadOnlyList<(string Text, bool Heading)> DisplayRows =>
        EffectListRows.Build(Session.Party.Members, member => member.Identity.Name, member => member.Effects.Select(DisplayEffectName));

    private static readonly HashSet<byte> SpellEffectIds =
    [
        1, 2, 5, 8, 9, 10, 11, 12, 14, 16, 17, 19,
        20, 21, 22, 23, 24, 25, 28, 29, 32, 33, 34,
        36, 37, 38, 39, 41, 42, 45, 46, 49, 51, 52, 53,
    ];

    private static string? DisplayEffectName(ActiveEffect effect)
    {
        if (SpellEffectIds.Contains(effect.Id.ChampionsNumber))
        {
            return KnownSpellDefinitions.All
                       .FirstOrDefault(definition =>
                           definition.Id.ChampionsNumber <= 56 &&
                           new EffectId(definition.Effect) == effect.Id)
                       ?.Name
                   ?? $"Funky--{effect.Id.ChampionsNumber}";
        }
        return effect.Id.ChampionsNumber switch
        {
            4 => "Dispel Evil",
            27 => "Fumbling",
            31 => "Helpless",
            35 => "Confused",
            44 => "Cause Disease",
            50 => "Hot Fire Shield",
            54 => "Cold Fire Shield",
            55 => "Poisoned",
            59 => "Regenerating",
            61 => "Fire Resistance",
            63 => "Minor Globe of Invulnerability",
            68 => "enfeebled",
            69 => "invisible to animals",
            71 => "Invisible",
            72 => "Camouflaged",
            73 => "protected from dragon breath",
            77 => "berserk",
            89 => "Displaced",
            _ => null,
        };
    }
    /// <summary>The Yes/No question the camp asks on the shared prompt, with its default (0 Yes, 1 No); null when none applies.</summary>
    public (string Query, int Default)? SharedQuestion =>
        Mode == CampScreenMode.DropConfirm
            ? ("Drop from party? ", 1)
            : Mode is CampScreenMode.QuitConfirm or CampScreenMode.ConfirmQuitAfterSave
                ? ("Quit to DOS ", 1)
                : null;

    /// <summary>
    /// The shared vertical menu ended Display (camp.pas:CampDisplayMenu, any way out of the list): back to the Magic menu on Display.
    /// DECIDED (user, 2026-12-24): DKK's list (compare/camp.md CA-10).
    /// </summary>
    public void LeaveDisplay()
    {
        Mode = CampScreenMode.Magic;
        Selection = 3;
    }
    /// <summary>The camp.pas:98-170 RuleBookCheck question being asked.</summary>
    public RuleBookQuestion? CopyProtectionQuestion =>
        Mode == CampScreenMode.CopyProtection
            ? copyProtection.Question
            : null;

    public IReadOnlyList<string> Options =>
        Mode switch
        {
            CampScreenMode.Commands =>
            [
                "Save",
                "View",
                "Magic",
                "Rest",
                "Alter",
                "Fix",
                "Exit",
            ],
            CampScreenMode.Magic =>
            [
                "Cast",
                "Memorize",
                "Scribe",
                "Display",
                "Rest",
                "Exit",
            ],
            CampScreenMode.Alter =>
            [
                "Order",
                "Drop",
                "Speed",
                "Icon",
                "Pics",
                "Level",
                "Exit",
            ],
            CampScreenMode.PartyOrder =>
                placingPartyMember
                    ? ["Place", "Exit"]
                    : ["Select", "Exit"],
            CampScreenMode.Difficulty =>
            [
                "Novice",
                "Squire",
                "Veteran",
                "Adept",
                "Champion",
            ],
            CampScreenMode.Speed =>
            new string?[]
            {
                Session.Options.GameDelay > 0
                    ? "Faster"
                    : null,
                Session.Options.GameDelay < 9
                    ? "Slower"
                    : null,
                "Exit",
            }.Where(value => value is not null)
                .Select(value => value!)
                .ToArray(),
            CampScreenMode.Icon =>
                [],
            CampScreenMode.Display =>
                [],
            CampScreenMode.DropConfirm or CampScreenMode.QuitConfirm =>
                ["Yes", "No"],
            CampScreenMode.ConfirmQuitAfterSave =>
                ["Yes", "No"],
            CampScreenMode.SaveSlot =>
                ["A", "B", "C", "D", "E", "F", "G", "H", "I", "J"],
            _ => [],
        };

    public void MoveSelection(int amount)
    {
        if (DismissSaveMessage())
        {
            return;
        }
        if (Mode == CampScreenMode.View &&
            CharacterView is { } view)
        {
            view.MoveSelection(amount);
            return;
        }
        if (Options.Count == 0)
        {
            return;
        }
        Selection = SelectionCursor.Move(
            Selection,
            amount,
            Options.Count);
    }

    public bool ActivateHotkey(char value)
    {
        if (DismissSaveMessage())
        {
            return true;
        }
        if (!ActivateHotkeyCore(value))
        {
            return false;
        }
        RestartPictureTimer();
        return true;
    }

    private bool ActivateHotkeyCore(char value)
    {
        if (Mode == CampScreenMode.SaveSlot)
        {
            var slot = char.ToUpperInvariant(value);
            if (slot is >= 'A' and <= 'J')
            {
                Selection = slot - 'A';
                Activate();
                return true;
            }
        }
        for (var index = 0; index < Options.Count; index++)
        {
            if (char.ToUpperInvariant(Options[index][0]) !=
                char.ToUpperInvariant(value))
            {
                continue;
            }

            Selection = index;
            Activate();
            return true;
        }

        return false;
    }

    public void Activate()
    {
        if (DismissSaveMessage())
        {
            return;
        }
        RestartPictureTimer();
        if (Mode is CampScreenMode.Resting or CampScreenMode.Cast)
        {
            // The shared rest and cast screens take the keys.
            return;
        }
        if (Mode == CampScreenMode.Commands)
        {
            ActivateMainCommand();
            return;
        }
        if (Mode == CampScreenMode.Magic)
        {
            ActivateMagic();
            return;
        }
        if (Mode == CampScreenMode.DropConfirm)
        {
            ActivateDropConfirmation();
            return;
        }
        if (Mode == CampScreenMode.QuitConfirm)
        {
            ActivateQuitConfirmation();
            return;
        }
        if (Mode == CampScreenMode.PartyOrder)
        {
            if (Selection == 1)
            {
                Mode = CampScreenMode.Alter;
                Selection = 0;
                placingPartyMember = false;
                return;
            }
            placingPartyMember =
                !placingPartyMember;
            Selection = 0;
            return;
        }
        if (Mode == CampScreenMode.Difficulty)
        {
            Session.SetDifficulty(
                (Difficulty)(Selection + 1));
            Mode = CampScreenMode.Alter;
            Selection = 5;
            return;
        }
        if (Mode == CampScreenMode.Speed)
        {
            var option = Options[Selection];
            if (option == "Faster")
            {
                Session.SpeedUp();
                DisplayGameSpeed();
            }
            else if (option == "Slower")
            {
                Session.SlowDown();
                DisplayGameSpeed();
            }
            else
            {
                Mode = CampScreenMode.Alter;
                Selection = 2;
                Status = string.Empty;
            }
            return;
        }
        if (Mode == CampScreenMode.View)
        {
            if (CharacterView is { } view)
            {
                HandleViewResult(view, view.Activate());
            }
            return;
        }
        if (Mode == CampScreenMode.Alter)
        {
            ActivateAlter();
            return;
        }
        if (Mode == CampScreenMode.CopyProtection)
        {
            SubmitCopyProtection();
            return;
        }
        if (Mode == CampScreenMode.SaveSlot)
        {
            TrySave((char)('A' + Selection), overwrite: true);
            return;
        }
        if (Mode == CampScreenMode.ConfirmQuitAfterSave)
        {
            if (Selection == 0)
            {
                // camp.pas:1169-1170: GameIo.ExitGame halts at once
                // (gameio.pas:56-77), without the camp epilogue.
                QuitRequested = true;
                Session.Exit();
            }
            else
            {
                // YesNoMenu left horizontalChoice on No, option 2
                // (menucore.pas:747), so the camp menu's next
                // MenuHorizontal (camp.pas:1153) highlights its second
                // option, View.
                Mode = CampScreenMode.Commands;
                Selection = 1;
            }
            return;
        }
    }

    public void Cancel()
    {
        if (DismissSaveMessage())
        {
            return;
        }
        RestartPictureTimer();
        if (Mode == CampScreenMode.ConfirmQuitAfterSave)
        {
            // menucore.pas:742-752: YesNoMenu repeats until Y or N, so
            // Escape does not leave the Quit TO DOS question.
            return;
        }
        if (Mode == CampScreenMode.SaveSlot)
        {
            // saveload.pas:762-765: Escape leaves SaveGame without
            // saving, and camp.pas:1169 still asks Quit TO DOS.
            ShowQuitAfterSave(null);
            return;
        }
        if (Mode is CampScreenMode.Resting or CampScreenMode.Cast)
        {
            return;
        }
        if (Mode != CampScreenMode.Commands)
        {
            if (Mode == CampScreenMode.View &&
                CharacterView is { } view &&
                !view.Cancel())
            {
                return;
            }
            if (Mode == CampScreenMode.View)
            {
                CharacterView = null;
            }
            if (Mode == CampScreenMode.CopyProtection)
            {
                // PORT DEFECT: camp.pas:164 reads the reply with
                // TextRend.readString, where Escape ends the input and
                // submits what was typed as a try (textrend.pas:438).
                // Deliberate (user decision, 2026-12-18): Escape must not
                // submit. It abandons the check and the save, and
                // CampSession.RegisterSave has already reset the save
                // count that camp.pas:1166 resets only after a pass.
                copyProtection.Cancel();
            }
            (Mode, Selection) = Mode switch
            {
                CampScreenMode.Magic =>
                    (CampScreenMode.Commands, 2),
                CampScreenMode.Display =>
                    (CampScreenMode.Magic, 3),
                CampScreenMode.Alter =>
                    (CampScreenMode.Commands, 4),
                CampScreenMode.DropConfirm or
                    CampScreenMode.QuitConfirm =>
                    (CampScreenMode.Alter, 1),
                CampScreenMode.ConfirmQuitAfterSave =>
                    (CampScreenMode.Commands, 0),
                CampScreenMode.PartyOrder =>
                    (CampScreenMode.Alter, 0),
                CampScreenMode.Speed =>
                    (CampScreenMode.Alter, 2),
                CampScreenMode.Difficulty =>
                    (CampScreenMode.Alter, 5),
                _ => (CampScreenMode.Commands, 0),
            };
            placingPartyMember = false;
            TextInput = string.Empty;
            Status = "Returned to camp.";
            return;
        }
        commands.Execute(Session, CampCommand.Exit);
    }

    /// <summary>
    /// Runs what a View input asked for, whether Enter or a hotkey chose
    /// it: an item Use, or Exit back to the menu.
    /// </summary>
    private void HandleViewResult(
        CharacterViewSession view,
        CharacterViewResult result)
    {
        switch (result.Kind)
        {
            case CharacterViewResultKind.Continue:
                return;
            case CharacterViewResultKind.Exit:
                // Back to the camp menu with View selected.
                CharacterView = null;
                Mode = CampScreenMode.Commands;
                Selection = 1;
                return;
            case CharacterViewResultKind.UseItem:
                BeginViewItemUse(view, result.Item!);
                return;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(result),
                    result.Kind,
                    "Unknown character view result.");
        }
    }

    public void Type(char value)
    {
        if (Mode == CampScreenMode.Resting)
        {
            return;
        }
        // camp.pas:164 readString(..., 20): ' '..'z', at most 20
        // characters (textrend.pas:425-426).
        if (Mode == CampScreenMode.CopyProtection &&
            TextInput.Length < 20 &&
            ReadStringReply.Accepts(value))
        {
            TextInput += value;
        }
        else if (Mode == CampScreenMode.View)
        {
            if (CharacterView is { } view)
            {
                HandleViewResult(view, view.Type(value));
            }
        }
    }

    public void Backspace()
    {
        if (Mode == CampScreenMode.CopyProtection &&
            TextInput.Length > 0)
        {
            TextInput = TextInput[..^1];
        }
        else if (Mode == CampScreenMode.View)
        {
            CharacterView?.Backspace();
        }
    }

    public void SelectPrevious()
    {
        RestartPictureTimer();
        if (Mode == CampScreenMode.Speed)
        {
            Session.SlowDown();
            DisplayGameSpeed();
        }
        else if (Mode == CampScreenMode.PartyOrder &&
                 placingPartyMember)
        {
            commands.MoveUp(Session);
        }
        else if (UsesExtendedPartyNavigation)
        {
            Session.Party.SelectPrevious();
            Status = string.Empty;
        }
    }

    public void SelectNext()
    {
        RestartPictureTimer();
        if (Mode == CampScreenMode.Speed)
        {
            Session.SpeedUp();
            DisplayGameSpeed();
        }
        else if (Mode == CampScreenMode.PartyOrder &&
                 placingPartyMember)
        {
            commands.MoveDown(Session);
        }
        else if (UsesExtendedPartyNavigation)
        {
            Session.Party.SelectNext();
            Status = string.Empty;
        }
    }

    public bool SupportsExtendedPartyNavigation =>
        Mode is CampScreenMode.Commands or
            CampScreenMode.Magic or
            CampScreenMode.Alter or
            CampScreenMode.PartyOrder or
            CampScreenMode.Difficulty or
            CampScreenMode.Speed;

    private bool UsesExtendedPartyNavigation =>
        SupportsExtendedPartyNavigation;

    public void MoveViewActionSelection(int amount) =>
        CharacterView?.MoveHorizontal(amount);

    private void ActivateMainCommand()
    {
        switch (Selection)
        {
            case 0:
                BeginSave();
                return;
            case 1:
                ActivateCommand(CampCommand.View);
                return;
            case 2:
                Mode = CampScreenMode.Magic;
                Selection = 0;
                return;
            case 3:
                ActivateCommand(CampCommand.Rest);
                return;
            case 4:
                Mode = CampScreenMode.Alter;
                Selection = 0;
                return;
            case 5:
                ActivateCommand(CampCommand.Fix);
                return;
            case 6:
                ActivateCommand(CampCommand.Exit);
                return;
        }
    }

    private void ActivateMagic()
    {
        switch (Selection)
        {
            case 0:
                ActivateCommand(CampCommand.Cast);
                return;
            case 1:
                ActivateCommand(CampCommand.Memorize);
                return;
            case 2:
                ActivateCommand(CampCommand.Scribe);
                return;
            case 3:
                Mode = CampScreenMode.Display;
                return;
            case 4:
                ActivateCommand(CampCommand.Rest);
                return;
            case 5:
                Mode = CampScreenMode.Commands;
                Selection = 2;
                return;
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
                BeginView();
                return;
            case CampCommand.Rest:
                BeginRest();
                return;
            case CampCommand.Fix:
                BeginFix();
                return;
            case CampCommand.Alter:
                Mode = CampScreenMode.Alter;
                Selection = 0;
                Status = string.Empty;
                return;
            case CampCommand.Exit:
                Status = "Exited camp.";
                return;
            case CampCommand.Memorize:
                BeginPreparation(CampScreenMode.Memorize);
                return;
            case CampCommand.Scribe:
                BeginPreparation(CampScreenMode.Scribe);
                return;
            case CampCommand.Cast:
                BeginCast();
                return;
            case CampCommand.Save:
                throw new InvalidOperationException(
                    "Save must use the interactive camp flow.");
            default:
                throw new InvalidOperationException(
                    $"Unknown camp request {result.Request.Command}.");
        }
    }

    /// <summary>
    /// The shared Alter menu's Drop choice (camp.pas:CampDropMenu): the game's own Drop question follows, then Alter again.
    /// DECIDED (user, 2026-12-24): the Alter menu is the shared one, DKK's (compare/camp.md CA-8, CA-10, CA-11).
    /// </summary>
    public void BeginAlterDrop()
    {
        Selection = 1;
        ActivateAlter();
    }

    /// <summary>The shared Alter menu's Icon choice (camp.pas:903-906): the icon editor, then Alter again.</summary>
    public void BeginAlterIcon()
    {
        Selection = 3;
        ActivateAlter();
    }

    /// <summary>The shared Alter menu's Exit: back to the camp menu with Alter selected.</summary>
    public void LeaveAlter()
    {
        Mode = CampScreenMode.Commands;
        Selection = 4;
        Status = string.Empty;
        RestartPictureTimer();
    }

    /// <summary>The shared camp menu's choice (the index of Save View Magic Rest Alter Fix Exit): what Enter on that word does.</summary>
    public void ChooseCommandWord(int index)
    {
        Selection = index;
        Activate();
    }

    /// <summary>The shared Yes/No prompt's answer, for the Drop and Quit to DOS questions.</summary>
    public void ChooseYesNo(bool yes)
    {
        Selection = yes ? 0 : 1;
        Activate();
    }

    /// <summary>The shared Magic menu's choice (the index of Cast Memorize Scribe Display Rest Exit): what Enter on that word does.</summary>
    public void ChooseMagicWord(int index)
    {
        Selection = index;
        Activate();
    }

    /// <summary>The menu waiting for a key restarts the camp picture's frame timer (menucore.pas:215).</summary>
    public void NoteMenuInput() => RestartPictureTimer();

    private void ActivateAlter()
    {
        switch (Selection)
        {
            case 0:
                Mode = CampScreenMode.PartyOrder;
                Selection = 0;
                placingPartyMember = false;
                return;
            case 1:
                Selection = 1;
                if (Session.Party.Members.Count == 1)
                {
                    Mode = CampScreenMode.QuitConfirm;
                    Status = "Quit to DOS?";
                    return;
                }
                Mode = CampScreenMode.DropConfirm;
                var current = Session.Party.Current;
                Status = current is null
                    ? "Drop from party?"
                    : $"{current.Identity.Name} will be gone";
                return;
            case 2:
                Mode = CampScreenMode.Speed;
                Selection = 0;
                DisplayGameSpeed();
                return;
            case 3:
                if (Session.Party.Current is not { } appearanceTarget)
                {
                    Status = "The party has no current character.";
                    return;
                }
                IconTarget = appearanceTarget;
                Mode = CampScreenMode.Icon;
                Status = string.Empty;
                return;
            case 4:
                // PORT DEFECT: Pics opens the Pics/Animation toggle menu
                // (camp.pas, lines 941-957). On the user's instruction
                // pictures and animation always display, so the entry is
                // shown but does nothing. GDVars.picturesEnabled and
                // animationsEnabled keep their loaded values so saves
                // round-trip; nothing reads them to skip drawing.
                return;
            case 5:
                Mode = CampScreenMode.Difficulty;
                Selection = (int)Session.Options.Difficulty - 1;
                return;
            case 6:
                Mode = CampScreenMode.Commands;
                Selection = 4;
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown alter selection {Selection}.");
        }
    }

    /// <summary>The icon editor's answer: the character takes it, and Alter is shown again.</summary>
    public void CompleteIcon(IconLook look)
    {
        if (Mode != CampScreenMode.Icon || IconTarget is null)
        {
            return;
        }
        IconEditorScreen.Apply(IconTarget, look);
        IconTarget = null;
        Mode = CampScreenMode.Alter;
        Selection = 3;
        Status = "Icon updated.";
    }

    private void ActivateDropConfirmation()
    {
        if (Selection == 1)
        {
            Mode = CampScreenMode.Alter;
            Selection = 1;
            Status = "Breathes a sigh of relief";
            return;
        }

        var dropped = Session.Party.Current;
        var result = commands.DropCurrent(Session);
        if (!result.Succeeded)
        {
            Mode = CampScreenMode.QuitConfirm;
            Selection = 1;
            Status = "Quit to DOS?";
            return;
        }

        Mode = CampScreenMode.Alter;
        Selection = 1;
        Status = dropped is null
            ? "Character dropped."
            : dropped.InPlay
                ? $"{dropped.Identity.Name} bids you farewell"
                : $"{dropped.Identity.Name} is dumped in a ditch";
    }

    private void ActivateQuitConfirmation()
    {
        if (Selection == 0)
        {
            QuitRequested = true;
            Session.Exit();
            return;
        }

        Mode = CampScreenMode.Alter;
        Selection = 1;
        Status = "Quit canceled.";
    }

    /// <summary>
    /// c_gbvm.pas:ANTI_MAGIC ($4BE5), the zone-0 word that
    /// camp.pas:CanDoSpellActivity (line 263) and viewchar.pas:UseItemMenu
    /// (line 485) test. A camp with no world state has no anti-magic.
    /// </summary>
    private bool AntiMagicArea =>
        Session.WorldState?.AntiMagic ?? false;

    /// <summary>
    /// viewchar.pas:ViewCharMenu (321-384) for the current character.
    /// CAMPING and VIEW_3D take the same non-combat branches: Trade with
    /// money outside combat (line 356), Use while in play and not in an
    /// anti-magic area (UseItemMenu, lines 485-489), and no Sell or Id
    /// (SHOP_TEMPLE only, lines 497-501).
    /// </summary>
    private void BeginView()
    {
        Mode = CampScreenMode.View;
        if (Session.Party.Current is { } current)
        {
            CharacterView = new(
                Session.Party,
                current,
                baseItems,
                itemUseAllowed: true,
                antiMagic: AntiMagicArea,
                random: random);
        }
        if (MapCommand == CampMapCommand.View)
        {
            // viewchar.pas:383: DisplayNoncombatInterface on every exit.
            MapCommandRedraw = true;
        }
        Status = string.Empty;
    }

    private void BeginSave()
    {
        if (services is null)
        {
            Status = "Camp saving is not configured.";
            return;
        }

        // PORT DEFECT: developer override (developer.skipSaveRuleBookCheck)
        // skips the every-tenth-save RuleBookCheck (camp.pas:1161-1166).
        if (Session.RegisterSave() && !skipSaveRuleBookCheck)
        {
            copyProtection.Start();
            TextInput = string.Empty;
            Mode = CampScreenMode.CopyProtection;
            Selection = 0;
            Status = "Answer the compatibility challenge.";
            return;
        }

        ShowSaveSlots();
    }

    private void SubmitCopyProtection()
    {
        copyProtection.Submit(TextInput);
        if (!copyProtection.Complete)
        {
            TextInput = string.Empty;
            Status =
                $"Try again. {copyProtection.AttemptsRemaining} attempts remain.";
            return;
        }

        TextInput = string.Empty;
        if (!copyProtection.Passed)
        {
            // camp.pas:1163-1164: a failed RuleBookCheck calls
            // GameIo.ExitGame, which restores the video mode and halts
            // (gameio.pas:56-77) before SaveGame runs: no save and no
            // message. The host closes the game on QuitRequested.
            QuitRequested = true;
            Session.Exit();
            return;
        }

        ShowSaveSlots();
    }

    private void ShowSaveSlots()
    {
        Mode = CampScreenMode.SaveSlot;
        Selection = 0;
        Status = "Choose a party save slot.";
    }

    /// <summary>The save slot question is up on the shared menu (the Saving notice is not yet shown).</summary>
    public bool SharedSaveSlot => Mode == CampScreenMode.SaveSlot && PleaseWait.Text is null;

    /// <summary>The shared slot menu answered: a slot letter, or null for Escape (saveload.pas:762-765, camp.pas:1169 still asks Quit).</summary>
    public void ChooseSaveSlot(char? slot)
    {
        if (slot is { } letter)
        {
            TrySave(letter, overwrite: true);
            return;
        }

        ShowQuitAfterSave(null);
    }

    private void TrySave(char slot, bool overwrite)
    {
        // saveload.pas:SaveGame, lines 791-792: ClearBottomLine and
        // 'Saving...Please Wait' on row 24 while the files are written.
        // Line 830's ClearBottomLine at the end is the quit question's
        // redraw of row 24.
        PleaseWait.Begin(
            PleaseWaitStep.SavingText,
            () => WriteSave(slot, overwrite));
    }

    /// <summary>
    /// The Saving notice and the write waiting behind it (saveload.pas,
    /// lines 791-792). The host draws one frame with the notice, then
    /// calls <see cref="RunPendingWork"/>.
    /// </summary>
    public PleaseWaitStep PleaseWait { get; } = new();

    /// <summary>
    /// Runs the save waiting behind <see cref="PleaseWait"/>. Returns false
    /// when none was waiting.
    /// </summary>
    public bool RunPendingWork() => PleaseWait.RunPending();

    private void WriteSave(char slot, bool overwrite)
    {
        try
        {
            var path = services!.SaveParty(
                Session,
                slot,
                overwrite);
            // saveload.pas:SaveGame, line 829, from camp.pas:1168.
            // eclvm.pas:EnterCamp clears it again after camp (line 1783).
            Session.RecentlySaved = true;
            ShowQuitAfterSave(null);
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException or
                InvalidDataException or
                ArgumentException or
                NotSupportedException)
        {
            // saveload.pas:773-775 and 780-788: a save that cannot be
            // written shows its message with DisplayAndPause and leaves
            // SaveGame; camp.pas:1169 then asks Quit TO DOS.
            // PORT DEFECT: the source's messages are 'Can''t save.  No
            // room on this disk.' and 'Unexpected error during save: '
            // with the DOS error code (saveload.pas:774, 785); the port
            // shows the .NET error, which has no DOS code.
            ShowQuitAfterSave($"Save failed: {exception.Message}");
        }
    }

    /// <summary>
    /// camp.pas:1169: <c>YesNoMenu('Quit TO DOS ', Yellow, LightGreen,
    /// White)</c>, asked after every SaveGame, whether or not it saved.
    /// YesNoMenu highlights No first (menucore.pas:747).
    /// </summary>
    private void ShowQuitAfterSave(string? message)
    {
        Mode = CampScreenMode.ConfirmQuitAfterSave;
        Selection = 1;
        TextInput = string.Empty;
        Status = string.Empty;
        SaveMessage = message;
    }

    /// <summary>
    /// The message TextRend.DisplayAndPause shows on row 24 in yellow
    /// before the Quit TO DOS question, until a key is pressed
    /// (textrend.pas:465-473); null when none is shown.
    /// </summary>
    public string? SaveMessage { get; private set; }

    /// <summary>
    /// DisplayAndPause's ReadGameKey: any key clears the message, and the
    /// key does nothing else.
    /// </summary>
    private bool DismissSaveMessage()
    {
        if (SaveMessage is null)
        {
            return false;
        }
        SaveMessage = null;
        return true;
    }

    private void ReturnFromSave(string status)
    {
        Mode = CampScreenMode.Commands;
        Selection = 0;
        TextInput = string.Empty;
        Status = status;
    }

    private sealed class SharedRestTimeState(CampSession session) : ICampRestTime
    {
        private static RestTimeField Of(CampRestField field) => field switch
        {
            CampRestField.Days => RestTimeField.Days,
            CampRestField.Hours => RestTimeField.Hours,
            _ => RestTimeField.Minutes,
        };

        public string DaysText => session.RestTime.DaysText;

        public string HoursText => session.RestTime.HoursText;

        public string MinutesText => session.RestTime.MinutesText;

        public void Add(CampRestField field) => session.RestTime.Add(Of(field));

        public void Subtract(CampRestField field) => session.RestTime.Subtract(Of(field));
    }

    private SharedRestTimeState? sharedRestTime;

    /// <summary>The rest time as the shared Rest menu edits it.</summary>
    public ICampRestTime SharedRestTime => sharedRestTime ??= new SharedRestTimeState(Session);

    private void DisplayGameSpeed() =>
        Status = $"Game Speed = {Session.Options.GameDelay} " +
            "(0=fastest 9=slowest)";

    /// <summary>
    /// View, Items, Use in camp (viewchar.pas:UseItem, lines 760-817): a
    /// readable scroll lists its spells (SpellMenu 2), another item casts
    /// its spell (effect and $7F) at once, through the camp cast flow.
    /// </summary>
    private void BeginViewItemUse(
        CharacterViewSession view,
        Item item)
    {
        var character = view.Character;
        IReadOnlyList<SpellCastSelection> entries =
            ScrollCastingRules.IsReadable(item)
                ? new SpellCastSelectionBuilder(baseItems)
                    .Build(character, inCombat: false)
                    .Where(entry =>
                        ReferenceEquals(entry.Source.Item, item))
                    .ToArray()
                : item.Variant is StandardItemData standard
                    ? [new SpellCastSelection(
                        SpellId.FromChampions(
                            (byte)(standard.Effect & 0x7F)),
                        SpellCastSource.FromItem(item))]
                    : [];
        entries = entries
            .Where(entry => KnownSpellDefinitions.All.Any(
                definition => definition.Id == entry.Spell))
            .ToArray();
        if (entries.Count == 0)
        {
            view.CompleteItemUse("That item cannot be used now.");
            return;
        }
        itemUseView = view;
        castFailure = null;
        itemEntries = entries;
        Status = string.Empty;
        if (!ScrollCastingRules.IsReadable(item))
        {
            // viewchar.pas:782-791: an item that is not a scroll prints
            // "<name> uses an item" with the item on row 22 and pauses
            // before CastSpell; the item sheet stays behind it.
            // CastSpell prints no "casts" line for it (magic.pas:943-944).
            itemUseCastPending = true;
            CastMessages =
            [
                (false,
                 character.Identity.Name,
                 "uses an item",
                 string.Empty,
                 view.ItemUseLine(item)),
            ];
            CastMessageIndex = 0;
            return;
        }
        CharacterView = null;
        StartCast(CampCastKind.Scroll);
    }

    private void ReturnToItemUseView(string? status)
    {
        var view = itemUseView!;
        itemUseView = null;
        itemEntries = [];
        CharacterView = view;
        Mode = CampScreenMode.View;
        Selection = 0;
        Status = string.Empty;
        view.CompleteItemUse(status);
    }

    private static SpellDefinition SpellDefinition(SpellId spell) =>
        KnownSpellDefinitions.All.Single(
            definition => definition.Id == spell);
}
