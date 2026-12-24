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

public sealed class CampScreenSession
{
    private enum RestInputKind
    {
        Other,
        Left,
        Right,
        Enter,
        Character,
    }

    private readonly CampCommandService commands;
    private readonly CampSpellPreparation spellPreparation =
        new(KnownSpellDefinitions.All);
    private readonly IRandom random;
    private readonly Queue<CampRestEvent> restEvents = new();
    private readonly List<(RestInputKind Kind, char Character)>
        queuedRestInputs = [];
    private CampRestProcess? restProcess;
    private CampFixPlan? pendingFix;
    private int fixStage;
    private Action? afterCastMessages;
    private CampScreenMode restReturnMode;
    private bool restMenuCleared;
    private readonly CampCastCommand cast;
    private readonly CampMemorizeCommand memorize;
    private readonly CampScribeCommand scribe;
    private readonly CampScreenServices? services;
    private readonly RuleBookPromptSession copyProtection;
    private readonly NoncombatSpellTargetService castTargets = new();
    private IReadOnlyList<SpellMenuEntry> spellEntries = [];
    private IReadOnlyList<SpellMenuRow> spellRows = [];
    private IReadOnlyList<SpellCastSelection> castEntries = [];
    private IReadOnlyList<(SpellCastSelection Selection, byte Count)> castRows = [];
    private SpellCastSelection? selectedCast;
    private RestTimeField restField = RestTimeField.Minutes;
    private int restActionSelection;
    private LabeledVerticalMenu? spellMenu;
    private HorizontalMenuSession? spellCommands;
    // The pending-spell list that precedes each Memorize / Scribe Yes/No
    // prompt (camp.pas:468, 505, 536, 594).
    private bool pendingListShown;
    private LabeledVerticalMenu? pendingMenu;
    private HorizontalMenuSession? pendingCommands;
    private LabeledVerticalMenu? castMenu;
    private HorizontalMenuSession? castCommands;
    private int castTargetActionSelection;
    private int displayTop;
    private int displayActionSelection;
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
        copyProtection = new(random);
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
    /// The map's command has returned: NoncombatCastMenu's spell list was
    /// left or there was nothing (more) to cast (camp.pas:294-308), or
    /// ViewCharMenu was exited (viewchar.pas:339-381). Pending
    /// <see cref="CastMessages"/> still show first.
    /// </summary>
    public bool MapCommandEnded { get; private set; }

    /// <summary>
    /// The text NoncombatCastMenu printed with
    /// CharHlp.PrintCreatureMessage(curChar, ..., 10, True) as it ended:
    /// a CanDoSpellActivity refusal (camp.pas:263-278) or
    /// 'has no spells memorized' (line 304). Null when it printed none,
    /// and always for View.
    /// </summary>
    public string? MapCommandEndMessage { get; private set; }

    /// <summary>
    /// Whether CharHlp.DisplayNoncombatInterface redraws the map as the
    /// command returns: NoncombatCastMenu's needsRedraw (camp.pas:296-308,
    /// set once the spell list showed), and always after ViewCharMenu
    /// (viewchar.pas:383).
    /// </summary>
    public bool MapCommandRedraw { get; private set; }

    private void EndMapCommand(string? message)
    {
        MapCommandEndMessage ??= message;
        MapCommandEnded = true;
    }

    /// <summary>
    /// The modes the map's command runs through; leaving them returns to
    /// the map, as there is no camp menu to go back to.
    /// </summary>
    private bool IsMapCommandMode(CampScreenMode value) =>
        value is CampScreenMode.CastSpell or
            CampScreenMode.CastTarget or
            CampScreenMode.CastCombatOnly or
            CampScreenMode.CastFireShield ||
        (MapCommand == CampMapCommand.View &&
            value == CampScreenMode.View);

    public void MoveMemorizeAction(int amount)
    {
        if (PendingMenu is not null)
        {
            pendingCommands?.Move(amount);
        }
        else if (Mode == CampScreenMode.Memorize)
        {
            // menucore.pas:253-264: Left and Right wrap over the command
            // row (Memorize, Next, Prev, Exit as the page allows).
            spellCommands?.Move(amount);
        }
    }

    public void MoveCastAction(int amount)
    {
        if (Mode == CampScreenMode.CastSpell)
        {
            // menucore.pas:253-264: Left and Right wrap over the command
            // row's options (Cast, Next, Prev, Exit as the page allows).
            castCommands?.Move(amount);
        }
        else if (Mode == CampScreenMode.CastTarget)
        {
            // charhlp.pas:SelectChar line 1704: MenuHorizontal over
            // 'Select Exit'; Left/Right wrap (menucore.pas:253-263).
            castTargetActionSelection = SelectionCursor.Move(
                castTargetActionSelection,
                amount,
                CastTargetActions.Count);
        }
    }

    public void MoveScribeAction(int amount)
    {
        if (PendingMenu is not null)
        {
            pendingCommands?.Move(amount);
        }
        else if (Mode == CampScreenMode.Scribe)
        {
            spellCommands?.Move(amount);
        }
    }

    public CampSession Session { get; }

    public CampScreenMode Mode
    {
        get => mode;
        private set
        {
            mode = value;
            pendingListShown = value is
                CampScreenMode.MemorizePendingConfirm or
                CampScreenMode.MemorizeConfirm or
                CampScreenMode.ScribePendingConfirm or
                CampScreenMode.ScribeConfirm;
            pendingMenu = null;
            pendingCommands = null;
            if (MapCommand is not null && !IsMapCommandMode(value))
            {
                // Every way out (Exit, Escape, a refusal) ends the map's
                // command (NoncombatCastMenu or ViewCharMenu).
                EndMapCommand(null);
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
    // viewchar.pas:796-804: the scroll-reading check passed before
    // CastSpell, so the cast must not roll it again.
    private bool itemUseScrollReadChecked;
    public CharacterAppearanceSession? Appearance { get; private set; }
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
    public RestTimeDisplay? RestTimeDisplay { get; private set; }
    public (int First, int Second, int Third) TopJunctions =>
        Session.WorldState?.TopJunctions ?? (2, 2, 2);
    public CampRestMessage? RestMessage { get; private set; }

    private CampRestMessage? lastRestCreatureMessage;
    public bool CampEntryMessageVisible { get; private set; } = true;
    public bool RestMenuVisible =>
        Mode == CampScreenMode.RestMenu ||
        Mode == CampScreenMode.Resting && !restMenuCleared;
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

    public void TickRest()
    {
        if (Mode != CampScreenMode.Resting ||
            restProcess is null ||
            RestMessage is not null)
        {
            return;
        }
        if (!restProcess.Active)
        {
            FinishRest();
            return;
        }
        if (queuedRestInputs.Count > 0)
        {
            PromptStopResting();
            return;
        }
        foreach (var restEvent in restProcess.Step())
        {
            restEvents.Enqueue(restEvent);
        }
        PresentRestEvents();
    }

    public void AdvanceRestMessage()
    {
        if (RestMessage is null)
        {
            return;
        }
        RestMessage = null;
        PresentRestEvents();
    }

    public void InterruptRest()
    {
        if (Mode == CampScreenMode.Resting && pendingFix is null)
        {
            queuedRestInputs.Add((RestInputKind.Other, '\0'));
        }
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
                Mode = CampScreenMode.CastSpell;
                Selection = 0;
                ActivateCastSpell();
            }
        }
    }

    public string Status { get; private set; } =
        "The party makes camp.";

    public string TextInput { get; private set; } = string.Empty;

    public IReadOnlyList<string> DisplayLines
    {
        get
        {
            var lines = new List<string>();
            foreach (var member in Session.Party.Members)
            {
                lines.Add(member.Identity.Name);
                var visible = member.Effects
                    .Select(DisplayEffectName)
                    .OfType<string>()
                    .ToArray();
                lines.AddRange(visible.Length > 0
                    ? visible.Select(name => $" {name}")
                    : [" <No Spell Effects>"]);
                lines.Add(string.Empty);
            }
            return lines;
        }
    }

    private IReadOnlyList<(string Text, bool Heading)> DisplayEntries
    {
        get
        {
            var entries =
                new List<(string Text, bool Heading)>
                {
                    (" ", false),
                };
            entries.AddRange(
                DisplayLines.Select(line => (
                    Text: line,
                    Heading: !line.StartsWith(
                        " ",
                        StringComparison.Ordinal))));
            return entries;
        }
    }

    private void MoveDisplaySelection(int amount)
    {
        var entries = DisplayEntries;
        if (entries.Count == 0)
        {
            return;
        }
        var direction = Math.Sign(amount);
        if (direction == 0)
        {
            return;
        }
        var pageEnd = Math.Min(
            displayTop + 19 - 1,
            entries.Count - 1);
        for (var attempt = 0;
             attempt < pageEnd - displayTop + 1;
             attempt++)
        {
            Selection += direction;
            if (Selection > pageEnd)
            {
                Selection = displayTop;
            }
            else if (Selection < displayTop)
            {
                Selection = pageEnd;
            }
            if (Selection > 0 && !entries[Selection].Heading)
            {
                return;
            }
        }
    }

    private void MovePastDisplayHeading(int direction)
    {
        var entries = DisplayEntries;
        var pageEnd = Math.Min(
            displayTop + 18,
            entries.Count - 1);
        for (var attempt = 0;
             attempt <= pageEnd - displayTop;
             attempt++)
        {
            // Row 0 is the blank node (see the SOURCE DEFECT at Display).
            if (Selection > 0 && !entries[Selection].Heading)
            {
                return;
            }
            Selection += direction;
            if (Selection > pageEnd)
            {
                Selection = displayTop;
            }
            else if (Selection < displayTop)
            {
                Selection = pageEnd;
            }
        }
    }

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
    public IReadOnlyList<string> MemorizeSlotLines
    {
        get
        {
            var character = Session.Party.Current;
            if (Mode != CampScreenMode.Memorize || character is null)
            {
                return [];
            }
            var calculator = new SpellSlotCalculator(
                KnownSpellDefinitions.All);
            var labels = new[]
            {
                "    Cleric Spells:",
                "     Druid Spells:",
                "   Special Spells:",
                "Magic-User Spells:",
            };
            var result = new List<string>();
            var bonus = MageBonusSpells(character);
            for (byte spellClass = 0; spellClass < 4; spellClass++)
            {
                var values = new List<string>();
                var visible = false;
                if (spellClass == 2)
                {
                    if (character.Progression.ClassLevels[
                            (int)CharacterClass.Cleric] <= 0)
                    {
                        continue;
                    }
                    visible = DeityRules.GrantsClericSpells(character.Identity.Deity);
                    values.Add(
                        calculator.Calculate(
                                character,
                                0,
                                spellClass)
                            .Remaining
                            .ToString());
                    values.AddRange(
                        Enumerable.Repeat(" ", 4));
                }
                else
                {
                    for (byte level = 1; level <= 5; level++)
                    {
                        var allowance =
                            character.SpellSlots.Get(
                                spellClass,
                                level);
                        if (allowance > 0)
                        {
                            visible = true;
                            values.Add(
                                calculator.Calculate(
                                        character,
                                        level,
                                        spellClass)
                                    .Remaining
                                    .ToString());
                        }
                        else
                        {
                            values.Add(" ");
                        }
                    }

                }
                if (visible)
                {
                    result.Add(
                        $"{labels[spellClass]} " +
                        string.Join("  ", values));
                }
            }
            if (bonus > 0)
            {
                // DECIDED: user override. The label has a colon, which
                // the source does not (camp.pas:400). The count stays in the
                // class lines' first column (camp.pas:387-401).
                result.Add($"     Bonus Spells: {bonus}");
            }
            return result;
        }
    }

    // camp.pas:DisplaySpellSlots, lines 358-376: GDVars.bonusSpells for
    // the current character, recomputed before each Memorize choice
    // (camp.pas:479) as the source does.
    private byte MageBonusSpells(Character character)
    {
        if (character.Progression.ClassLevels[
                (int)CharacterClass.Mage] <= 0 ||
            character.Identity.RobeOrder == 0)
        {
            return 0;
        }
        // The source always has zone 0 (gameinit.pas:118-124 fills it for
        // a new game), so a camp with no world yet reads a new game's
        // words rather than having no bonus.
        var bonus = Session.GetOrCreateKrynnWorld().MageRobeBonusSpells(
            character.Identity.RobeOrder);
        foreach (var level in Enumerable.Range(1, 5))
        {
            var availability =
                new SpellSlotCalculator(KnownSpellDefinitions.All)
                    .Calculate(
                        character,
                        (byte)level,
                        3);
            var baseSlots = character.SpellSlots.Get(
                3,
                (byte)level);
            if (baseSlots < availability.Used)
            {
                bonus = (byte)Math.Max(
                    0,
                    bonus -
                    (availability.Used - baseSlots));
            }
        }
        return checked((byte)bonus);
    }

    /// <summary>A spell list the shared vertical menu shows: its lines, window, question, word and where the highlight and page stand.</summary>
    public sealed record SharedSpellList(
        IReadOnlyList<(string Text, bool Heading)> Rows,
        int BottomRow,
        string Query,
        string Word,
        int Selection,
        int FirstVisible);

    /// <summary>
    /// Memorize's lists for the shared vertical menu (DKK camp.pas:433-482): the spells to choose from under "Choose Spell:" and the word
    /// Memorize, and the pending spells under "spells OK? " and the word Keep. Null in every other mode.
    /// DECIDED (user, 2026-12-24): DKK's menus for both games (compare/camp.md CA-7, CA-10).
    /// </summary>
    public SharedSpellList? SharedSpells
    {
        get
        {
            if (Mode is CampScreenMode.Memorize or CampScreenMode.Scribe && spellMenu is { } menu)
            {
                var memorizing = Mode == CampScreenMode.Memorize;
                return new SharedSpellList(
                    menu.Members.Select(member => (member.Text, member.IsLabel)).ToArray(),
                    memorizing ? 15 : 22,
                    "Choose Spell:",
                    memorizing ? "Memorize" : "Scribe",
                    menu.Selection,
                    menu.FirstVisible);
            }
            if (Mode == CampScreenMode.CastSpell && itemUseView is null && castMenu is { } cast)
            {
                // SpellMenu(0, 1) (CoK camp.pas:297, DKK 285): the memorized spells under "Choose Spell:" and the word Cast.
                return new SharedSpellList(
                    cast.Members.Select(member => (member.Text, member.IsLabel)).ToArray(),
                    22,
                    "Choose Spell:",
                    "Cast",
                    cast.Selection,
                    cast.FirstVisible);
            }
            if (Mode is CampScreenMode.ScribePendingConfirm or CampScreenMode.ScribeConfirm && pendingListShown && spellRows.Count > 0)
            {
                // SpellMenu(6, 0) (DKK camp.pas:505, 558): the list with no words but Next, Prev and Exit; the question follows.
                return new SharedSpellList(
                    spellRows.Select(SpellMenuMembers.From).Select(member => (member.Text, member.IsLabel)).ToArray(),
                    22,
                    string.Empty,
                    string.Empty,
                    0,
                    0);
            }
            if (Mode is CampScreenMode.MemorizePendingConfirm or CampScreenMode.MemorizeConfirm && spellRows.Count > 0)
            {
                return new SharedSpellList(
                    spellRows.Select(SpellMenuMembers.From).Select(member => (member.Text, member.IsLabel)).ToArray(),
                    22,
                    "spells OK? ",
                    "Keep",
                    0,
                    0);
            }
            return null;
        }
    }

    /// <summary>The shared Scribe lists' view-only list was left; the Scribe question follows (DKK camp.pas:505-509).</summary>
    public void EndSharedViewList() => LeavePendingList();

    /// <summary>The Yes/No question the camp asks on the shared prompt, with its default (0 Yes, 1 No); null when none applies.</summary>
    public (string Query, int Default)? SharedQuestion =>
        Mode is CampScreenMode.ScribePendingConfirm or CampScreenMode.ScribeConfirm && !pendingListShown
            // DKK camp.pas:509, 564: YesNoMenu(scribeConfirmPrompt, yesKey), default Yes (CoK camp.pas:536-541, 594-597 YesNoMenu 'Scribe
            // These Spells? ' in yellow). DECIDED (user, 2026-12-24): DKK wording (compare/camp.md CA-10).
            ? ("scribe these spells? ", 0)
            : Mode == CampScreenMode.RestStopConfirm
                // CoK gametime.pas:523 'Stop Resting? ', DKK 500 'Stop resting? '. DECIDED (user, 2026-12-24, CA-18): DKK's wording, on No.
                ? ("Stop resting? ", 1)
            : Mode == CampScreenMode.CastFireShield && itemUseView is null && fireShieldAbortAsked
                // CoK magic.pas:2200 MenuHorizontal('Abort spell? ', 'Yes No'), DKK 2420 YesNoMenu; starts on No like the other spell
                // questions (CA-13, CA-17).
                ? ("Abort spell? ", 1)
            : Mode == CampScreenMode.CastCombatOnly && itemUseView is null && CombatOnlyPrompt is { } combatOnly
                // CoK magic.pas:922-927 and DKK 1004-1010 YesNoMenu('Lose it? '). DECIDED (user, 2026-12-24): starts on No in both
                // games (CoK menucore.pas:747; DKK starts on Yes, changed to No as safer; CA-13).
                ? (combatOnly.Query, 1)
            : Mode == CampScreenMode.DropConfirm
                ? ("Drop from party? ", 1)
                : Mode is CampScreenMode.QuitConfirm or CampScreenMode.ConfirmQuitAfterSave
                    ? ("Quit to DOS ", 1)
                    : null;

    /// <summary>The shared Memorize list chose a spell: the same as Memorize on that line.</summary>
    public void ChooseSharedSpell(int member, int firstVisible)
    {
        if (Mode == CampScreenMode.CastSpell && castMenu is { } castList)
        {
            castList.Restore(member, firstVisible);
            Selection = CastSpellIndex(castList.Selection);
            castCommands = new HorizontalMenuSession(castList.CommandText);
            castCommands.Select(0);
            Activate();
            return;
        }
        if (spellMenu is not { } menu)
        {
            return;
        }
        menu.Restore(member, firstVisible);
        Selection = SpellListIndex(menu, menu.Selection);
        spellCommands = new HorizontalMenuSession(menu.CommandText);
        spellCommands.Select(0);
        Activate();
    }

    /// <summary>The shared Memorize list was left (Exit or Escape).</summary>
    public void LeaveSharedSpellList(int member, int firstVisible)
    {
        if (Mode == CampScreenMode.CastSpell && castMenu is { } castList)
        {
            castList.Restore(member, firstVisible);
            castCommands = new HorizontalMenuSession(castList.CommandText);
            castCommands.Select(castCommands.Options.Count - 1);
            Activate();
            return;
        }
        if (spellMenu is not { } menu)
        {
            return;
        }
        menu.Restore(member, firstVisible);
        spellCommands = new HorizontalMenuSession(menu.CommandText);
        spellCommands.Select(spellCommands.Options.Count - 1);
        Activate();
    }

    /// <summary>The shared "spells OK?" list: Keep keeps the pending spells, leaving the list clears them.</summary>
    public void AnswerSharedKeep(bool keep)
    {
        // The list itself was the shared menu's; the old list-then-prompt step is over.
        LeavePendingList();
        Selection = keep ? 0 : 1;
        Activate();
    }

    public IReadOnlyList<SpellMenuRow> MemorizeSpellRows =>
        spellRows;
    public SpellMenuEntry? SelectedMemorizeEntry =>
        Mode == CampScreenMode.Memorize &&
        Selection < spellEntries.Count
            ? spellEntries[Selection]
            : null;
    public int MemorizeActionSelection => spellCommands?.Selection ?? 0;

    /// <summary>
    /// The Memorize and Scribe selection lists: SpellMenu(1, 2) and
    /// SpellMenu(3, 3) over MenuVertical (camp.pas:483, 547). Null in
    /// every other mode.
    /// </summary>
    public LabeledVerticalMenu? SpellMenu =>
        Mode is CampScreenMode.Memorize or CampScreenMode.Scribe
            ? spellMenu
            : null;

    /// <summary>
    /// SpellSelection's bottom row (magic.pas:508-540): the command
    /// (Memorize or Scribe), Next and Prev as the page allows, Exit.
    /// </summary>
    public HorizontalMenuSession? SpellCommands =>
        SpellMenu is null ? null : spellCommands;

    /// <summary>
    /// The list SpellMenu(5, 0) and SpellMenu(6, 0) show before the
    /// Memorize / Scribe These Spells? prompt (camp.pas:468, 505, 536,
    /// 594): MenuVertical with no query, so the bottom row is Next, Prev
    /// and Exit and the prompt waits until the list is left. Null once it
    /// has been left and in every other mode.
    /// </summary>
    public LabeledVerticalMenu? PendingMenu =>
        pendingListShown ? PendingListWindow : null;

    /// <summary>
    /// The pending list's window while a Memorize / Scribe prompt is up:
    /// it stays drawn under the Yes/No prompt once the list is left.
    /// </summary>
    public LabeledVerticalMenu? PendingListWindow
    {
        get
        {
            if (pendingMenu is null &&
                Mode is CampScreenMode.MemorizePendingConfirm or
                    CampScreenMode.MemorizeConfirm or
                    CampScreenMode.ScribePendingConfirm or
                    CampScreenMode.ScribeConfirm)
            {
                OpenPendingMenu();
            }
            return pendingMenu;
        }
    }

    /// <summary>The pending list's command row (Next, Prev, Exit).</summary>
    public HorizontalMenuSession? PendingCommands =>
        PendingMenu is null ? null : pendingCommands;

    /// <summary>magic.pas:SpellSelection line 499: selection type 0 ends at row 22.</summary>
    public const int PendingMenuRows = 18;

    private void OpenPendingMenu()
    {
        var members = spellRows
            .Select(SpellMenuMembers.From)
            .ToArray();
        if (members.Length == 0)
        {
            // viewchar.pas:1129-1148: an empty list is not shown.
            pendingListShown = false;
            return;
        }
        pendingMenu = new LabeledVerticalMenu(
            members,
            PendingMenuRows);
        pendingCommands = new HorizontalMenuSession(
            pendingMenu.CommandText.TrimStart());
    }

    private void TurnPendingPage(bool down)
    {
        var list = PendingMenu!;
        list.MovePage(down);
        var choice = pendingCommands!.Selection;
        pendingCommands = new HorizontalMenuSession(
            list.CommandText.TrimStart());
        pendingCommands.Select(
            choice < pendingCommands.Options.Count ? choice : 0);
    }

    private void ActivatePendingList()
    {
        // menucore.pas:690-705: N and P turn pages, E and Escape leave;
        // any other command (Enter on the highlight) also ends
        // SpellSelection's loop (magic.pas:529-530), and the result
        // is unused here, so every way out reaches the prompt.
        switch (pendingCommands?.SelectedHotkey)
        {
            case 'N':
                TurnPendingPage(down: true);
                return;
            case 'P':
                TurnPendingPage(down: false);
                return;
        }
        LeavePendingList();
    }

    private void LeavePendingList()
    {
        pendingListShown = false;
    }

    /// <summary>magic.pas:SpellSelection line 496: Memorize's window ends at row 15.</summary>
    public const int MemorizeMenuRows = 11;

    /// <summary>magic.pas:SpellSelection line 499: every other list ends at row 22.</summary>
    public const int ScribeMenuRows = 18;
    public int RestActionSelection => restActionSelection;
    public RestTimeField RestField => restField;
    public string RestTime =>
        RestTimeDisplay is { } display
            ? $"{display.Days}:{display.Hours}:{display.Minutes}"
            : string.Empty;
    public int ScribeActionSelection => spellCommands?.Selection ?? 0;
    public int CastActionSelection => castCommands?.Selection ?? 0;

    /// <summary>
    /// The list SpellMenu(0, 1, ...) hands MenuVertical (camp.pas:295):
    /// level headings and spells in the 1,5 to 38,22 window, with its
    /// highlight and page. Shown under the combat-only prompt too.
    /// </summary>
    public LabeledVerticalMenu? CastMenu =>
        Mode is CampScreenMode.CastSpell or
            CampScreenMode.CastCombatOnly
            ? castMenu
            : null;

    /// <summary>
    /// SpellSelection's bottom row (magic.pas:508-540): Cast, then Next
    /// and Prev as the page allows, then Exit.
    /// </summary>
    public HorizontalMenuSession? CastCommands =>
        Mode == CampScreenMode.CastSpell ? castCommands : null;

    /// <summary>magic.pas:SpellSelection line 523: rows 5 to 22.</summary>
    public const int CastMenuRows = 18;

    /// <summary>
    /// magic.pas:NoncombatCastTargetMenu line 890 calls
    /// charhlp.pas:SelectChar('Cast Spell on whom', True, True, ...):
    /// MenuHorizontal prints the query plus a space in light magenta and
    /// 'Select' + ' Exit' (allowExit) as the options (lines 1694-1705).
    /// </summary>
    public const string CastTargetQuery = "Cast Spell on whom ";

    /// <summary>The shared picker's prompt (DKK charhlp.pas; GDConsts.spellTargetPrompt), for the camp's own Cast.</summary>
    public const string SharedCastTargetQuery = "cast spell on whom ";

    public static IReadOnlyList<string> CastTargetActions { get; } =
        ["Select", "Exit"];

    public int CastTargetActionSelection => castTargetActionSelection;

    /// <summary>
    /// True while the camp's own Cast target picker is up and the shared horizontal menu shows it: SelectChar's prompt
    /// and the one word Select.
    /// DECIDED (user, 2026-12-24): DKK's picker for both games (CoK charhlp.pas:1704 'Select Exit' and 'Cast Spell on whom';
    /// DKK charhlp.pas:1668-1704, one word and 'cast spell on whom'; Escape cancels).
    /// </summary>
    public bool SharedTarget => Mode == CampScreenMode.CastTarget && itemUseView is null;

    /// <summary>The shared target menu's answer: Select casts on the highlighted member, Escape (or Exit) casts nothing.</summary>
    public void ChooseCastTarget(bool select)
    {
        castTargetActionSelection = select ? 0 : 1;
        Activate();
    }

    /// <summary>
    /// The party member SelectChar highlights in the roster
    /// (charhlp.pas:1700 DisplayParty(selection)) while a camp spell
    /// picks its target; null outside that picker. The caster stays
    /// the current character.
    /// </summary>
    public Character? CastTargetHighlight =>
        Mode == CampScreenMode.CastTarget &&
        Selection >= 0 &&
        Selection < Session.Party.Members.Count
            ? Session.Party.Members[Selection]
            : null;

    /// <summary>
    /// The camp spell list row still highlighted: the cursor in
    /// CastSpell, the chosen spell while its combat-only prompt shows
    /// over the list (SpellMenu has returned; magic.pas:922-930).
    /// </summary>
    public int CastListSelection =>
        Mode == CampScreenMode.CastSpell
            ? Selection
            : selectedCast is null
                ? -1
                : castEntries.ToList().IndexOf(selectedCast);

    /// <summary>
    /// The row-1 title viewchar.pas:SpellMenu (lines 1126-1147) writes
    /// after the possessive name, by the menu type each camp caller
    /// passes: NoncombatCastMenu SpellMenu(0) "Spells in Memory"
    /// (camp.pas:295), UseItem's scroll SpellMenu(2) "Spells on Scroll"
    /// (viewchar.pas:771), CampMemorizeMenu SpellMenu(1) "Spells in
    /// Grimoire" and SpellMenu(5) "Spells to Memorize" (camp.pas:468,
    /// 483, 505), CampScribeMenu SpellMenu(3) "Spells on Scrolls" and
    /// SpellMenu(6) "Spells to Scribe" (camp.pas:536, 547, 594). Null when
    /// no spell menu is on screen (an effect item never calls SpellMenu).
    /// </summary>
    public string? SpellMenuTitle => Mode switch
    {
        CampScreenMode.CastSpell or
            CampScreenMode.CastCombatOnly or
            CampScreenMode.CastFireShield =>
            itemUseView is null
                ? "Spells in Memory"
                : castEntries.Count > 0 &&
                  castEntries[0].Source.Item is { } item &&
                  ScrollCastingRules.IsReadable(item)
                    ? "Spells on Scroll"
                    : null,
        CampScreenMode.Memorize => "Spells in Grimoire",
        CampScreenMode.MemorizePendingConfirm or
            CampScreenMode.MemorizeConfirm => "Spells to Memorize",
        CampScreenMode.Scribe => "Spells on Scrolls",
        CampScreenMode.ScribePendingConfirm or
            CampScreenMode.ScribeConfirm => "Spells to Scribe",
        _ => null,
    };

    /// <summary>
    /// viewchar.pas:SpellMenu lines 1139-1144: only selection type 2
    /// (CampMemorizeMenu's grimoire, camp.pas:483) draws
    /// Border.DrawMemorizeFrame; every other camp spell menu draws
    /// Border.DrawTitleInset, the window frame with a rule across row 2.
    /// </summary>
    public bool SpellMenuUsesTitleInset =>
        SpellMenuTitle is not null &&
        Mode != CampScreenMode.Memorize;

    /// <summary>
    /// The item sheet behind a camp prompt for an effect item's use:
    /// after "uses an item" UseItem's screen stays up while CastSpell
    /// prints its prompt (viewchar.pas:782-813). Null otherwise.
    /// </summary>
    public CharacterViewSession? ItemUseSheet =>
        Mode == CampScreenMode.CastCombatOnly &&
        itemUseView is not null &&
        selectedCast?.Source.Item is { } item &&
        !ScrollCastingRules.IsReadable(item)
            ? itemUseView
            : null;

    /// <summary>
    /// magic.pas:922-930 CastSpell outside combat for a targeting-0
    /// spell: two lines at (1,19) and (1,20) and the YesNoMenu query.
    /// </summary>
    public (string First, string Second, string Query)? CombatOnlyPrompt =>
        Mode != CampScreenMode.CastCombatOnly || selectedCast is null
            ? null
            : selectedCast.Source.Kind == SpellCastSourceKind.Memorized
                ? (SpellDefinition(selectedCast.Spell).Name,
                   "can't be cast here...",
                   "Lose it? ")
                : ("That Item",
                   "is a combat-only item...",
                   "Use it? ");
    public IReadOnlyList<(SpellCastSelection Selection, byte Count)> CastRows => castRows;
    public IReadOnlyList<SpellMenuEntry> SpellEntries => spellEntries;
    public IReadOnlyList<string> DisplayPageLines =>
        DisplayEntries
            .Skip(displayTop)
            .Take(19)
            .Select(entry => entry.Text)
            .ToArray();
    public int DisplaySelectionRow => Selection - displayTop;

    /// <summary>Every line of Display's list, with whether it is a heading (a member's name), for the shared vertical menu.</summary>
    public IReadOnlyList<(string Text, bool Heading)> DisplayRows => DisplayEntries;

    /// <summary>
    /// The shared vertical menu ended Display (camp.pas:CampDisplayMenu, any way out of the list): back to the Magic menu on Display.
    /// DECIDED (user, 2026-12-24): DKK's list (compare/camp.md CA-10).
    /// </summary>
    public void LeaveDisplay()
    {
        Mode = CampScreenMode.Magic;
        Selection = 3;
    }
    public IReadOnlyList<string> DisplayActions
    {
        get
        {
            var actions = new List<string>();
            if (displayTop + 19 < DisplayEntries.Count)
            {
                actions.Add("Next");
            }
            if (displayTop > 0)
            {
                actions.Add("Prev");
            }
            actions.Add("Exit");
            return actions;
        }
    }
    public int DisplayActionSelection => displayActionSelection;
    public bool IsDisplayHeading(int pageRow)
    {
        var index = displayTop + pageRow;
        return index >= 0 &&
               index < DisplayEntries.Count &&
               DisplayEntries[index].Heading;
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
                Appearance?.Options ?? [],
            CampScreenMode.Display =>
                [],
            CampScreenMode.DropConfirm or CampScreenMode.QuitConfirm =>
                ["Yes", "No"],
            CampScreenMode.ConfirmQuitAfterSave =>
                ["Yes", "No"],
            CampScreenMode.CastSpell =>
                castRows.Select(row =>
                    CastSpellLabel(row.Selection, row.Count))
                    .ToArray(),
            CampScreenMode.CastTarget =>
                Session.Party.Members
                    .Select(member => member.Identity.Name)
                    .ToArray(),
            CampScreenMode.CastCombatOnly =>
            [
                "Yes",
                "No",
            ],
            CampScreenMode.CastFireShield =>
            [
                "Hot",
                "Cold",
            ],
            CampScreenMode.SaveSlot =>
                ["A", "B", "C", "D", "E", "F", "G", "H", "I", "J"],
            CampScreenMode.RestStopConfirm =>
            [
                "Yes",
                "No",
            ],
            CampScreenMode.RestMenu or
                CampScreenMode.Resting =>
            ["Rest", "Days", "Hours", "Mins", "Add", "Subtract", "Exit"],
            CampScreenMode.Memorize or
                CampScreenMode.Scribe =>
                spellEntries.Select(SpellLabel).ToArray(),
                CampScreenMode.MemorizePendingConfirm or
                    CampScreenMode.ScribePendingConfirm or
                    CampScreenMode.ScribeConfirm or
                CampScreenMode.MemorizeConfirm =>
                ["Yes", "No"],
            _ => [],
        };

    public void MoveSelection(int amount)
    {
        if (DismissSaveMessage())
        {
            return;
        }
        if (PendingMenu is { } pendingList)
        {
            for (var step = 0; step < Math.Abs(amount); step++)
            {
                pendingList.MoveLine(down: amount > 0);
            }
            return;
        }
        if (Mode == CampScreenMode.Icon && Appearance is not null)
        {
            Appearance.MoveSelection(amount);
            return;
        }
        if (Mode == CampScreenMode.Resting)
        {
            if (pendingFix is null)
            {
                queuedRestInputs.Add((
                    amount < 0
                        ? RestInputKind.Left
                        : RestInputKind.Right,
                    '\0'));
            }
            return;
        }
        if (Mode == CampScreenMode.RestMenu)
        {
            MoveRestAction(amount);
            return;
        }
        if (Mode == CampScreenMode.View &&
            CharacterView is { } view)
        {
            view.MoveSelection(amount);
            return;
        }
        if (Mode == CampScreenMode.Display)
        {
            MoveDisplaySelection(amount);
            return;
        }
        if (Mode is CampScreenMode.Memorize or CampScreenMode.Scribe &&
            spellMenu is { } spellList)
        {
            for (var step = 0; step < Math.Abs(amount); step++)
            {
                spellList.MoveLine(down: amount > 0);
            }
            Selection = SpellListIndex(spellList, spellList.Selection);
            return;
        }
        if (Mode == CampScreenMode.CastSpell && castMenu is { } list)
        {
            // MenuVertical: Up and Down move one line at a time,
            // wrapping within the page and skipping headings.
            for (var step = 0; step < Math.Abs(amount); step++)
            {
                list.MoveLine(down: amount > 0);
            }
            Selection = CastSpellIndex(list.Selection);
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
        if (PendingMenu is not null)
        {
            // Letters go to the list's command row (Type), not the
            // prompt behind it.
            return false;
        }
        if (Mode == CampScreenMode.Display)
        {
            if (char.ToUpperInvariant(value) == 'N')
            {
                MoveDisplayPage(1);
                return true;
            }
            if (char.ToUpperInvariant(value) == 'P')
            {
                MoveDisplayPage(-1);
                return true;
            }
            if (char.ToUpperInvariant(value) == 'E')
            {
                displayActionSelection =
                    DisplayActions.Count - 1;
                Activate();
                return true;
            }
            return false;
        }
        if (Mode == CampScreenMode.Icon && Appearance is not null)
        {
            Appearance.Type(value);
            FinishAppearance();
            return true;
        }
        if (Mode == CampScreenMode.CastTarget)
        {
            // charhlp.pas:SelectChar lines 1699 and 1726-1728: 'S'
            // keeps the highlighted member, 'E' (allowExit) gives nil.
            var action = char.ToUpperInvariant(value) switch
            {
                'S' => 0,
                'E' => 1,
                _ => -1,
            };
            if (action < 0)
            {
                return false;
            }
            castTargetActionSelection = action;
            Activate();
            return true;
        }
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
        if (PendingMenu is not null)
        {
            ActivatePendingList();
            return;
        }
        if (Mode == CampScreenMode.Icon && Appearance is not null)
        {
            Appearance.Activate();
            FinishAppearance();
            return;
        }
        if (Mode == CampScreenMode.Resting)
        {
            if (pendingFix is null)
            {
                queuedRestInputs.Add((RestInputKind.Enter, '\0'));
            }
            return;
        }
        if (Mode == CampScreenMode.RestStopConfirm)
        {
            ActivateRestStopConfirm();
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
        if (Mode == CampScreenMode.Display)
        {
            if (DisplayActions[displayActionSelection] == "Next")
            {
                MoveDisplayPage(1);
                return;
            }
            if (DisplayActions[displayActionSelection] == "Prev")
            {
                MoveDisplayPage(-1);
                return;
            }
            Mode = CampScreenMode.Magic;
            Selection = 3;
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
        if (Mode == CampScreenMode.CastSpell)
        {
            ActivateCastSpell();
            return;
        }
        if (Mode == CampScreenMode.CastTarget)
        {
            ActivateCastTarget();
            return;
        }
        if (Mode == CampScreenMode.CastCombatOnly)
        {
            ActivateCastCombatOnly();
            return;
        }
        if (Mode == CampScreenMode.CastFireShield)
        {
            ActivateCastFireShield();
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
        if (Mode == CampScreenMode.Memorize)
        {
            ActivateMemorize();
            return;
        }
        if (Mode is CampScreenMode.MemorizePendingConfirm or
            CampScreenMode.MemorizeConfirm)
        {
            ActivateMemorizeConfirmation();
            return;
        }
        if (Mode == CampScreenMode.RestMenu)
        {
            ExecuteRestMenu(restActionSelection);
            return;
        }
        if (Mode is CampScreenMode.ScribePendingConfirm or
            CampScreenMode.ScribeConfirm)
        {
            ActivateScribeConfirmation();
            return;
        }
        if (Mode == CampScreenMode.Scribe)
        {
            ActivateScribe();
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
        if (PendingMenu is not null)
        {
            // menucore.pas:707-713: Escape leaves MenuVertical.
            LeavePendingList();
            return;
        }
        if (Mode == CampScreenMode.Icon && Appearance is not null)
        {
            Appearance.Cancel();
            return;
        }
        if (Mode == CampScreenMode.Resting)
        {
            InterruptRest();
            return;
        }
        if (Mode == CampScreenMode.RestStopConfirm)
        {
            return;
        }
        if (Mode == CampScreenMode.RestMenu)
        {
            restProcess!.Stop();
            FinishRest();
            return;
        }
        if (Mode is CampScreenMode.MemorizePendingConfirm or
            CampScreenMode.MemorizeConfirm)
        {
            return;
        }
        if (Mode == CampScreenMode.Memorize)
        {
            LoadPendingMemorization(Session.Party.Current!);
            if (spellEntries.Count > 0)
            {
                Mode = CampScreenMode.MemorizeConfirm;
                Selection = 0;
                Status = "Memorize these spells?";
            }
            else
            {
                Mode = CampScreenMode.Magic;
                Selection = 1;
                spellEntries = [];
                spellRows = [];
                Status = string.Empty;
            }
            return;
        }
        if (Mode == CampScreenMode.Scribe)
        {
            spellEntries = PendingScribeEntries(
                Session.Party.Current!);
            if (spellEntries.Count > 0)
            {
                Mode = CampScreenMode.ScribeConfirm;
                Selection = 0;
                Status = "Scribe these spells?";
                spellRows = BuildSpellRows(
                    Session.Party.Current!,
                    spellEntries);
            }
            else
            {
                Mode = CampScreenMode.Magic;
                Selection = 2;
                ClearSpellSelection();
            }
            return;
        }
        if (Mode == CampScreenMode.CastTarget)
        {
            CancelCastTarget();
            return;
        }
        if (itemUseView is not null &&
            Mode is CampScreenMode.CastSpell or
                CampScreenMode.CastCombatOnly or
                CampScreenMode.CastFireShield)
        {
            // UseItem leaves done False when the cast is abandoned, and
            // the item menu is shown again with no message
            // (viewchar.pas:774-775, magic.pas:974-975).
            ReturnToItemUseView(null);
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
                CampScreenMode.MemorizePendingConfirm or
                    CampScreenMode.MemorizeConfirm =>
                    (CampScreenMode.Magic, 1),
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
        if (PendingMenu is not null)
        {
            var key = char.ToUpperInvariant(value);
            if (key is 'N' or 'P')
            {
                // menucore.pas:703-705: N and P turn pages whether or
                // not Next and Prev are offered; MovePage clamps.
                TurnPendingPage(down: key == 'N');
            }
            else if (pendingCommands?.TrySelect(key) == true)
            {
                ActivatePendingList();
            }
            return;
        }
        if (Mode == CampScreenMode.Icon && Appearance is not null)
        {
            Appearance.Type(value);
            FinishAppearance();
            return;
        }
        if (Mode == CampScreenMode.Resting)
        {
            if (pendingFix is null)
            {
                queuedRestInputs.Add((RestInputKind.Character, value));
            }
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
        else if (Mode is CampScreenMode.Memorize or CampScreenMode.Scribe)
        {
            var normalized = char.ToUpperInvariant(value);
            if (normalized is 'N' or 'P')
            {
                // menucore.pas:703-705: N and P turn pages whether or not
                // Next and Prev are offered; MovePage clamps.
                TurnSpellPage(down: normalized == 'N');
            }
            else if (spellCommands?.TrySelect(normalized) == true)
            {
                Activate();
            }
        }
        else if (Mode == CampScreenMode.CastSpell)
        {
            var normalized = char.ToUpperInvariant(value);
            if (normalized is 'N' or 'P')
            {
                // menucore.pas:703-705: N and P turn pages whether or not
                // Next and Prev are offered; MovePage clamps.
                TurnCastPage(down: normalized == 'N');
            }
            else if (castCommands?.TrySelect(normalized) == true)
            {
                Activate();
            }
        }
        else if (Mode == CampScreenMode.RestMenu)
        {
            var normalized = char.ToUpperInvariant(value);
            switch (normalized)
            {
                case '4':
                    MoveRestAction(-1);
                    break;
                case '6':
                    MoveRestAction(1);
                    break;
                case '8':
                    AddRestTime();
                    break;
                case '2':
                    SubtractRestTime();
                    break;
                default:
                    var option = "RDHMASE".IndexOf(
                        normalized,
                        StringComparison.Ordinal);
                    if (option >= 0)
                    {
                        restActionSelection = option;
                        ExecuteRestMenu(option);
                    }
                    break;
            }
        }
        else if (Mode == CampScreenMode.RestStopConfirm)
        {
            switch (char.ToUpperInvariant(value))
            {
                case '4':
                    MoveSelection(-1);
                    break;
                case '6':
                    MoveSelection(1);
                    break;
                case 'Y':
                    Selection = 0;
                    ActivateRestStopConfirm();
                    break;
                case 'N':
                    Selection = 1;
                    ActivateRestStopConfirm();
                    break;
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

    public void MoveDisplayAction(int amount)
    {
        if (Mode != CampScreenMode.Display ||
            DisplayActions.Count == 0)
        {
            return;
        }
        displayActionSelection = SelectionCursor.Move(
            displayActionSelection,
            amount,
            DisplayActions.Count);
    }

    public void MoveDisplayPage(int direction)
    {
        if (PendingMenu is { } pendingList)
        {
            if (Math.Sign(direction) != 0 &&
                (direction > 0
                    ? pendingList.HasNextPage
                    : pendingList.HasPreviousPage))
            {
                TurnPendingPage(down: direction > 0);
            }
            return;
        }
        if (Mode is CampScreenMode.Memorize or CampScreenMode.Scribe &&
            Math.Sign(direction) != 0)
        {
            if (spellMenu is { } spellList &&
                (direction > 0
                    ? spellList.HasNextPage
                    : spellList.HasPreviousPage))
            {
                TurnSpellPage(down: direction > 0);
            }
            return;
        }
        if (Mode == CampScreenMode.CastSpell &&
            Math.Sign(direction) != 0)
        {
            // menucore.pas:700-701: Page Up and Page Down turn a page
            // only when Prev or Next is offered.
            var list = castMenu;
            if (list is not null &&
                (direction > 0 ? list.HasNextPage : list.HasPreviousPage))
            {
                TurnCastPage(down: direction > 0);
            }
            return;
        }
        if (Mode != CampScreenMode.Display ||
            Math.Sign(direction) == 0)
        {
            return;
        }
        var oldTop = displayTop;
        var relativeSelection = Selection - displayTop;
        displayTop = Math.Clamp(
            displayTop + Math.Sign(direction) * 19,
            0,
            Math.Max(0, DisplayEntries.Count - 19));
        if (displayTop == oldTop)
        {
            return;
        }
        Selection = Math.Min(
            displayTop + relativeSelection,
            DisplayEntries.Count - 1);
        MovePastDisplayHeading(
            Math.Sign(direction));
        displayActionSelection = 0;
    }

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
                displayTop = 0;
                // SOURCE DEFECT: camp.pas:687-691 heads the list with a
                // blank non-title node, and menucore.pas:586-594 starts the
                // highlight on it, drawing a stray white block at the top of
                // the page. Fixed at the user's request: the highlight starts
                // on the first row after the blank node that is not a name.
                Selection = 1;
                MovePastDisplayHeading(1);
                displayActionSelection = 0;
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
                BeginMemorize();
                return;
            case CampCommand.Scribe:
                BeginScribe();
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
                Appearance = new(appearanceTarget);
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

    private void FinishAppearance()
    {
        if (Appearance?.Completed != true)
        {
            return;
        }
        Appearance = null;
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

    private void BeginCast(
        bool clearLastTarget = true,
        bool keepPosition = false)
    {
        // camp.pas:287-305: menuIndex is kept between the passes of
        // NoncombatCastMenu, and so is the page top (firstVisibleIndex);
        // the first pass starts at idx -1, which SpellSelection makes 0.
        var kept = keepPosition && castMenu is { } previous
            ? (previous.Selection, previous.FirstVisible)
            : (0, 0);
        var character = Session.Party.Current;
        if (character is null)
        {
            Status = "The party has no current character.";
            return;
        }
        var policy = SpellActivityPolicy.Check(
            character,
            SpellActivity.Cast,
            AntiMagicArea);
        if (!policy.Allowed)
        {
            // PORT DEFECT: in camp, camp.pas:277 prints the reason with
            // PrintCreatureMessage (name, text, PauseOnly); the camp menu
            // shows it as a status line instead. The map's cast hands it
            // to the map as a creature message.
            Status = $"Cannot cast: {policy.FailureReason}";
            if (MapCommand == CampMapCommand.Cast)
            {
                // camp.pas:293, 277: CanDoSpellActivity(1) prints the
                // reason and NoncombatCastMenu returns.
                EndMapCommand(policy.FailureReason);
            }
            return;
        }

        castEntries = new SpellCastSelectionBuilder()
            .Build(character, inCombat: false)
            .Where(entry =>
                entry.Source.Kind ==
                    SpellCastSourceKind.Memorized)
            .ToArray();
        if (castEntries.Count == 0)
        {
            ClearCastList();
            // PORT DEFECT: in camp, camp.pas:304 prints 'has no spells
            // memorized' with PrintCreatureMessage; the camp menu shows
            // a status line instead.
            Status = "No spells are available to cast.";
            if (MapCommand == CampMapCommand.Cast)
            {
                // camp.pas:300-305: SpellMenu returns 0 with notEmpty
                // False, on the first pass or after the last spell is
                // cast, and 'has no spells memorized' is printed.
                EndMapCommand("has no spells memorized");
            }
            // camp.pas:294-305: the loop ends once SpellMenu has nothing
            // to list, so the empty list must not stay on screen.
            if (Mode == CampScreenMode.CastSpell ||
                Mode == CampScreenMode.CastTarget ||
                Mode == CampScreenMode.CastFireShield ||
                Mode == CampScreenMode.CastCombatOnly)
            {
                Mode = CampScreenMode.Magic;
                Selection = 0;
            }
            return;
        }

        castRows = castEntries
            .GroupBy(entry => entry.Spell)
            .OrderBy(group =>
                SpellDefinition(group.Key).Level)
            .Select(group => (
                Selection: group.First(),
                Count: checked((byte)group.Count())))
            .ToArray();
        castEntries = castRows
            .Select(row => row.Selection)
            .ToArray();
        if (clearLastTarget)
        {
            castTargets.ClearLastTarget();
        }
        selectedCast = null;
        OpenCastMenu(kept.Item1, kept.Item2);
        Mode = CampScreenMode.CastSpell;
        // The source prints nothing here: 'Choose Spell: ' on row 24 is the
        // only prompt (magic.pas:514).
        Status = string.Empty;
        MapCommandRedraw = true;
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
        if (!copyProtection.Succeeded)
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

    private void BeginFix()
    {
        // camp.pas:969-1130 CampFixMenu (shared rules: CampFixRules). The source prints no summary line.
        var plan = new CampFixPlan(
            Session.Party,
            random,
            () =>
            {
                var saved = Session.RestTime.Snapshot();
                return () => Session.RestTime.Restore(saved);
            });
        if (!plan.Begin(AntiMagicArea))
        {
            return;
        }

        pendingFix = plan;
        fixStage = 1;
        StartFixRest();
    }

    private void StartFixRest()
    {
        var plan = pendingFix!;
        Session.RestTime.SetHoursAndMinutes(plan.RestMinutes);
        restReturnMode = CampScreenMode.Commands;
        restActionSelection = Selection;
        restProcess = new(
            Session,
            spellPreparation,
            random,
            interactive: false,
            memorizeSpells: false);
        restMenuCleared = true;
        restEvents.Clear();
        queuedRestInputs.Clear();
        RestMessage = null;
        RestTimeDisplay = null;
        CampEntryMessageVisible = false;
        Mode = CampScreenMode.Resting;
        Status = string.Empty;
    }

    private void ShowFixMessages(CampFixPlan plan)
    {
        CastMessages =
        [
            .. plan.Messages.Select(m => (false, m.Who.Identity.Name, m.Text, string.Empty, (string?)null)),
        ];
        CastMessageIndex = 0;
        plan.ClearMessages();
    }

    private void BeginRest()
    {
        restReturnMode = Mode == CampScreenMode.Magic
            ? CampScreenMode.Magic
            : CampScreenMode.Commands;
        restActionSelection = Mode == CampScreenMode.Magic
            ? Selection
            : 0;
        restProcess = CampRestProcess.BeginSpellPreparation(
            Session,
            spellPreparation,
            random);
        restField = RestTimeField.Minutes;
        restMenuCleared = false;
        restEvents.Clear();
        queuedRestInputs.Clear();
        RestMessage = null;
        CampEntryMessageVisible = false;
        DisplayRestTime(restField);
        Mode = CampScreenMode.RestMenu;
        Selection = 0;
        Status = string.Empty;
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

    /// <summary>True while the Rest menu (Rest Days Hours Mins Add Subtract Exit) is up on the shared horizontal menu.</summary>
    public bool SharedRestMenu => Mode == CampScreenMode.RestMenu;

    /// <summary>True while the shared Stop resting? question is up: the rest time stays on row 17 above it.</summary>
    public bool SharedRestStop => Mode == CampScreenMode.RestStopConfirm;

    /// <summary>The shared Rest menu chose Rest or Exit.</summary>
    public void ChooseRest(CampRestChoice outcome)
    {
        if (outcome == CampRestChoice.Rest)
        {
            DisplayRestTime(null);
            ExecuteRestMenu(0);
        }
        else if (outcome == CampRestChoice.Exit)
        {
            ExecuteRestMenu(6);
        }
    }

    public void MoveRestAction(int amount)
    {
        if (Mode == CampScreenMode.RestMenu)
        {
            restActionSelection = SelectionCursor.Move(
                restActionSelection,
                amount,
                Options.Count);
        }
    }

    public void AddRestTime()
    {
        if (Mode == CampScreenMode.RestMenu)
        {
            ExecuteRestMenu(4);
        }
    }

    public void SubtractRestTime()
    {
        if (Mode == CampScreenMode.RestMenu)
        {
            ExecuteRestMenu(5);
        }
    }

    private void ExecuteRestMenu(int option)
    {
        switch (option)
        {
            case 0:
                Mode = CampScreenMode.Resting;
                return;
            case 1:
                restField = RestTimeField.Days;
                break;
            case 2:
                restField = RestTimeField.Hours;
                break;
            case 3:
                restField = RestTimeField.Minutes;
                break;
            case 4:
                Session.RestTime.Add(restField);
                break;
            case 5:
                Session.RestTime.Subtract(restField);
                break;
            case 6:
                restProcess!.Stop();
                FinishRest();
                return;
            default:
                throw new InvalidOperationException(
                    $"Unknown rest menu option {option}.");
        }
        DisplayRestTime(restField);
    }

    private void DisplayGameSpeed() =>
        Status = $"Game Speed = {Session.Options.GameDelay} " +
            "(0=fastest 9=slowest)";

    private void DisplayRestTime(RestTimeField? highlight) =>
        RestTimeDisplay = new(
            Session.RestTime.DaysText,
            Session.RestTime.HoursText,
            Session.RestTime.MinutesText,
            highlight);

    private void PromptStopResting()
    {
        DisplayRestTime(null);
        Mode = CampScreenMode.RestStopConfirm;
        Selection = 1;
        var inputs = queuedRestInputs.ToArray();
        queuedRestInputs.Clear();
        foreach (var (kind, character) in inputs)
        {
            if (Mode != CampScreenMode.RestStopConfirm)
            {
                break;
            }
            switch (kind)
            {
                case RestInputKind.Left:
                    MoveSelection(-1);
                    break;
                case RestInputKind.Right:
                    MoveSelection(1);
                    break;
                case RestInputKind.Enter:
                    ActivateRestStopConfirm();
                    break;
                case RestInputKind.Character:
                    Type(character);
                    break;
            }
        }
    }

    private void ActivateRestStopConfirm()
    {
        restActionSelection = Selection;
        if (Selection == 0)
        {
            restProcess!.Stop();
            FinishRest();
            return;
        }
        // gametime.pas:526: No runs ClearBottomLine; the host draws
        // row 24 blank while restMenuCleared (BottomLine.Clear).
        restMenuCleared = true;
        queuedRestInputs.Clear();
        Mode = CampScreenMode.Resting;
    }

    private void PresentRestEvents()
    {
        while (restEvents.Count > 0)
        {
            var restEvent = restEvents.Dequeue();
            if (restEvent.Kind ==
                CampRestEventKind.RestTimeDisplayed)
            {
                DisplayRestTime(null);
                continue;
            }
            RestMessage = FormatRestMessage(restEvent);
            return;
        }
        if (restProcess is { Active: false })
        {
            FinishRest();
        }
    }

    private CampRestMessage FormatRestMessage(
        CampRestEvent restEvent)
    {
        switch (restEvent.Kind)
        {
            case CampRestEventKind.PartyHealed:
                return new(
                    CampRestMessageKind.PartyHealed,
                    "The Whole Party Is Healed");
            case CampRestEventKind.Interrupted:
                return new(
                    CampRestMessageKind.Interrupted,
                    "Your repose is suddenly interrupted!");
            case CampRestEventKind.SpellCompleted:
                var completion = restEvent.Completion ??
                    throw new InvalidOperationException(
                        "A completed spell requires its details.");
                var character = Session.Party.Members.Single(
                    member =>
                        member.Identity.Id == completion.Character);
                return new(
                    CampRestMessageKind.SpellCompleted,
                    completion.Scribed
                        ? "has scribed"
                        : "has memorized",
                    character.Identity.Name,
                    !character.InPlay,
                    KnownSpellDefinitions.All[
                            completion.Spell.ChampionsNumber - 1]
                        .Name,
                    CharacterReadyToTrain:
                        CharacterTrainingService.IsReadyToTrain(character));
            case CampRestEventKind.CreatureMessage:
                // An effect handler's PrintCreatureMessage
                // (charhlp.pas:973-994) as an effect times out during the
                // rest; shown for the same game-delay pause.
                var message = restEvent.Message ??
                    throw new InvalidOperationException(
                        "A creature message requires its text.");
                if (message.Kind == CreatureMessageKind.BottomLine)
                {
                    return new(CampRestMessageKind.BottomLine, message.Text);
                }
                if (message.Kind == CreatureMessageKind.Sound)
                {
                    // The kill message stays in the window while the sound
                    // plays and the game pauses (fxengine.pas:247, 256-259).
                    return (lastRestCreatureMessage ??
                            new(CampRestMessageKind.CreatureMessage, string.Empty)) with
                    {
                        Kind = CampRestMessageKind.Sound,
                        Sound = message.Sound,
                    };
                }
                var member = Session.Party.Members.FirstOrDefault(
                    candidate =>
                        candidate.Identity.Id == message.Character);
                lastRestCreatureMessage = new(
                    CampRestMessageKind.CreatureMessage,
                    message.Text,
                    member?.Identity.Name ?? string.Empty,
                    !message.InPlay,
                    CharacterReadyToTrain: member is not null &&
                        CharacterTrainingService.IsReadyToTrain(member));
                return lastRestCreatureMessage;
            default:
                throw new InvalidOperationException(
                    $"Rest event {restEvent.Kind} has no message.");
        }
    }

    private void FinishRest()
    {
        var process = restProcess ??
            throw new InvalidOperationException(
                "No rest is in progress.");
        if (pendingFix is { } plan)
        {
            if (process.Interrupted)
            {
                pendingFix = null;
            }
            else if (fixStage == 1)
            {
                plan.FinishHealingRest();
                PrintPositionAndTime();
                fixStage = 2;
                ShowFixMessages(plan);
                if (CastMessages.Count == 0)
                {
                    StartFixRest();
                    return;
                }

                afterCastMessages = StartFixRest;
            }
            else
            {
                plan.FinishCureRest();
                PrintPositionAndTime();
                ShowFixMessages(plan);
                pendingFix = null;
            }

            Status = string.Empty;
        }
        else
        {
            process.CompleteSpellPreparation();
            // camp.pas:429-430: after clearing the rest time,
            // RestForSpellPrep redraws the line whether or not the rest
            // was interrupted.
            PrintPositionAndTime();
            Status = string.Empty;
        }

        restProcess = null;
        restEvents.Clear();
        queuedRestInputs.Clear();
        RestMessage = null;
        RestTimeDisplay = null;
        TextInput = string.Empty;
        Mode = restReturnMode;
        Selection = restActionSelection < Options.Count
            ? restActionSelection
            : 0;
        if (process.Interrupted)
        {
            RestInterrupted = true;
            Session.Exit();
        }
    }

    private void ActivateCastSpell()
    {
        // menucore.pas:703-716: N and P turn the page and the menu runs
        // again; E (or Exit) ends it with NONE.
        switch (castCommands?.SelectedHotkey)
        {
            case 'N':
                TurnCastPage(down: true);
                return;
            case 'P':
                TurnCastPage(down: false);
                return;
        }
        var exitSelected = castCommands?.SelectedHotkey == 'E';
        if (exitSelected && itemUseView is not null)
        {
            ReturnToItemUseView(null);
            return;
        }
        if (exitSelected)
        {
            Mode = CampScreenMode.Magic;
            Selection = 0;
            ClearCastList();
            return;
        }
        selectedCast = castEntries[Selection];
        var definition = SpellDefinition(selectedCast.Spell);
        if (itemUseView is not null &&
            selectedCast.Source.Item is { } scroll &&
            ScrollCastingRules.IsReadable(scroll))
        {
            // viewchar.pas:796-804 UseItem: the class/thief check comes
            // after SpellMenu and before CastSpell, so a failed read
            // prints "oops!" before any prompt or target pick.
            if (!ScrollCastingRules.CanUse(
                    Session.Party.Current!,
                    random))
            {
                CastMessages =
                [
                    (false,
                     Session.Party.Current!.Identity.Name,
                     "oops!",
                     string.Empty,
                     null),
                ];
                CastMessageIndex = 0;
                ReturnToItemUseView(null);
                return;
            }
            itemUseScrollReadChecked = true;
        }
        if (definition.Targeting == 0)
        {
            // magic.pas:922-930: YesNoMenu sets horizontalChoice 2, so
            // No is highlighted first (menucore.pas:747). The prompt
            // text is CombatOnlyPrompt.
            Mode = CampScreenMode.CastCombatOnly;
            Selection = 1;
            Status = string.Empty;
            return;
        }

        PrepareCastTarget(definition);
    }

    private void PrepareCastTarget(SpellDefinition definition)
    {
        if (definition.Targeting == 2)
        {
            // magic.pas:888-890: DisplayNoncombatInterface redraws the
            // camp screen (charhlp.pas:1538-1543), then SelectChar picks
            // from the roster starting on lastTarget. The prompt is on
            // the bottom line (CastTargetQuery), not in the status.
            Mode = CampScreenMode.CastTarget;
            Selection = SelectedCastTargetIndex();
            castTargetActionSelection = 0;
            Status = string.Empty;
            return;
        }

        var targets = castTargets.Select(Session.Party, definition);
        if (definition.Id.ChampionsNumber == 85 &&
            Session.Party.Current!.Runtime.QuickFight == 0)
        {
            Mode = CampScreenMode.CastFireShield;
            Selection = 0;
            Status = string.Empty;
            fireShieldAbortAsked = false;
            return;
        }

        ExecuteCast(
            targets.Targets,
            definition.Id);
    }

    private void ActivateCastTarget()
    {
        if (castTargetActionSelection == 1)
        {
            CancelCastTarget();
            return;
        }
        var selection = castTargets.Select(
            Session.Party,
            SpellDefinition(selectedCast!.Spell),
            Session.Party.Members[Selection]);
        ExecuteCast(
            selection.Targets,
            selectedCast.Spell);
    }

    /// <summary>
    /// charhlp.pas:SelectChar lines 1726-1728: Exit or Escape (key 0,
    /// menucore.pas:269-273) leaves the selection nil, so
    /// magic.pas:891-895 sets lastTarget nil and casts nothing. Outside
    /// combat CastSpell then returns (line 968); UseItem leaves done
    /// False and shows the item menu again (viewchar.pas:774-775), and
    /// NoncombatCastMenu shows its spell list again (camp.pas:294-305).
    /// </summary>
    private void CancelCastTarget()
    {
        castTargets.ClearLastTarget();
        if (itemUseView is not null)
        {
            ReturnToItemUseView(null);
            return;
        }
        Mode = CampScreenMode.CastSpell;
        Selection = Math.Max(
            0,
            castEntries.ToList().IndexOf(selectedCast!));
        selectedCast = null;
        Status = string.Empty;
    }

    private void ActivateCastCombatOnly()
    {
        if (Selection != 0)
        {
            // magic.pas:922-930 (DKK 1004-1017): answering No to "Lose it?" or "Use it?" prints nothing; CastSpell only clears the
            // message window. The port used to say "Cast canceled." here, which neither game does. The spell list follows, or the
            // item menu for an item.
            ReturnAfterCast(
                null);
            return;
        }

        var selection = selectedCast!;
        var decision = selection.Source.Kind ==
            SpellCastSourceKind.Memorized
            ? new CampCastDecision(LoseCombatOnlySpell: true)
            : new CampCastDecision(AcceptCombatOnlyItem: true);
        ExecuteCast(
            [Session.Party.Current!],
            selection.Spell,
            decision);
    }

    private bool fireShieldAbortAsked;

    /// <summary>True while the camp's Fire Shield asks Hot or Cold on the shared horizontal menu ("Flame type: ", words "Hot Cold").</summary>
    public bool SharedFlame =>
        Mode == CampScreenMode.CastFireShield && itemUseView is null && !fireShieldAbortAsked;

    /// <summary>
    /// The shared flame menu's answer: 0 Hot, 1 Cold; null for Escape or any other key, which asks "Abort spell? " (magic.pas:2182-2203,
    /// DKK 2407-2430).
    /// </summary>
    public void ChooseFlame(int? flame)
    {
        if (flame is null)
        {
            fireShieldAbortAsked = true;
            return;
        }
        Selection = flame.Value;
        Activate();
    }

    private void ActivateCastFireShield()
    {
        if (fireShieldAbortAsked)
        {
            // Yes ends the spell with nothing cast, and the spell is gone; No asks the flame again.
            fireShieldAbortAsked = false;
            if (Selection == 0)
            {
                ExecuteCast([Session.Party.Current!], selectedCast!.Spell, new CampCastDecision(AbortFireShield: true));
            }
            return;
        }
        var selection = selectedCast!;
        var caster = Session.Party.Current!;
        ExecuteCast(
            [caster],
            selection.Spell,
            new CampCastDecision(FireShieldHot: Selection == 0));
    }

    private void ExecuteCast(
        IReadOnlyList<Character> targets,
        SpellId spell,
        CampCastDecision? decision = null)
    {
        decision ??= new();
        if (itemUseScrollReadChecked)
        {
            decision = decision with { ScrollReadChecked = true };
        }
        var result = cast.Execute(
            Session.Party.Current!,
            targets,
            spell,
            selectedCast!.Source,
            decision);
        CastMessages = FormatCastMessages(
            result.PresentationEvents ?? []);
        CastMessageIndex = 0;
        if (itemUseView is not null)
        {
            ReturnToItemUseView(ItemUseCastStatus(result));
            return;
        }
        // magic.pas:941-985 CastSpell prints no summary after a cast: the
        // "casts" line and the spell's creature messages are all.
        // The camp's own Cast list holds memorized spells only, so a combat-only item is never accepted here (that is View > Items, above),
        // and the port printed a message for it that neither game has. Only a failure the source cannot produce keeps a status.
        var status = result.Succeeded
                ? null
                : result.FailureReason ?? "The spell could not be cast.";
        ReturnAfterCast(status);
    }

    /// <summary>
    /// viewchar.pas:UseItem (lines 760-817) and magic.pas:CastSpell
    /// print no bottom-line message when an item use ends: the spell's
    /// own creature messages are all that show. A failed scroll read
    /// prints "&lt;name&gt; oops!" (line 804). Only failures the source
    /// cannot produce (e.g. a missing handler) keep a status.
    /// </summary>
    private string? ItemUseCastStatus(CampCastResult result)
    {
        if (result.ScrollReadFailed)
        {
            CastMessages =
            [
                (false,
                 Session.Party.Current!.Identity.Name,
                 "oops!",
                 string.Empty,
                 null),
            ];
            return null;
        }
        return result.Succeeded ||
            result.CombatOnlyItemAccepted ||
            result.PresentationEvents is { Count: > 0 }
                ? null
                : result.FailureReason;
    }

    private IReadOnlyList<(
        bool Cast,
        string Character,
        string Detail,
        string Spell,
        string? Item)> FormatCastMessages(
            IReadOnlyList<SpellPresentationEvent> events) =>
        NoncombatCastMessages.Format(events, Session.Party.Members);

    private int SelectedCastTargetIndex()
    {
        var remembered = castTargets.LastTargetId;
        if (remembered is null)
        {
            return Session.Party.Members
                .ToList()
                .IndexOf(Session.Party.Current!);
        }

        for (var index = 0;
             index < Session.Party.Members.Count;
             index++)
        {
            if (Session.Party.Members[index].Identity.Id == remembered)
            {
                return index;
            }
        }

        return 0;
    }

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
        itemUseScrollReadChecked = false;
        castEntries = entries;
        castRows = entries
            .Select(entry => (Selection: entry, Count: (byte)1))
            .ToArray();
        selectedCast = null;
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
        OpenCastMenu(0, 0);
        Mode = CampScreenMode.CastSpell;
    }

    private void ReturnToItemUseView(string? status)
    {
        var view = itemUseView!;
        itemUseView = null;
        itemUseScrollReadChecked = false;
        selectedCast = null;
        ClearCastList();
        CharacterView = view;
        Mode = CampScreenMode.View;
        Selection = 0;
        Status = string.Empty;
        view.CompleteItemUse(status);
    }

    private void ReturnAfterCast(string? status)
    {
        if (itemUseView is not null)
        {
            ReturnToItemUseView(status);
            return;
        }
        selectedCast = null;
        BeginCast(clearLastTarget: false, keepPosition: true);
        Status = status ?? string.Empty;
    }

    /// <summary>
    /// menucore.pas:MenuVertical over a Memorize or Scribe list
    /// (lines 640-731): <see cref="spellRows"/> as members, level headings
    /// as labels, in a window of <paramref name="windowRows"/> rows with
    /// <paramref name="command"/>, Next, Prev and Exit. With
    /// <paramref name="keepPosition"/> idx and the page top of the last
    /// pass carry over (camp.pas:483, 547: menuIndex); a shorter list
    /// keeps idx inside it, as the Inc(idx) and MoveLine(False) at lines
    /// 668-669 do.
    /// </summary>
    private void OpenSpellMenu(
        int windowRows,
        string command,
        bool keepPosition)
    {
        var members = spellRows
            .Select(SpellMenuMembers.From)
            .ToArray();
        var (selection, first) = keepPosition && spellMenu is { } last
            ? (last.Selection, last.FirstVisible)
            : (0, 0);
        spellMenu = new LabeledVerticalMenu(
            members,
            windowRows,
            commands: command,
            selection: Math.Min(selection, members.Length - 1),
            firstVisible: first);
        spellCommands = new HorizontalMenuSession(spellMenu.CommandText);
        Selection = SpellListIndex(spellMenu, spellMenu.Selection);
    }

    private static int SpellListIndex(
        LabeledVerticalMenu list,
        int member) =>
        list.Members.Take(member).Count(m => !m.IsLabel);

    private void TurnSpellPage(bool down)
    {
        var list = spellMenu!;
        list.MovePage(down);
        Selection = SpellListIndex(list, list.Selection);
        var choice = spellCommands!.Selection;
        spellCommands = new HorizontalMenuSession(list.CommandText);
        spellCommands.Select(
            choice < spellCommands.Options.Count ? choice : 0);
    }

    private void ClearCastList()
    {
        castEntries = [];
        castRows = [];
        castMenu = null;
        castCommands = null;
    }

    /// <summary>
    /// menucore.pas:MenuVertical over the camp cast list (lines 640-731):
    /// each level under its heading, the spells two spaces in with their
    /// (n) repeat counts, in a window of <see cref="CastMenuRows"/> rows.
    /// <paramref name="selection"/> and <paramref name="firstVisible"/> are
    /// idx and firstVisibleIndex from the last pass; a spell cast since
    /// may have shortened the list, so idx is kept within it (the Inc(idx)
    /// and MoveLine(False) at lines 668-669 bring it back to the last
    /// member).
    /// </summary>
    private void OpenCastMenu(int selection, int firstVisible)
    {
        var members = new List<LabeledVerticalMenuMember>();
        byte? lastLevel = null;
        foreach (var (entry, count) in castRows)
        {
            var level = SpellDefinition(entry.Spell).Level;
            if (lastLevel != level)
            {
                members.Add(new(
                    SpellMenuRow.Header(level).LevelName,
                    IsLabel: true));
                lastLevel = level;
            }
            members.Add(new(
                "  " + CastSpellLabel(entry, count),
                IsLabel: false));
        }
        castMenu = new LabeledVerticalMenu(
            members,
            CastMenuRows,
            commands: "Cast",
            selection: Math.Min(selection, members.Count - 1),
            firstVisible: firstVisible);
        castCommands = new HorizontalMenuSession(castMenu.CommandText);
        Selection = CastSpellIndex(castMenu.Selection);
    }

    /// <summary>
    /// magic.pas:SpellSelection lines 524-531: the spell under member
    /// <paramref name="member"/> is the count of non-heading members
    /// before it.
    /// </summary>
    private int CastSpellIndex(int member) =>
        castMenu!.Members.Take(member).Count(m => !m.IsLabel);

    private void TurnCastPage(bool down)
    {
        var list = castMenu!;
        list.MovePage(down);
        Selection = CastSpellIndex(list.Selection);
        // The loop runs MenuHorizontal again over the rebuilt row; the
        // shared highlight stays unless it is past the new options
        // (menucore.pas:209-210).
        var choice = castCommands!.Selection;
        castCommands = new HorizontalMenuSession(list.CommandText);
        castCommands.Select(
            choice < castCommands.Options.Count ? choice : 0);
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
            activity,
            AntiMagicArea);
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
                entry.Spell.ChampionsNumber > 0 &&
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

    private void BeginMemorize()
    {
        var character = Session.Party.Current;
        if (character is null)
        {
            Status = "The party has no current character.";
            return;
        }
        var policy = SpellActivityPolicy.Check(
            character,
            SpellActivity.Memorize,
            AntiMagicArea);
        if (!policy.Allowed)
        {
            Status = $"Cannot memorize: {policy.FailureReason}";
            return;
        }
        LoadPendingMemorization(character);
        if (spellEntries.Count > 0)
        {
            Mode = CampScreenMode.MemorizePendingConfirm;
            Selection = 0;
            Status = "Memorize these spells?";
            return;
        }
        BeginMemorizeSelection();
    }

    // The builder's rows carry each spell's count, shown as " (n)"
    // (magic.pas:662-668); its entries list a repeated spell once.
    private void LoadPendingMemorization(Character character)
    {
        var menu = new SpellMenuListBuilder().Build(
            character,
            SpellMenuMode.PendingMemorization,
            false);
        spellEntries = menu.Entries!;
        spellRows = menu.Rows!;
    }

    private void BeginMemorizeSelection()
    {
        var character = Session.Party.Current!;
        var menu = new SpellMenuListBuilder().Build(
                character,
                SpellMenuMode.KnownNotMemorized,
                false);
        spellEntries = menu.Entries!
            .Where(entry =>
                entry.Spell.ChampionsNumber > 0 &&
                KnownSpellDefinitions.All.Any(
                    definition => definition.Id == entry.Spell))
            .ToArray();
        spellRows = menu.Rows ?? [];
        if (!HasMemorizeSlots(character) || spellEntries.Count == 0)
        {
            Status = $"{character.Identity.Name} cannot memorize any spells.";
            Mode = CampScreenMode.Magic;
            Selection = 1;
            spellEntries = [];
            spellRows = [];
            return;
        }
        OpenSpellMenu(MemorizeMenuRows, "Memorize", keepPosition: false);
        Mode = CampScreenMode.Memorize;
        Status = "Choose a spell to memorize.";
    }

    private bool HasMemorizeSlots(Character character)
    {
        for (var spellClass = 0; spellClass < 4; spellClass++)
        {
            for (var spellLevel = 1; spellLevel <= 5; spellLevel++)
            {
                if (character.SpellSlots.Get(
                        (byte)spellClass,
                        (byte)spellLevel) > 0)
                {
                    return true;
                }
            }
        }
        return MageBonusSpells(character) > 0 ||
            character.Progression.ClassLevels[
                (int)CharacterClass.Cleric] > 0 &&
            DeityRules.GrantsClericSpells(character.Identity.Deity);
    }

    private static IReadOnlyList<SpellMenuRow> BuildSpellRows(
        Character character,
        IReadOnlyList<SpellMenuEntry> entries)
    {
        var level = (byte?)null;
        var rows = new List<SpellMenuRow>();
        foreach (var entry in entries)
        {
            var definition = KnownSpellDefinitions.All[
                entry.Spell.ChampionsNumber - 1];
            if (level != definition.Level)
            {
                level = definition.Level;
                rows.Add(SpellMenuRow.Header(level.Value));
            }
            rows.Add(SpellMenuRow.Spell(entry));
        }
        return rows;
    }

    private void ActivateMemorizeConfirmation()
    {
        if (Selection == 1)
        {
            CampSpellActivities.ResetMemorize(
                Session.Party.Current!);
            if (Mode == CampScreenMode.MemorizePendingConfirm)
            {
                BeginMemorizeSelection();
                return;
            }
        }
        // DECIDED (user, 2026-12-24): keeping the pending spells returns to the Magic menu, as both sources do (CoK camp.pas:463-470,
        // DKK 447-452); the port went back to the camp menu.
        Mode = CampScreenMode.Magic;
        Selection = 1;
        spellEntries = [];
        spellRows = [];
        Status = string.Empty;
    }

    private void ActivateMemorize()
    {
        switch (spellCommands?.SelectedHotkey)
        {
            case 'N':
                TurnSpellPage(down: true);
                return;
            case 'P':
                TurnSpellPage(down: false);
                return;
        }
        if (spellCommands?.SelectedHotkey == 'E')
        {
            LoadPendingMemorization(Session.Party.Current!);
            if (spellEntries.Count > 0)
            {
                Mode = CampScreenMode.MemorizeConfirm;
                Selection = 0;
                Status = "Memorize these spells?";
            }
            else
            {
                Mode = CampScreenMode.Magic;
                Selection = 1;
                spellEntries = [];
                spellRows = [];
            }
            return;
        }
        var result = memorize.Execute(
            Session.Party.Current!,
            spellEntries[Selection].Spell,
            SpellDefinition(spellEntries[Selection].Spell).CastClass ==
                3 &&
            MageBonusSpells(Session.Party.Current!) > 0);
        Status = result.Succeeded
            ? "Memorization started."
            : result.FailureReason ?? "Memorization failed.";
        if (!result.Succeeded)
        {
            return;
        }
        var selectedSpell = spellEntries[Selection].Spell;
        var selectedDefinition = KnownSpellDefinitions.All.Single(
            definition => definition.Id == selectedSpell);
        if (selectedDefinition.CastClass == 2)
        {
            spellEntries = spellEntries
                .Where(entry => entry.Spell != selectedSpell)
                .ToArray();
        }
        // magic.pas:GenerateSpellList, lines 742-745: the next
        // SpellMenu(1, 2) pass lists every known spell the class can cast
        // but a memorized special spell (SpellKnown, lines 440-456); a full
        // level stays listed, and choosing it does nothing unless a
        // magic-user bonus spell remains (camp.pas:488-490). The list is
        // empty only when nothing is left, which ends the choosing
        // (viewchar.pas:1137-1149; camp.pas:484-485).
        if (spellEntries.Count == 0)
        {
            LoadPendingMemorization(Session.Party.Current!);
            Mode = CampScreenMode.MemorizeConfirm;
            Selection = 0;
            Status = "Memorize these spells?";
            return;
        }
        spellRows = BuildSpellRows(
            Session.Party.Current!,
            spellEntries);
        // camp.pas:483: menuIndex and the page top are kept for the next
        // SpellMenu(1, 2) pass; the list is rebuilt around them.
        OpenSpellMenu(MemorizeMenuRows, "Memorize", keepPosition: true);
    }

    /// <summary>Counts spell refusals, so a repeated message is shown again.</summary>
    public int SpellMessageCount { get; private set; }

    private void ActivateScribe()
    {
        switch (spellCommands?.SelectedHotkey)
        {
            case 'N':
                TurnSpellPage(down: true);
                return;
            case 'P':
                TurnSpellPage(down: false);
                return;
        }
        if (spellCommands?.SelectedHotkey == 'E')
        {
            Cancel();
            return;
        }
        var entry = spellEntries[Selection];
        var result = scribe.Execute(
            Session.Party.Current!,
            entry.Spell,
            entry.SourceItem,
            entry.SourceSlot);
        if (!result.Succeeded)
        {
            // Each refusal is shown again, even when its text repeats.
            SpellMessageCount++;
        }
        Status = result.Succeeded
            // The source prints nothing when a spell is marked (camp.pas:546-583).
            ? string.Empty
            : result.FailureReason ?? "Scribing failed.";
        if (!result.Succeeded)
        {
            return;
        }
        // camp.pas:546-583: the next SpellMenu(3, 3) pass rebuilds the
        // list, so the spell just chosen shows its " *". menuIndex keeps
        // the highlight where it was, and only Exit ends the choosing.
        LoadScrollSpells(Session.Party.Current!);
        OpenSpellMenu(ScribeMenuRows, "Scribe", keepPosition: true);
    }

    private void BeginScribe()
    {
        var character = Session.Party.Current!;
        var policy = SpellActivityPolicy.Check(
            character,
            SpellActivity.Scribe,
            AntiMagicArea);
        if (!policy.Allowed)
        {
            Status = $"Cannot scribe: {policy.FailureReason}";
            return;
        }
        spellEntries = PendingScribeEntries(character);
        if (spellEntries.Count > 0)
        {
            Mode = CampScreenMode.ScribePendingConfirm;
            Selection = 0;
            Status = "Scribe these spells?";
            spellRows = BuildSpellRows(character, spellEntries);
            return;
        }
        BeginScribeSelection();
    }

    private IReadOnlyList<SpellMenuEntry> PendingScribeEntries(
        Character character) =>
        new SpellMenuListBuilder()
            .Build(
                character,
                SpellMenuMode.PendingScribing,
                false)
            .Entries ?? [];

    private void BeginScribeSelection()
    {
        var character = Session.Party.Current!;
        LoadScrollSpells(character);
        if (spellEntries.Count == 0)
        {
            Status =
                $"{character.Identity.Name} has no copyable scrolls.";
            Mode = CampScreenMode.Magic;
            Selection = 2;
            return;
        }
        OpenSpellMenu(ScribeMenuRows, "Scribe", keepPosition: false);
        Mode = CampScreenMode.Scribe;
        // The source prints nothing here (camp.pas:520-602); the list and its words are the whole screen.
        Status = string.Empty;
    }

    private void LoadScrollSpells(Character character)
    {
        var menu = new SpellMenuListBuilder().Build(
            character,
            SpellMenuMode.AllScrolls,
            false);
        spellEntries = menu.Entries ?? [];
        spellRows = menu.Rows ?? [];
    }

    private void ActivateScribeConfirmation()
    {
        if (Selection == 1)
        {
            CampSpellActivities.ResetScribe(
                Session.Party.Current!);
            if (Mode == CampScreenMode.ScribePendingConfirm)
            {
                BeginScribeSelection();
                return;
            }
        }
        // DECIDED (user, 2026-12-24): keeping the pending spells returns to the Magic menu, as both sources do (CoK camp.pas:463-470,
        // DKK 447-452); the port went back to the camp menu.
        Mode = CampScreenMode.Magic;
        Selection = 2;
        ClearSpellSelection();
        Status = string.Empty;
    }

    private void ClearSpellSelection()
    {
        spellEntries = [];
        spellRows = [];
    }

    private static string SpellLabel(SpellMenuEntry entry)
    {
        var definition = KnownSpellDefinitions.All[
            entry.Spell.ChampionsNumber - 1];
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

    private static string CastSpellLabel(
        SpellCastSelection selection,
        byte count)
    {
        var definition = SpellDefinition(selection.Spell);
        return count > 1
            ? $"{definition.Name} ({count})"
            : definition.Name;
    }

    private static SpellDefinition SpellDefinition(SpellId spell) =>
        KnownSpellDefinitions.All.Single(
            definition => definition.Id == spell);
}
