using ModernGoldBox.Presentation.Menus;
using Krynn.Core.Moons;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Formats.Scripting;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
namespace DeathKnightsOfKrynn.Presentation;

/// <summary>What the camp menu's player chose.</summary>
public enum CampChoice
{
    Save,
    View,
    Magic,
    Rest,
    Alter,
    Fix,
    Exit,

    /// <summary>An arrow key or Page key, which selects an adjacent party member (the code is in <see cref="CampAnswer.Key"/>).</summary>
    SelectAdjacent,

    /// <summary>The answer to "Quit to DOS" after a save: yes.</summary>
    QuitYes,

    /// <summary>The answer to "Quit to DOS" after a save: no.</summary>
    QuitNo,
}

public sealed record CampAnswer(CampChoice Choice, byte Key);

/// <summary>What the camp's menus change: the party, the member the menus act on, the difficulty and the text delay.</summary>
/// <remarks>As an <see cref="IRobeMoonSource"/> it gives zone0^.ecl[robeOrder + $4CF8], the phase of the moon of a robe order (camp.pas:355).</remarks>
public interface ICampState : IRobeMoonSource
{
    IReadOnlyList<DeathKnightsCharacter> Party { get; }

    /// <summary>GDVars.currentCharacter, as an index, or -1.</summary>
    int CurrentIndex { get; }

    /// <summary>viewchar.pas:SelectAdjacentCharacter: Up (72) the member before, Down (80) the one after.</summary>
    void SelectAdjacent(byte key);

    /// <summary>camp.pas:OrderMoveUp and OrderMoveDown: moves the current member and keeps it current.</summary>
    void MoveCurrent(bool up);

    /// <summary>The member the menus act on; setting it replaces that member in the party.</summary>
    DeathKnightsCharacter? Current { get; set; }

    /// <summary>GDVars.baseItems, which the spell lists need to tell what a class may cast in armor.</summary>
    BaseItemTable? BaseItems { get; }

    /// <summary>zone0^.antiMagic (types.pas:337): no casting in the area.</summary>
    bool AntiMagic { get; }

    /// <summary>Replaces a party member (camp.pas:RestForSpellPrep stores the preparation time in the member).</summary>
    void ReplaceMember(int index, DeathKnightsCharacter character);

    /// <summary>chargen.pas:RemoveCreature(False, True): the current member leaves the party, the one before it becomes current.</summary>
    void RemoveCurrent();

    /// <summary>saveload.pas:AddCharToParty: the character joins the end of the party.</summary>
    void AddMember(DeathKnightsCharacter character);

    /// <summary>GDVars.currentCharacter := the member at this index.</summary>
    void SelectMember(int index);

    /// <summary>zone1^.ecl[trainMaskIndex + $7C00]: the classes the trainer here teaches, as bits (0 where none does).</summary>
    byte TrainMask { get; set; }

    /// <summary>GDVars.itemTemplates[kind]: the item a starting kit or a shop is made from, or null for none.</summary>
    DeathKnightsOfKrynn.Core.Characters.Item? ItemTemplate(int kind);

    /// <summary>The roster of characters on disk, for the party menu.</summary>
    IPartyRoster? Roster { get; }

    /// <summary>The three moons' phases, for the frames.</summary>
    IReadOnlyList<int> MoonPhases { get; }

    /// <summary>The party's rest and Fix machinery for this camp (gametime.pas, camp.pas): it keeps the clock's counters between uses.</summary>
    CampWork Work { get; }

    /// <summary>GDVars.healTicks := 0: the count toward a day's natural healing starts again.</summary>
    void ResetHealTicks();

    /// <summary>zone0^.difficulty, 1..5.</summary>
    byte Difficulty { get; set; }

    /// <summary>GDVars.textDelay, 0 fastest to 9 slowest.</summary>
    byte TextDelay { get; set; }

    /// <summary>GDVars.interfaceState: the camp, the shop and temple, or the vault; it decides which words the sheet and the Items menu offer.</summary>
    InterfaceState Interface { get; set; }

    /// <summary>GDVars.pooledMoney[4..6]: the party's pooled steel, gems and jewelry, which a sale, an identification or a deposit may draw on or add to.</summary>
    (int Steel, int Gems, int Jewelry) PooledMoney { get; set; }

    /// <summary>GDVars.treasureItems: what the shop sells or the vault holds, in the order left.</summary>
    IList<DeathKnightsOfKrynn.Core.Characters.Item> TreasureItems { get; }

    /// <summary>saveload.pas:LoadVault: the treasure list and the pool become the vault's.</summary>
    void LoadVault();

    /// <summary>saveload.pas:WriteVaultFile: the vault keeps the treasure list and the pool.</summary>
    void WriteVault();

    /// <summary>The exploration scene (position, facing, time) that PrintMiscInfo reports, or null with no map.</summary>
    DkkViewScene? Scene { get; }

    /// <summary>zone1^.priceLevel[priceLevelIndex] (the byte at $7F6D): the shop's price level.</summary>
    byte PriceLevel { get; }

    /// <summary>zone1^.modPartyMove (the byte at $7F72), for CharHlp.RecalcStats.</summary>
    byte PartyMoveModifier { get; }
}

/// <summary>
/// camp.pas:CampMainMenu's menu (1295-1359) and the Alter menu under it (877-911, 757-798, 823-875): "the party makes camp" over the
/// horizontal menu Save View Magic Rest Alter Fix Exit, with the Quit to DOS question after a save, and Alter's Order, Speed and Level.
/// The host acts on what it returns, so the update loop never blocks.
/// </summary>
public sealed partial class CampMenu(CanvasText text, HorizontalMenuView menu, PartyPanel panel, ICampState state, DkkFrames frames, DkkGraphics graphics)
{
    /// <summary>GDVars.traceActive, which PrintMiscInfo marks with a star; the host keeps it current.</summary>
    public bool TraceActive { get; set; }

    public const string PartyMakesCamp = "the party makes camp";
    public const string Words = CampCommandMenu.Words;
    public const string QuitToDos = "Quit to DOS ";
    private const byte LightGreen = 10;
    private const byte Escape = 27;
    private const byte Up = 72;
    private const byte Down = 80;

    private enum Mode
    {
        Main,
        Quit,
        Alter,
        Magic,
        Spell,
        Cast,
        Preparation,
        Question,
        Pause,
        Rest,
        Display,
        Target,
        Icon,
        View,
        Items,
        Coin,
        Amount,
        RuleBook,
        Town,
        Choice,
        Treasure,
        Name,
        ModifyKey,
    }

    private Mode mode;
    private readonly CampAlterMenu alter = new(text, menu, panel, new AlterState(state));
    private readonly CampCommandMenu command = new(menu, panel, new AlterState(state));
    private readonly ModernGoldBox.Presentation.CampMagicMenu magic = new(menu, panel, new AlterState(state));
    private readonly IconEditor icons = new(text, menu, new DkkIconArt(graphics));

    // camp.pas:903-906: CharGen.CustomizeIcon, then the interface is drawn again.
    private void StartIcon(IndexedCanvas canvas)
    {
        if (state.Current is not { } character)
        {
            OpenAlter(canvas);
            return;
        }
        mode = Mode.Icon;
        BeginIcons(canvas, character.Appearance);
    }

    // chargen.pas:1371-1374: the window frame, then the editor.
    private void BeginIcons(IndexedCanvas canvas, Appearance appearance)
    {
        frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);
        icons.Begin(canvas, new IconLook(appearance.IconHead, appearance.IconBody, appearance.IconSize, appearance.IconColors));
    }

    private void IconEdited(IndexedCanvas canvas, IconLook result)
    {
        if (sheet is { } made)
        {
            // chargen.pas:CreateCharacterMenu 765: the new character's icon, then the creation goes on.
            made.Appearance.IconHead = result.Head;
            made.Appearance.IconBody = result.Body;
            made.Appearance.IconSize = result.Size;
            made.Appearance.IconColors = result.Colors;
            Resume(canvas);
            return;
        }
        if (state.Current is { } character)
        {
            character.Appearance.IconHead = result.Head;
            character.Appearance.IconBody = result.Body;
            character.Appearance.IconSize = result.Size;
            character.Appearance.IconColors = result.Colors;
        }
        RedrawRequested = true;
        afterRedraw = OpenAlter;
        mode = Mode.Pause;
    }

    /// <summary>True from <see cref="Begin"/> until Exit.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>camp.pas:1306-1321: the message window is cleared, the heading is written, and the menu opens with the first word selected.</summary>
    public void Begin(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        text.DisplayString(canvas, 1, 18, LightGreen, 0, PartyMakesCamp);
        IsOpen = true;
        if (town == TownKind.None)
        {
            // camp.pas:1308, 1315: making camp starts the natural-healing count again and clears every member's scroll marks.
            state.ResetHealTicks();
            CampRules.ResetPartySpellActivities(state.Party.ToList());
            command.Begin(canvas);
            mode = Mode.Main;
            return;
        }
        Reopen(canvas);
    }

    /// <summary>Told when the character sheet opened by <see cref="BeginView"/> is left (the combat menu's View).</summary>
    public Action? ViewClosed { get; set; }

    /// <summary>Told when the cast started by <see cref="BeginCast"/> is over (the exploration menu's Cast).</summary>
    public Action? CastClosed { get; set; }

    /// <summary>
    /// explore.pas:114 (Cast): the spell menu of the current member outside a fight, camp.pas:NoncombatCastMenu, without the camp menu behind
    /// it; the interface is drawn again afterwards when a spell was cast, and <see cref="CastClosed"/> follows.
    /// </summary>
    public void BeginCast(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        IsOpen = true;
        flowEnd = _ =>
        {
            IsOpen = false;
            CastClosed?.Invoke();
        };
        StartCast(canvas, Resume);
    }

    private bool viewOnly;
    private bool itemsOnly;

    /// <summary>combat.pas canUseItem and the rest of viewchar.pas:449-453: the fight says whether the Items menu offers Use.</summary>
    public bool CombatMayUseItems { get; set; }

    /// <summary>The item chosen with Use in a fight, by its place in the list; the fight casts it (viewchar.pas:762-830). The menu has closed.</summary>
    public int? CombatPickedItem { get; private set; }

    /// <summary>combat.pas (DKK) 297-301, the combat menu's Use: the current member's item list (viewchar.pas:UseItemMenu) alone.</summary>
    public void BeginCombatItems(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        IsOpen = true;
        itemsOnly = true;
        CombatPickedItem = null;
        StartItems(canvas);
    }

    /// <summary>combat.pas:ManualControl, View (#10): the current member's character sheet and its menu, without the camp menu behind it.</summary>
    public void BeginView(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        IsOpen = true;
        viewOnly = true;
        CombatPickedItem = null;
        StartView(canvas);
    }

    /// <summary>The menu again after a choice that returns to it (camp.pas:1322-1326).</summary>
    private bool partyChanged;

    /// <summary>
    /// Something outside the camp's menus (the developer console) changed the party: the list or sheet on the screen is drawn again, at
    /// once or when a screen that shows one is back.
    /// </summary>
    public void PartyChanged() => partyChanged = true;

    private void ShowChangedParty(IndexedCanvas canvas)
    {
        if (!partyChanged)
        {
            return;
        }
        if (mode == Mode.View)
        {
            partyChanged = false;
            OpenView(canvas);
            return;
        }
        // The party menu is the vertical list in Coin mode, under the party's list.
        if (mode is Mode.Main or Mode.Magic or Mode.Alter or Mode.Town or Mode.Rest or Mode.Quit
            || (mode == Mode.Coin && state.Interface == InterfaceState.MainMenu))
        {
            partyChanged = false;
            panel.DisplayParty(canvas, state.Party, state.CurrentIndex, state.Interface, false);
        }
    }

    public void Reopen(IndexedCanvas canvas)
    {
        if (town != TownKind.None)
        {
            ReopenTown(canvas);
            return;
        }
        mode = Mode.Main;
        command.Open(canvas);
    }

    /// <summary>camp.pas:1342: after the save, YesNoMenu(quitToDosPrompt, noKey).</summary>
    public void AskQuit(IndexedCanvas canvas)
    {
        mode = Mode.Quit;
        menu.OpenYesNo(canvas, QuitToDos, 1);
    }

    public CampAnswer? PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (mode == Mode.Rest)
        {
            rest!.PressKey(canvas, key, extended);
            RestAnswered(canvas);
            return null;
        }
        if (mode == Mode.Pause)
        {
            return null;
        }
        if (mode == Mode.Icon)
        {
            if (icons.PressKey(canvas, key, extended) is { } edited)
            {
                IconEdited(canvas, edited);
            }
            return null;
        }
        if (mode == Mode.Display)
        {
            if (vertical.PressKey(canvas, key, extended) is not null)
            {
                DisplayDone();
            }
            return null;
        }
        if (mode == Mode.Cast)
        {
            cast!.PressKey(canvas, key, extended);
            CastAnswered(canvas);
            return null;
        }
        if (mode == Mode.Spell)
        {
            if (vertical.PressKey(canvas, key, extended) is { } picked)
            {
                SpellPicked(canvas, picked);
            }
            return null;
        }
        if (mode == Mode.Preparation)
        {
            preparation!.PressKey(canvas, key, extended);
            PreparationAnswered(canvas);
            return null;
        }
        if (mode == Mode.Items)
        {
            if (vertical.PressKey(canvas, key, extended) is { } chosen)
            {
                ItemsPicked(canvas, chosen);
            }
            return null;
        }
        if (mode == Mode.RuleBook)
        {
            RuleBookKey(canvas, key, extended);
            return null;
        }
        if (mode == Mode.Treasure)
        {
            TreasureMenus.PressKey(canvas, key, extended);
            TreasureAnswered(canvas);
            return null;
        }
        if (mode == Mode.Coin)
        {
            if (vertical.PressKey(canvas, key, extended) is { } coin)
            {
                CoinPicked(canvas, coin);
            }
            return null;
        }
        if (mode == Mode.ModifyKey)
        {
            modifyKey = key;
            modifyExtended = extended;
            Resume(canvas);
            return null;
        }
        if (mode == Mode.Name)
        {
            if (nameLine.PressKey(canvas, key, extended) is { } typed)
            {
                nameResult = typed;
                Resume(canvas);
            }
            return null;
        }
        if (mode == Mode.Amount)
        {
            if (!extended)
            {
                AmountKey(canvas, key);
            }
            return null;
        }
        if (mode == Mode.View)
        {
            if (viewMenu.PressKey(canvas, key, extended) is { } word)
            {
                ViewAnswer(canvas, word);
            }
            return null;
        }
        if (mode == Mode.Target)
        {
            TargetAnswer(canvas, targetPrompt.PressKey(canvas, key, extended));
            return null;
        }
        if (menu.PressKey(canvas, key, extended) is not { } answer)
        {
            return null;
        }
        return Interpret(canvas, answer);
    }

    public CampAnswer? PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        if (mode == Mode.Rest)
        {
            rest!.PressClick(canvas, column, row, context);
            RestAnswered(canvas);
            return null;
        }
        if (mode == Mode.Pause)
        {
            return null;
        }
        if (mode == Mode.Icon)
        {
            if (icons.PressClick(canvas, column, row, context) is { } edited)
            {
                IconEdited(canvas, edited);
            }
            return null;
        }
        if (mode == Mode.Display)
        {
            if (vertical.PressClick(canvas, column, row, context) is not null)
            {
                DisplayDone();
            }
            return null;
        }
        if (mode == Mode.Cast)
        {
            cast!.PressClick(canvas, column, row);
            CastAnswered(canvas);
            return null;
        }
        if (mode == Mode.Spell)
        {
            if (vertical.PressClick(canvas, column, row, context) is { } picked)
            {
                SpellPicked(canvas, picked);
            }
            return null;
        }
        if (mode == Mode.Preparation)
        {
            preparation!.PressClick(canvas, column, row);
            PreparationAnswered(canvas);
            return null;
        }
        if (mode == Mode.Items)
        {
            if (vertical.PressClick(canvas, column, row, context) is { } chosen)
            {
                ItemsPicked(canvas, chosen);
            }
            return null;
        }
        if (mode == Mode.Treasure)
        {
            TreasureMenus.PressClick(canvas, column, row);
            TreasureAnswered(canvas);
            return null;
        }
        if (mode == Mode.Coin)
        {
            if (vertical.PressClick(canvas, column, row, context) is { } coin)
            {
                CoinPicked(canvas, coin);
            }
            return null;
        }
        if (mode is Mode.Amount or Mode.RuleBook or Mode.Name or Mode.ModifyKey)
        {
            return null;
        }
        if (mode == Mode.View)
        {
            if (viewMenu.PressClick(canvas, column, row) is { } word)
            {
                ViewAnswer(canvas, word);
            }
            return null;
        }
        if (mode == Mode.Target)
        {
            TargetAnswer(canvas, targetPrompt.PressClick(canvas, column, row));
            return null;
        }
        if (menu.PressClick(canvas, column, row, context) is not { } click)
        {
            return null;
        }
        return Interpret(canvas, click.Value);
    }

    private CampAnswer? Interpret(IndexedCanvas canvas, byte answer)
    {
        var extended = menu.Menu.ExtendedKey;
        switch (mode)
        {
            case Mode.Magic:
                MagicAnswer(canvas, answer, extended);
                return null;
            case Mode.Question:
                Question(canvas, answer);
                return null;
            case Mode.Spell:
            case Mode.Pause:
                return null;
            case Mode.Quit:
                return new CampAnswer(answer == 0 ? CampChoice.QuitYes : CampChoice.QuitNo, answer);
            case Mode.Choice:
                choiceAnswer = answer;
                choiceExtended = extended;
                Resume(canvas);
                return null;
            case Mode.Town:
                TownAnswer(canvas, answer, extended);
                return null;
            case Mode.Alter:
                AlterAnswer(canvas, answer, extended);
                return null;
        }
        if (command.Answer(canvas, answer, extended) is not { } word)
        {
            return null;
        }
        var choice = (CampChoice)(int)word;
        if (choice == CampChoice.View)
        {
            StartView(canvas);
            return null;
        }
        if (choice == CampChoice.Alter)
        {
            OpenAlter(canvas);
            return null;
        }
        if (choice == CampChoice.Magic)
        {
            mode = Mode.Magic;
            magic.Begin(canvas);
            return null;
        }
        if (choice == CampChoice.Rest)
        {
            StartRest(canvas, Mode.Main);
            return null;
        }
        if (choice == CampChoice.Fix)
        {
            StartFix(canvas);
            return null;
        }
        return new CampAnswer(choice, answer);
    }

    // camp.pas:1323-1330: DisplayRoster(current, False), SelectAdjacentCharacter, DisplayRoster(current, True).
    private void SelectAdjacent(IndexedCanvas canvas, byte key)
    {
        panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, false, state.Interface, false);
        state.SelectAdjacent(key);
        panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, true, state.Interface, false);
    }

    // camp.pas:877-911 CampAlterMenu, the shared CampAlterMenu; Icon is this game's flow.
    private void OpenAlter(IndexedCanvas canvas)
    {
        mode = Mode.Alter;
        alter.Open(canvas);
    }

    private void AlterAnswer(IndexedCanvas canvas, byte answer, bool extended)
    {
        switch (alter.Answer(canvas, answer, extended))
        {
            case CampAlterOutcome.Exit:
                Reopen(canvas);
                break;
            case CampAlterOutcome.Icon:
                StartIcon(canvas);
                break;
            case CampAlterOutcome.Quit:
                QuitRequested?.Invoke();
                break;
        }
    }

    /// <summary>Raised when the last member is dropped and the player agreed to quit (camp.pas:801-807): the host ends the game.</summary>
    public Action? QuitRequested { get; set; }

    /// <summary>The Alter menu's view of the camp state.</summary>
    private sealed class AlterState(ICampState state) : ICampPartyState
    {
        public IReadOnlyList<IPartyMember> Party => state.Party;
        public int CurrentIndex => state.CurrentIndex;
        public InterfaceState Interface => state.Interface;
        public void SelectAdjacent(byte key) => state.SelectAdjacent(key);
        public void MoveCurrent(bool up) => state.MoveCurrent(up);
        public void RemoveCurrent() => state.RemoveCurrent();
        public byte Difficulty { get => state.Difficulty; set => state.Difficulty = value; }
        public byte TextDelay { get => state.TextDelay; set => state.TextDelay = value; }
    }

    /// <summary>Called when the camp ends: true when a rest was interrupted, which runs the camp-interrupted script (eclvm.pas:1393-1397).</summary>
    public Action<bool>? Closed { get; set; }

    /// <summary>Ends the camp: the window and the bottom line are cleared and <see cref="Closed"/> is told.</summary>
    public void Close(IndexedCanvas canvas, bool interrupted)
    {
        // camp.pas:1351: leaving camp, by Exit or an interrupted rest, clears every member's scroll marks.
        CampRules.ResetPartySpellActivities(state.Party.ToList());
        End(canvas);
        Closed?.Invoke(interrupted);
    }

    /// <summary>camp.pas:1354-1357: the window and the bottom line are cleared when the camp ends.</summary>
    public void End(IndexedCanvas canvas)
    {
        IsOpen = false;
        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
    }
}
