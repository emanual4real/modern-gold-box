using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Developer;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Treasure;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Developer;
using PoolOfRadiance.Core.Exploration;
using PoolOfRadiance.Core.Items;
using PoolOfRadiance.Core.Town;
using PoolOfRadiance.Formats.Characters;
using PoolOfRadiance.Formats.Saves;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Presentation;

/// <summary>
/// The party menu between the titles and the game (OVL16.PAS:162, RunCharacterMenu), with Create New Character and View
/// Character, all on the shared screens.
/// </summary>
// DECIDED (user, 2026-12-27): the shared screens with DKK's words.
public sealed partial class PoolOfRadianceFrontEnd : IPoolScriptParty, IPoolDeveloperContext
{
    private const int MaximumPlayers = 6;

    private readonly IRandom random;
    private readonly PoolOfRadianceGraphics graphics;
    private readonly CanvasText text;
    private readonly PartyRosterPanel roster;
    private readonly CharacterSheetPanel sheet;
    private readonly PoolCharacterFiles files;
    private readonly BaseItemTable baseItems;
    private readonly PoolGameSaves saves;
    private readonly PartyExploration exploration;
    private readonly PoolScriptMachine? scripts;
    private bool resumed;
    private readonly List<PoolCharacter> party = [];
    private readonly PartyMenuScreen menu;
    private CharacterCreationScreen? creation;
    private CharacterViewScreen? view;
    private ItemsScreen? items;
    private TrainingScreen? training;
    private IconEditor? icons;
    private int current = -1;

    public PoolOfRadianceFrontEnd(IRandom random, PoolOfRadianceGraphics graphics, CanvasText text, PoolCharacterFiles files,
        BaseItemTable baseItems, PoolGameSaves saves, PartyExploration exploration, PoolScriptMachine? scripts = null)
    {
        this.scripts = scripts;
        treasure = scripts?.Treasure ?? new PoolTreasure();
        if (scripts is not null)
        {
            scripts.Memory.Party = this;
            scripts.Difficulty = () => Difficulty;
        }
        this.random = random;
        this.graphics = graphics;
        this.text = text;
        this.files = files;
        this.baseItems = baseItems;
        this.saves = saves;
        this.exploration = exploration;
        exploration.MinutesPassed = minutes => Spells.PassMinutes(minutes);
        roster = new PartyRosterPanel(text);
        sheet = new CharacterSheetPanel(text, roster, CharacterSheetLayout.PortraitRight);
        menu = new PartyMenuScreen(text, InterfaceState.MainMenu, roster, new MenuHost(this));
    }

    public IReadOnlyList<PoolCharacter> Party => party;

    /// <summary>The game's items, which the developer console's <c>give</c> copies.</summary>
    public IReadOnlyList<Item> Templates { get; init; } = [];

    /// <summary>
    /// Runs a line of the developer console. The console works in the party menu, while exploring and in camp; elsewhere
    /// <paramref name="busy"/> is set and the command is refused.
    /// </summary>
    public DeveloperCommandResult RunDeveloperCommand(string line, bool busy = false) =>
        busy || town is not null || loot is not null || viewingFight
            ? DeveloperCommandResult.Failure("Commands are not available here.")
            : new PoolDeveloperCommandExecutor(this).Execute(line);

    BaseItemTable IPoolDeveloperContext.BaseItems => baseItems;

    void IPoolDeveloperContext.PutAway(PoolCharacter member, Item item) =>
        Spells.ItemReadied(party.IndexOf(member), item, true);

    void IPoolDeveloperContext.EndEffect(PoolCharacter member, Effect effect) =>
        Spells.EndEffect(party.IndexOf(member), effect);

    /// <summary>The squares the party has stood in, which the area map shows.</summary>
    public ExploredCells Explored { get; } = new();

    /// <summary>Whether the mouse is on, and the switch for it (Initialize Mouse/Joystick).</summary>
    public Func<bool> MouseOn { get; set; } = () => false;

    public Action<bool> MouseSwitched { get; set; } = _ => { };

    /// <summary>
    /// The classes the hall the party is in trains (the game's word 680), 0 outside a hall. Train Character is offered
    /// only in one.
    /// </summary>
    public byte TrainingHall { get; set; }

    /// <summary>Developer mode, in which the party menu takes the 'J' training cheat.</summary>
    public bool DeveloperUnlocked { get; init; }

    // OVL16.PAS:190: the cheat lasts until the party menu is left.
    private bool trainingCheat;

    // The party menu a script opened, from the area screen.
    private bool inHall;

    /// <summary>The party menu is open in a training hall a script opened.</summary>
    public bool InHall => inHall;

    /// <summary>A saved game was loaded in a training hall, so the area screen the host has no longer matches.</summary>
    public bool AreaReplaced { get; private set; }

    /// <summary>A sheet opened from the area screen is up.</summary>
    public bool Viewing { get; private set; }

    private bool viewingFight;

    // In a fight, told the item to use; null when none may be used.
    private Action<int>? useInFight;

    private IPoolCampView? viewedFrom;

    private CastScreen? itemCast;

    /// <summary>
    /// The area screen's and a fight's View: the selected member's sheet and items (OVL19.PAS), as from camp.
    /// </summary>
    /// <param name="fighting">In a fight nothing is traded (OVL19.PAS:352, 462-464).</param>
    /// <param name="use">In a fight, told the item to use, with the screens closed; null when none may be used.</param>
    /// <param name="itemsFirst">Opens the item list at once (the fight's Use).</param>
    // The port's Lay on Hands, from the Krynn games (OVL19.PAS:312-374 has none), is not offered in a fight.
    /// <param name="around">The area screen, drawn again when a member is chosen from the party list.</param>
    public void View(IndexedCanvas canvas, bool fighting = false, Action<int>? use = null, bool itemsFirst = false,
        IPoolCampView? around = null)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        viewingFight = fighting;
        viewedFrom = around;
        Viewing = true;
        current = Math.Clamp(current, 0, party.Count - 1);
        useInFight = use;
        if (itemsFirst)
        {
            items = new ItemsScreen(text, roster, new ItemsHost(this));
            items.Open(canvas);
        }
        else
        {
            view = new CharacterViewScreen(text, new ViewHost(this));
            view.Open(canvas);
        }
        Pump(canvas);
    }

    /// <summary>The area screen's Cast: the selected member casts, as in camp (OVL14.PAS:366-368).</summary>
    public void Cast(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        Viewing = true;
        current = Math.Clamp(current, 0, party.Count - 1);
        itemCast = new CastScreen(text, roster, new CampHost(this, ViewingState));
        itemCast.Open(canvas);
        Pump(canvas);
    }

    private void EndView()
    {
        Viewing = false;
        viewingFight = false;
        useInFight = null;
        viewedFrom = null;
    }

    // charhlp's "interface": the screen a sheet was opened from, with its party list. A member is chosen on it (Trade, Heal,
    // Cure), so it takes the sheet's place.
    private void DrawInterface(IndexedCanvas canvas)
    {
        if (loot is not null || town is not null)
        {
            DrawTown(canvas);
        }
        else if (camp is not null)
        {
            campView!.DrawCamp(canvas, current);
        }
        else if (Viewing && viewedFrom is not null)
        {
            viewedFrom.DrawArea(canvas);
        }
        else
        {
            canvas.Clear();
            PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
            roster.DisplayParty(canvas, party, current, InterfaceState.MainMenu, false);
        }
    }

    // Where the interface puts the party list.
    private InterfaceState RosterState =>
        loot is not null ? InterfaceState.Loot : town is not null ? InterfaceState.ShopTemple :
        camp is not null ? InterfaceState.Camping : Viewing ? InterfaceState.View3D : InterfaceState.MainMenu;

    /// <summary>The host has made a new area screen.</summary>
    public void AreaRebuilt() => AreaReplaced = false;

    /// <summary>
    /// A script opens the party menu (OVL03.PAS:2106-2110), which trains <paramref name="classes"/>. Begin Adventuring
    /// leaves it.
    /// </summary>
    public void VisitHall(IndexedCanvas canvas, byte classes)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        TrainingHall = classes;
        inHall = true;
        AreaReplaced = false;
        canvas.Clear();
        menu.Open(canvas);
        Pump(canvas);
    }

    /// <summary>Begin Adventuring was chosen.</summary>
    public bool Begun { get; private set; }

    /// <summary>Exit was chosen.</summary>
    public bool Exited { get; private set; }

    /// <summary>A typed line is being read, so the host passes characters rather than menu keys.</summary>
    public bool TakesText => creation?.TakesText ?? modify?.TakesText ?? menu.TakesText;

    public void Start(IndexedCanvas canvas)
    {
        menu.Open(canvas);
        Pump(canvas);
    }

    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (creation is not null)
        {
            creation.PressKey(canvas, key, extended);
        }
        else if (modify is not null)
        {
            modify.PressKey(canvas, key, extended);
        }
        else if (itemCast is not null)
        {
            itemCast.PressKey(canvas, key, extended);
        }
        else if (items is not null)
        {
            items.PressKey(canvas, key, extended);
        }
        else if (view is not null)
        {
            view.PressKey(canvas, key, extended);
        }
        else if (take is not null)
        {
            take.PressKey(canvas, key, extended);
        }
        else if (loot is not null)
        {
            LootKey(canvas, key, extended);
        }
        else if (town is not null)
        {
            town.PressKey(canvas, key, extended);
        }
        else if (training is not null)
        {
            training.PressKey(canvas, key, extended);
        }
        else if (icons is not null)
        {
            IconKey(canvas, key, extended);
        }
        else if (camp is not null)
        {
            CampKey(canvas, key, extended);
        }
        else
        {
            menu.PressKey(canvas, key, extended);
        }
        Pump(canvas);
    }

    /// <summary>A click at a character cell, on whichever screen is up.</summary>
    public void PressClick(IndexedCanvas canvas, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (creation is not null)
        {
            creation.PressClick(canvas, column, row);
        }
        else if (modify is not null)
        {
            modify.PressClick(canvas, column, row);
        }
        else if (itemCast is not null)
        {
            itemCast.PressClick(canvas, column, row);
        }
        else if (items is not null)
        {
            items.PressClick(canvas, column, row, new MenuClickContext { Interface = ViewingState });
        }
        else if (view is not null)
        {
            view.PressClick(canvas, column, row, new MenuClickContext { Interface = ViewingState });
        }
        else if (take is not null)
        {
            take.PressClick(canvas, column, row);
        }
        else if (loot is not null)
        {
            LootClick(canvas, column, row);
        }
        else if (town is not null)
        {
            town.PressClick(canvas, column, row);
        }
        else if (training is not null)
        {
            training.PressClick(canvas, column, row);
        }
        else if (icons is not null)
        {
            IconClick(canvas, column, row);
        }
        else if (camp is not null)
        {
            CampClick(canvas, column, row);
        }
        else
        {
            menu.PressClick(canvas, column, row);
        }
        Pump(canvas);
    }

    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        if (creation is not null)
        {
            creation.Advance(canvas, elapsedMilliseconds);
        }
        else if (modify is not null)
        {
            modify.Advance(canvas, elapsedMilliseconds);
        }
        else if (itemCast is not null)
        {
            itemCast.Advance(canvas, elapsedMilliseconds);
        }
        else if (items is not null)
        {
            items.Advance(canvas, elapsedMilliseconds);
        }
        else if (view is not null)
        {
            view.Advance(canvas, elapsedMilliseconds);
        }
        else if (take is not null)
        {
            take.Advance(canvas, elapsedMilliseconds);
        }
        else if (loot is not null)
        {
            loot.Advance(canvas, elapsedMilliseconds);
        }
        else if (town is not null)
        {
            town.Advance(canvas, elapsedMilliseconds);
        }
        else if (training is not null)
        {
            training.Advance(canvas, elapsedMilliseconds);
        }
        else if (icons is not null)
        {
            // The editor waits for a key.
        }
        else if (camp is not null)
        {
            Outcome(canvas, camp.Advance(canvas, elapsedMilliseconds));
        }
        else
        {
            menu.Advance(canvas, elapsedMilliseconds);
        }
        Pump(canvas);
    }

    // Runs what the menu asks for, and gives it back when that is over.
    private void Pump(IndexedCanvas canvas)
    {
        while (!Exited && (!Begun || Camping || Visiting || InHall || Viewing))
        {
            if (creation is { IsOpen: false })
            {
                creation = null;
                menu.Continue();
            }
            else if (itemCast is { WantsInterface: true })
            {
                // OVL22.PAS:487: the view again, with the party to choose from.
                canvas.Clear();
                PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
                roster.DisplayParty(canvas, party, current, ViewingState, false);
                itemCast.InterfaceRedrawn(canvas);
            }
            else if (itemCast is { IsOpen: true })
            {
                return;
            }
            else if (itemCast is not null)
            {
                itemCast = null;
                if (view is not null && items is null)
                {
                    view.Continue(canvas);
                }
                else if (loot is not null && items is null)
                {
                    DrawTown(canvas);
                    loot.Continue(canvas);
                }
                else if (items is not null)
                {
                    DrawSheet(canvas);
                    items.Continue(canvas);
                }
                else
                {
                    EndView();
                }
            }
            else if (items is { Request: ItemsRequest.Closed })
            {
                items = null;
                if (view is not null)
                {
                    view.Continue(canvas);
                }
                else
                {
                    EndView();
                }
            }
            else if (items is { Request: ItemsRequest.Use } && useInFight is { } use)
            {
                var chosen = items.UseItem;
                items = null;
                view = null;
                EndView();
                use(chosen);
            }
            else if (items is { Request: ItemsRequest.Use })
            {
                StartItemCast(canvas, party[current].Items[items.UseItem]);
            }
            else if (items is { Request: ItemsRequest.Redraw })
            {
                DrawInterface(canvas);
                items.Continue(canvas);
            }
            else if (items is not null)
            {
                return;
            }
            else if (modify is { IsOpen: false })
            {
                modify = null;
                menu.Continue();
            }
            else if (modify is not null)
            {
                return;
            }
            else if (training is { IsOpen: false })
            {
                training = null;
                menu.Continue();
            }
            else if (training is not null)
            {
                return;
            }
            else if (view is { Request: CharacterViewRequest.Items })
            {
                items = new ItemsScreen(text, roster, new ItemsHost(this));
                items.Open(canvas);
            }
            else if (view is { Request: CharacterViewRequest.Spells })
            {
                // OVL19.PAS:366: the memorized spells, then the sheet again.
                itemCast = new CastScreen(text, roster, new CampHost(this, ViewingState));
                itemCast.OpenMemorized(canvas);
            }
            else if (view is { Request: CharacterViewRequest.Closed })
            {
                view = null;
                if (loot is not null)
                {
                    DrawTown(canvas);
                    loot.Continue(canvas);
                }
                else if (town is not null)
                {
                    DrawTown(canvas);
                    town.Continue(canvas);
                }
                else if (Viewing)
                {
                    EndView();
                }
                else if (camp is null)
                {
                    menu.Continue();
                }
                else
                {
                    campView!.DrawCamp(canvas, current);
                    camp.Open(canvas);
                }
            }
            else if (view is { Request: CharacterViewRequest.Redraw })
            {
                DrawInterface(canvas);
                view.Continue(canvas);
            }
            else if (view is { Request: not CharacterViewRequest.None })
            {
                view.Continue(canvas);
            }
            else if (loot is not null)
            {
                if (PumpLoot(canvas))
                {
                    return;
                }
            }
            else if (town is not null)
            {
                if (PumpTown(canvas))
                {
                    return;
                }
            }
            else if (icons is not null)
            {
                return;
            }
            else if (camp is not null)
            {
                if (view is not null || !camp.RedrawRequested)
                {
                    return;
                }
                campView!.DrawCamp(canvas, current);
                camp.InterfaceRedrawn(canvas);
            }
            else if (creation is null && view is null && menu.Task == PartyMenuTask.Create)
            {
                creation = new CharacterCreationScreen(
                    text, InterfaceState.MainMenu, new PoolOfRadianceCreationHost(random, graphics, sheet, files, baseItems));
                creation.Open(canvas);
            }
            else if (creation is null && view is null && menu.Task == PartyMenuTask.View)
            {
                view = new CharacterViewScreen(text, new ViewHost(this));
                view.Open(canvas);
            }
            else if (creation is null && view is null && menu.Task == PartyMenuTask.Modify)
            {
                modify = new CharacterModifyScreen(text, InterfaceState.MainMenu, new ModifyHost(this));
                modify.Open(canvas);
            }
            else if (creation is null && view is null && menu.Task == PartyMenuTask.Train)
            {
                training = new TrainingScreen(text, InterfaceState.MainMenu, new TrainingHost(this));
                training.Open(canvas);
            }
            else if (creation is null && view is null && menu.Task != PartyMenuTask.None)
            {
                menu.Continue();
            }
            else
            {
                return;
            }
        }
    }

    private void DrawSheet(IndexedCanvas canvas)
    {
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
        sheet.Draw(canvas,
            PoolOfRadianceSheet.Contents(party[current], baseItems, PoolItemNames.DetectsMagic(party)),
            InterfaceState.MainMenu);
        PoolOfRadiancePortrait.Draw(canvas, graphics, party[current]);
    }

    IReadOnlyList<PoolCharacter> IPoolScriptParty.Members => party;

    int IPoolScriptParty.Selected
    {
        get => current;
        set => current = value;
    }

    void IPoolScriptParty.RemoveSelected() => RemoveMember();

    void IPoolScriptParty.Join(PoolCharacter member)
    {
        Join(member);
        current = party.Count - 1;
    }

    // Joining works the class statistics out again (OVL17.PAS:575, AddPartyMember).
    private void Join(PoolCharacter member)
    {
        ClassStatistics.Recalculate(member);
        PoolCombatValues.Recalculate(member, baseItems);
        party.Add(member);
    }

    IReadOnlyList<long> IPoolScriptParty.PassMinutes(int minutes)
    {
        exploration.Pass(minutes);
        return exploration.Clock.Snapshot();
    }

    bool IPoolScriptParty.Saves(int member, int kind, sbyte modifier, IRandom random) => Spells.Saves(member, kind, modifier);

    bool IPoolScriptParty.Hits(int member, byte level, IRandom random) => Spells.Hits(member, level);

    void IPoolScriptParty.ItemsChanged(PoolCharacter member) => PoolCombatValues.Recalculate(member, baseItems);

    private void RemoveMember()
    {
        party.RemoveAt(current);
        current = party.Count == 0 ? -1 : Math.Max(0, current - 1);
    }

    private sealed class MenuHost(PoolOfRadianceFrontEnd end) : IPartyMenuHost
    {
        private IReadOnlyList<(string Stem, PoolCharacter Character)> candidates = [];

        public IReadOnlyList<IPartyMember> Party => end.party;

        public int CurrentIndex => end.current;

        public void Select(int index) => end.current = index;

        // OVL16.PAS:202.
        public bool TrainingOffered => end.TrainingHall != 0 || end.trainingCheat;

        // DECIDED (user, 2026-12-29): OVL16.PAS:306 takes the cheat only with STING on the command line; the port takes it
        // in developer mode, as Alt-X in a fight.
        public string? TrainingCheat()
        {
            if (!end.DeveloperUnlocked)
            {
                return null;
            }

            end.trainingCheat = true;
            return "I Understand, master...";
        }

        public string PromotionCaption => "";

        public string PickWords => PartyMenuScreen.SelectWord;

        public bool EscapeAsksExit => false;

        public double MessageMilliseconds => end.TextDelay * 100;

        public bool RecentlySaved { get; set; }

        public void DrawWindow(IndexedCanvas canvas) =>
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 1, 38, 22);

        public string? DropCurrent()
        {
            try
            {
                end.files.Delete(end.party[end.current]);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                return "Could not delete";
            }
            end.RemoveMember();
            return null;
        }

        public string? SaveCurrent(bool overwrite)
        {
            SaveFailure = null;
            try
            {
                return end.files.Save(end.party[end.current], overwrite);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                SaveFailure = "Could not save";
                return null;
            }
        }

        public bool RenameCurrent(string name)
        {
            if (CharacterFileStem.Create(name).Length == 0)
            {
                return false;
            }
            end.party[end.current].Name = name;
            return true;
        }

        public string? SaveFailure { get; private set; }

        public void RemoveCurrent() => end.RemoveMember();

        public void Emptied()
        {
        }

        public (string Query, string Words)? AddSources => null;

        public IReadOnlyList<PartyMenuCandidate> Candidates(int source)
        {
            candidates = end.files.List();
            return [.. candidates.Select(entry => new PartyMenuCandidate(
                entry.Character.Name, end.party.Any(member => Same(member, entry.Character))))];
        }

        // OVL16.PAS:AddSavedCharacters: six player characters, and eight members with the non-player ones.
        // DECIDED (user, 2026-12-27): the Krynn games' refusals too: no evil beside a paladin, and three rangers at most.
        public string? Add(int index)
        {
            var character = candidates[index].Character;
            var failure = PartyAdditionRules.Check(
                Candidate(character), [.. end.party.Select(Candidate)], end.party.Count);
            if (failure == PartyAdditionFailure.None)
            {
                end.Join(character);
                end.current = end.party.Count - 1;
                return null;
            }
            return PartyAdditionRules.Message(
                failure, () => end.party.First(member => member.Level(CharacterClass.Paladin) > 0).Name);
        }

        private static PartyCandidate Candidate(PoolCharacter character) => new(
            character.Name, character.RandomTag, character.Npc, (sbyte)character.Alignment,
            character.Level(CharacterClass.Paladin) > 0, character.Level(CharacterClass.Ranger) > 0);

        public bool PartyFull =>
            end.party.Count(member => !member.IsNonPlayer) >= MaximumPlayers ||
            end.party.Count >= PartyAdditionRules.MaxMembers;

        public IReadOnlyList<char> ExistingSlots => end.saves.Existing();

        public bool HasQuickSave => false;

        // OVL17.PAS:593-690, LoadGame: the party of the slot, each joining as AddPartyMember works them out, the first
        // one selected.
        // DECIDED (user, 2026-12-28): OVL16.PAS:276-279 leaves the menu straight for the game after loading a game saved in
        // play; the port stays in the party menu until Begin Adventuring is chosen, as the Krynn games do.
        public string? Load(char? slot)
        {
            try
            {
                var save = end.saves.Load(slot!.Value);
                // OVL17.PAS:622-625: the game's variables and script come back with it.
                if (save.Script is { } state)
                {
                    end.scripts?.Resume(state);
                }
                else
                {
                    end.scripts?.Restart();
                }
                end.resumed = save.Script is not null;
                // DECIDED (user, 2026-12-28): as above, in a training hall too.
                if (end.inHall)
                {
                    end.AreaReplaced = true;
                    end.TrainingHall = 0;
                }
                end.party.Clear();
                foreach (var member in save.Party)
                {
                    end.Join(member);
                }
                end.current = 0;
                end.exploration.Restore(save.Column, save.Row, save.Facing, save.Searching, save.Clock);
                end.Difficulty = (byte)save.Difficulty;
                end.GameSpeed = (byte)save.GameSpeed;
                end.Explored.Clear();
                foreach (var map in save.Explored ?? [])
                {
                    end.Explored.Import(map.MapId, map.Cells);
                    if (map.Doors is not null)
                    {
                        end.Explored.ImportDoors(map.MapId, map.Doors);
                    }
                }
                RecentlySaved = false;
                return null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                return "Could not load";
            }
        }

        // OVL17.PAS:704-790, SaveGame, which overwrites a used slot without asking.
        public string? Save(char slot) => end.SaveGame(slot);

        public void Begin()
        {
            end.Begun = true;
            end.inHall = false;
            end.TrainingHall = 0;
            end.trainingCheat = false;
        }

        public void Exit() => end.Exited = true;

        public bool MouseOn => end.MouseOn();

        public void SwitchMouse(bool on) => end.MouseSwitched(on);

        private static bool Same(PoolCharacter one, PoolCharacter other) =>
            one.Name == other.Name && one.RandomTag == other.RandomTag;
    }

    // OVL19.PAS:413-545, RunItemMenu, on the shared ItemsScreen.
    private sealed class ItemsHost(PoolOfRadianceFrontEnd end) : IItemsHost
    {
        private PoolCharacter Member => end.party[end.current];

        public IReadOnlyList<IPartyMember> Party => end.party;

        public int CurrentIndex => end.current;

        public InterfaceState Interface => end.ViewingState;

        public byte TextDelay => end.TextDelay;

        // OVL19.PAS:437-458: items are used in camp, on the road and by a fighter who may, never where no magic works; a
        // non-player character's things are not traded or sold.
        public ItemsOffer Offer => new(
            MayUse: Member.Status is CreatureStatus.Okay && !end.NoCasting && end.town is null && end.loot is null &&
                (!end.viewingFight || end.useInFight is not null),
            MayTrade: !Member.IsNonPlayer && !end.viewingFight);

        public IReadOnlyList<string> Rows =>
            [.. Member.Items.Select(item => PoolItemNames.Build(item, readiedColumn: true, DetectsMagic))];

        public string Name(int item) => PoolItemNames.Build(Member.Items[item], readiedColumn: false, DetectsMagic);

        private bool DetectsMagic => PoolItemNames.DetectsMagic(end.party);

        public IStackableItem Item(int item) => Member.Items[item];

        public bool IsReadable(int item) => Member.Items[item].ScrollSpells is not null;

        public bool IsUsable(int item) => PoolItemUse.IsUsable(Member.Items[item]);

        public void DrawListFrame(IndexedCanvas canvas) =>
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 1, 38, 22);

        public IReadOnlyList<string> Ready(int item)
        {
            var chosen = Member.Items[item];
            var (refusal, occupant) = PoolInventory.ToggleReady(Member, chosen, end.baseItems);
            return refusal switch
            {
                PoolReadyRefusal.None =>
                    [.. end.Spells.ItemReadied(end.current, chosen, !chosen.Equipped).Select(line => $"{line.Who.Name} {line.Text}")],
                PoolReadyRefusal.Cursed => [ReadyRules.CursedText],
                PoolReadyRefusal.WrongClass => [ReadyRules.WrongClassText],
                PoolReadyRefusal.HandsFull => [ReadyRules.HandsFullText],
                _ => [ReadyRules.AlreadyUsing(
                    PoolItemNames.Build(occupant!, readiedColumn: false, DetectsMagic))],
            };
        }

        public bool Halve(int item) => PoolInventory.Halve(Member, Member.Items[item]);

        public void Join(int item) => PoolInventory.Join(Member, Member.Items[item]);

        public int TradeTarget { get; set; } = end.current;

        public void ShowTarget(IndexedCanvas canvas, int member) =>
            end.roster.DisplayParty(canvas, end.party, member, end.RosterState, false);

        public bool Give(int item, int member)
        {
            var chosen = Member.Items[item];
            var receiver = end.party[member];
            if (PoolInventory.CannotCarry(receiver, chosen))
            {
                return false;
            }
            var giver = Member;
            giver.Items.RemoveAt(item);
            receiver.Items.Add(chosen);
            PoolCombatValues.Recalculate(receiver, end.baseItems);
            return true;
        }

        public void Drop(int item) => Member.Items.RemoveAt(item);

        // The original has no vault, so Deposit is not offered.
        public void Deposit(int item) => throw new NotSupportedException("There is no vault.");

        // OVL19.PAS:818-880, SellItem: a stack's offer is for twenty to the value.
        // SOURCE DEFECT: OVL19.PAS:842-846 means to leave arrows and quarrels undivided but asks for a type that is both,
        // so every stack is divided.
        public int SalePrice(int item) =>
            ItemServiceRules.SalePrice(Member.Items[item].Value, Member.Items[item].Quantity, 20);

        public bool Sell(int item)
        {
            var price = SalePrice(item);
            Member.Items.RemoveAt(item);
            return PoolShopRules.Sell(Member, end.treasure, (ushort)price);
        }

        public string SaleCurrencyText => " gold pieces for your ";

        public string IdentifyOffer => $"for {PoolShopRules.IdentificationFee} gold pieces i'll identify your ";

        public bool PayIdentify() => PoolShopRules.Pay(Member, end.treasure, PoolShopRules.IdentificationFee);

        public bool HasHiddenName(int item) => ItemServiceRules.HasHiddenName(Member.Items[item].UnidentifiedMask);

        public void Identify(int item) =>
            Member.Items[item].UnidentifiedMask = ItemServiceRules.Identified(Member.Items[item].UnidentifiedMask);

        public void Recalculate() => PoolCombatValues.Recalculate(Member, end.baseItems);
    }

    private sealed class TrainingHost(PoolOfRadianceFrontEnd end) : ITrainingHost
    {
        private byte allowed;
        private IReadOnlyList<int> spells = [];

        private PoolCharacter Member => end.party[end.current];

        public TrainingOffer Plan()
        {
            var plan = PoolTraining.Plan(Member, end.TrainingHall, end.trainingCheat);
            allowed = plan.Allowed;
            var refusal = plan.Outcome switch
            {
                PoolTrainingOutcome.NotConscious => TrainingRefusal.Unconscious,
                PoolTrainingOutcome.CannotPay => TrainingRefusal.CannotPay,
                PoolTrainingOutcome.ClassNotTrained => TrainingRefusal.ClassNotTrained,
                PoolTrainingOutcome.NotEnoughExperience => TrainingRefusal.NotEnoughExperience,
                _ => TrainingRefusal.None,
            };
            return new TrainingOffer(refusal, [.. PoolTraining.Advancing(Member, allowed)
                .Select(which => $"{Member.Level(which) + 1} {PoolOfRadianceSheet.ClassNames[(int)which]}")]);
        }

        public int NameLength => Member.Name.Length;

        public void DrawName(IndexedCanvas canvas, int column, int row) =>
            end.roster.DisplayCreatureName(canvas, Member, column, row, false, InterfaceState.MainMenu);

        public bool LevelUp()
        {
            var choose = PoolTraining.LevelUp(Member, allowed, new DiceRoller(end.random), end.trainingCheat);
            PoolCombatValues.Recalculate(Member, end.baseItems);
            return choose;
        }

        // OVL22.PAS:186-236: a heading before each change of level.
        public IReadOnlyList<VerticalMenuRow> LearnableSpells()
        {
            spells = PoolTraining.LearnableSpells(Member);
            return [.. SpellListLines.InOrder(spells, spell => (byte)ClassTables.Spells[spell].Level)
                .Select(line => line.IsHeading
                    ? new VerticalMenuRow(SpellListLines.LevelLabels[line.Level], Heading: true)
                    : new VerticalMenuRow("  " + SpellNames.All[line.Entry]))];
        }

        public void Learn(int entry) => Member.KnownSpells[spells[entry]] = true;

        public void DrawSpellWindow(IndexedCanvas canvas)
        {
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 1, 38, 22);
            end.roster.DisplayCreatureName(canvas, Member, 1, 1, true, InterfaceState.MainMenu);
        }

        public double MessageMilliseconds => end.TextDelay * 100;
    }

    private sealed class ViewHost(PoolOfRadianceFrontEnd end) : ICharacterViewHost
    {
        private PoolCharacter Member => end.party[end.current];

        public IReadOnlyList<IPartyMember> Party => end.party;

        public int CurrentIndex => end.current;

        public InterfaceState Interface => end.ViewingState;

        public byte TextDelay => end.TextDelay;

        public ViewCharacterOffer Offer => new(
            HasItems: Member.Items.Count > 0, HasSpells: Member.MemorizedSpells.Any(slot => slot.Spell != 0), HasMoney: Member.Coins.Any(amount => amount > 0),
            MayTrade: end.party.Count > 1 && !Member.IsNonPlayer && !end.viewingFight, InVault: false,
            CanHeal: !end.viewingFight && PaladinRules.CanLayOnHands(
                Member.Classes == ClassCombination.Paladin, CreatureStatus.Okay, false, Member.LayOnHandsWait > 0),
            CanCure: PaladinRules.CanCureDisease(
                Member.Classes == ClassCombination.Paladin, Member.Level(CharacterClass.Paladin), CreatureStatus.Okay,
                end.viewingFight, Member.CureWaits.Count));

        public void DrawSheet(IndexedCanvas canvas) => end.DrawSheet(canvas);

        public (int Left, int Right) MoneyBox => (end.sheet.Layout.MoneyLeft, end.sheet.Layout.MoneyRight);

        public void DrawMoney(IndexedCanvas canvas) =>
            end.sheet.PrintMoney(canvas, PoolOfRadianceSheet.Contents(Member, end.baseItems));

        public IReadOnlyList<SheetMoney> Coins =>
            [.. PoolOfRadianceSheet.Contents(Member, end.baseItems).Money.Where(coin => coin.Amount > 0)];

        // OVL19.PAS: coins dropped in a shop or temple go to the pool; elsewhere they are lost.
        public void DropCoins(int coin, ushort amount)
        {
            var kind = Kind(coin);
            PartyMoneyRules.Drop(
                new PoolMoneyHolder(Member), end.treasure.Money, kind,
                Math.Min(amount, Member.Coins[kind]), intoPool: end.Visiting);
        }

        public bool TradeCoins(int coin, int member, ushort amount)
        {
            var kind = Kind(coin);
            return PartyMoneyRules.Trade(
                new PoolMoneyHolder(Member), new PoolMoneyHolder(end.party[member]), kind,
                Math.Min(amount, Member.Coins[kind]));
        }

        public int TradeTarget { get; set; }

        public void ShowTarget(IndexedCanvas canvas, int member) =>
            end.roster.DisplayParty(canvas, end.party, member, end.RosterState, false);

        // The Krynn games' Lay on Hands (PaladinRules): twice the paladin's level, once a day.
        // The temple's Cure Disease; a use is spent whether or not there was one.
        public string CureDisease(int member)
        {
            var target = end.party[member];
            var diseased = PoolTempleRules.NotNeeded(target, PoolCure.Disease) is null;
            PoolTempleRules.CureDisease(target);
            Member.CureWaits.Add(PaladinRules.CureWaitMinutes);
            return diseased ? $"{target.Name} is cured" : $"{target.Name} is unaffected";
        }

        public string LayOnHands(int member)
        {
            var target = end.party[member];
            var healed = PoolDamageRules.Heal(target, PaladinRules.LayOnHandsHitPoints(Member.Level(CharacterClass.Paladin)));
            Member.LayOnHandsWait = PaladinRules.LaidOnHandsMinutes;
            return target.Name + (healed ? " feels better" : " is unaffected");
        }

        // The place among the coins the member holds, as Coins lists them.
        private int Kind(int coin) =>
            Enumerable.Range(0, Member.Coins.Length).Where(kind => Member.Coins[kind] > 0).ElementAt(coin);
    }
}
