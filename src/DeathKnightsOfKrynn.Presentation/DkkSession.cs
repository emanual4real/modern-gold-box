using ModernGoldBox.Scripting;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Camp;
using DeathKnightsOfKrynn.Core.Developer;
using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Formats.Scripting;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>The game being played: the pictures and the script machine's state.</summary>
public sealed class DkkSession(
    DkkGraphics graphics,
    ScriptMachine machine,
    int disk,
    ushort vaultFunds)
{
    // gdvars.pas / types.pas:TZone0 addresses.
    private const ushort HourAddress = 0x4BC9;
    private const ushort SkyAAddress = 0x4BFD;
    private const ushort SkyBAddress = 0x4BFE;
    private const ushort MoonPhaseAddress = 0x4CF9;
    private const ushort MinutesAddress = 0x4BC7;
    private const ushort MinuteTensAddress = 0x4BC8;

    public DkkGraphics Graphics { get; } = graphics;

    /// <summary><see cref="ScriptMachine.MemberDowned"/>, for the host's sound.</summary>
    public Action? MemberDowned
    {
        get => machine.MemberDowned;
        set => machine.MemberDowned = value;
    }

    /// <summary>The party as the scripts have left it.</summary>
    public IReadOnlyList<DeathKnightsCharacter> Party => machine.Party;

    /// <summary>zone0^.vaultFunds: the steel (times 100) the vault starts with when it has no file yet.</summary>
    public ushort VaultFunds { get; private set; } = vaultFunds;

    /// <summary>The vault file's place; null keeps the vault in memory only (tests).</summary>
    public DkkVaultStore? VaultStore { get; set; }

    /// <summary>saveload.pas:SaveGame (955-958): a saved game makes the pending vault the vault.</summary>
    public void CommitVault(string key)
    {
        try
        {
            VaultStore?.Commit(key);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save the vault: {exception.Message}");
        }
    }

    /// <summary>GDVars.textDelay (gameinit.pas:166, 280): the pause of a timed message is this times 100 ms.</summary>
    public byte TextDelay { get; set; } = 4;

    /// <summary>GDVars.recentlySaved (gameinit.pas:188 and 301, saveload.pas:965, eclvm.pas:1404).</summary>
    public bool RecentlySaved { get; set; }

    public int Disk => machine.Disk;

    /// <summary>GDVars.partyDefeated: the game is over.</summary>
    public bool PartyDefeated => machine.PartyDefeated;

    /// <summary>The game as it stands, for saving.</summary>
    public DkkGameSave ToSave()
    {
        var memory = machine.Memory;
        var (zone0, zone1, zone2) = memory.SaveZones();
        return new(
            Disk,
            machine.ScriptId,
            memory.X,
            memory.Y,
            memory.Facing,
            memory.Event,
            memory.WallAhead,
            Graphics.LoadedWallSets.ToArray(),
            zone0,
            zone1,
            zone2,
            Party,
            VaultFunds,
            machine.CurrentIndex,
            TextDelay,
            AtPartyMenu,
            machine.Explored.MapIds
                .Select(id => new DkkExploredMap(id, machine.Explored.Export(id), machine.Explored.ExportDoors(id)))
                .ToArray());
    }

    /// <summary>
    /// The game has not begun: the party menu is still open, so a save made now loads back to the party menu with this party.
    /// </summary>
    // PORT DEFECT: saveload.pas:SaveGame from chargen.pas:205 saves the unstarted game's memory, and LoadGame resumes it. The port records
    // that the party menu was open (the game's script has not run) and loads back to the party menu, so Begin Adventuring starts the game.
    public bool AtPartyMenu { get; set; }

    /// <summary>The up arrow: the before-move script, a step, the after-move script.</summary>
    public void Step() => Play(Movement.StepWithScripts());

    /// <summary>
    /// The new game's script, not yet played: the window plays it so its text, prompts and pictures are seen and answered
    /// (eclvm.pas:GameLoop starts with script 16).
    /// </summary>
    public IEnumerable<ScriptEvent>? Opening { get; set; }

    /// <summary>The characters on disk, which the party menu adds from, saves to and deletes from.</summary>
    public IPartyRoster? Roster { get; set; }

    /// <summary>The party menu comes first (chargen.pas:MainMenu): the game starts when the player begins adventuring.</summary>
    public bool PartyMenu { get; set; }

    /// <summary>GDVars.demoMode: the session is the attract demo.</summary>
    public bool IsDemo { get; init; }

    /// <summary>
    /// A saved game was loaded (saveload.pas:LoadGame ends at the party menu, 833): Begin Adventuring continues it rather than starting a
    /// new game.
    /// </summary>
    public bool ContinueOnBegin { get; set; }

    /// <summary>The party menu's party was emptied: the next Begin Adventuring starts a new game.</summary>
    public void ResetGame()
    {
        ContinueOnBegin = false;
        // gameinit.pas:280, 283, 323-324: the game speed, the automap, and the pending vault and its letter.
        TextDelay = 4;
        RecentlySaved = false;
        AutomapOn = false;
        VaultFunds = 0;
        vault = null;
        treasureItems.Clear();
        try
        {
            VaultStore?.Discard();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not discard the vault: {exception.Message}");
        }
        machine.ResetGameState();
    }

    /// <summary>
    /// Begin Adventuring: the new game's script, or after a load the saved script's main entry (eclvm.pas:GameLoop), is ready to play.
    /// </summary>
    public void BeginNewGame()
    {
        AtPartyMenu = false;
        Opening = ContinueOnBegin ? machine.ContinueSaved() : machine.StartNewGame();
        ContinueOnBegin = false;
    }

    /// <summary>Where a script's events go to be shown; the window sets it. With none, <see cref="Play"/> answers by itself.</summary>
    public Action<IEnumerable<ScriptEvent>>? Host { get; set; }

    /// <summary>
    /// Plays what a script asks for until it ends. With a host, it shows the events and answers them; without, a question is answered no and
    /// a menu takes its first choice. A script that reaches a command that is not ported stops there and the game goes on.
    /// </summary>
    // Unimplemented without a host: the story's text, pictures and the fight (eclvm.pas EclPrint, EclPicture, EclMenu, EclCombat).
    public void Play(IEnumerable<ScriptEvent> events)
    {
        if (Host is { } host)
        {
            host(events);
            return;
        }
        try
        {
            foreach (var item in events)
            {
                switch (item)
                {
                    case YesNoEvent question:
                        question.Yes = false;
                        break;
                    case WallSetsEvent wallSets:
                        Graphics.Apply(wallSets);
                        break;
                }
            }
        }
        catch (NotSupportedException exception)
        {
            Console.Error.WriteLine($"A script stopped: {exception.Message}");
        }
        MarkExplored();
    }

    /// <summary>Marks where a script has left the party, for the area map.</summary>
    public void MarkExplored() => machine.MarkExplored();

    public PartyMovement Movement { get; } = new(machine);

    /// <summary>The member the menus act on (GDVars.currentCharacter), or -1.</summary>
    public int CurrentCharacter => machine.CurrentIndex;

    /// <summary>zone0^.quitCounter (types.pas:365): at 0x4CF6, three bytes before wildOn.</summary>
    private const ushort QuitCounterAddress = 0x4CF6;

    /// <summary>eclvm.pas:EnterCamp (1389-1405): the script's before-camp entry; the camp menu follows once it has played.</summary>
    public void EnterCamp() => Play(machine.CampScript(false));

    /// <summary>eclvm.pas:EnterCamp (1393-1397): after an interrupted rest, the camp-interrupted entry.</summary>
    public void AfterCamp() => Play(machine.CampScript(true));

    /// <summary>The rest in a camp a script opened was interrupted: its camp-interrupted entry runs as the script goes on.</summary>
    public void ScriptCampInterrupted() => machine.ScriptCampInterrupted = true;

    /// <summary>camp.pas:1331-1332: counts a save; true when the rule-book check would come (every tenth).</summary>
    public bool CountSave()
    {
        var counter = machine.Memory[QuitCounterAddress];
        var due = CampRules.CountSave(ref counter);
        machine.Memory[QuitCounterAddress] = counter;
        return due;
    }

    // The vault the game has seen or written (saveload.pas:LoadVault, WriteVaultFile) and GDVars.treasureItems, the list the shop sells
    // from and the vault screen works on. Null until the vault is written; then it is what the file holds.
    private DkkVault? vault;
    private readonly List<Item> treasureItems = [];

    /// <summary>zone0^.difficulty (types.pas:362): 1..5, at 0x4CF4.</summary>
    private const ushort AntiMagicAddress = 0x4BE5;
    private const ushort DifficultyAddress = 0x4CF4;

    /// <summary>The camp's view of the game (camp.pas Alter menu): the party, its order, the difficulty and the text delay.</summary>
    public ICampState Camp => new CampState(this, machine);

    // GDVars.interfaceState is one global: it is kept here, because each read of Camp is a new view of the game.
    private InterfaceState campInterface = InterfaceState.Camping;

    /// <summary>The developer console's view of the game (a port-only testing aid).</summary>
    public IDeathKnightsDeveloperContext DeveloperContext => new Developer(machine);

    private sealed class Developer(ScriptMachine machine) : IDeathKnightsDeveloperContext
    {
        public IReadOnlyList<DeathKnightsCharacter> Party => machine.Party;

        public BaseItemTable? BaseItems => machine.BaseItems;

        public IReadOnlyList<ModernGoldBox.Core.Items.Item?> Templates => machine.ItemTemplates ?? [];

        public byte PartyMoveModifier => machine.Memory[0x7F72];

        public void WithEngine(DeathKnightsCharacter member, Action<EffectEngine, RoundCreature> rule)
        {
            var work = machine.BeginCampWork();
            work.Refresh();
            rule(work.Engine, work.Creatures.First(creature => ReferenceEquals(creature.Character, member)));
            work.Commit();
        }
    }

    private sealed class CampState(DkkSession session, ScriptMachine machine) : ICampState
    {
        public IReadOnlyList<DeathKnightsCharacter> Party => machine.Party;

        public int CurrentIndex => machine.CurrentIndex;

        // viewchar.pas:SelectAdjacentCharacter (1112-1138): Up goes to the member before (the last from the first), Down to the next.
        public void SelectAdjacent(byte key)
        {
            var count = machine.Party.Count;
            if (count == 0)
            {
                return;
            }
            var index = machine.CurrentIndex;
            var chosen = PartyOrder.Adjacent(count, index, key);
            if (chosen != index)
            {
                machine.SelectCharacter(chosen);
            }
        }

        public void MoveCurrent(bool up)
        {
            var party = machine.Party.ToList();
            var index = machine.CurrentIndex;
            if (index < 0)
            {
                return;
            }
            var to = up ? PartyOrder.MoveUp(party, index) : PartyOrder.MoveDown(party, index);
            machine.Party = party;
            machine.SelectCharacter(to);
        }

        public DeathKnightsCharacter? Current
        {
            get => machine.CurrentCharacter;
            set
            {
                if (value is not null && machine.CurrentIndex >= 0)
                {
                    machine.ReplaceMember(machine.CurrentIndex, value);
                }
            }
        }

        public void ReplaceMember(int index, DeathKnightsCharacter character) => machine.ReplaceMember(index, character);

        public void RemoveCurrent() => machine.RemoveCurrent();

        public void ResetGame() => session.ResetGame();

        public void AddMember(DeathKnightsCharacter character) => machine.AddMember(character);

        public ModernGoldBox.Core.Items.Item? ItemTemplate(int kind) => machine.ItemTemplate(kind);

        public byte TrainMask
        {
            get => machine.Memory[0x7EA8];
            set => machine.Memory[0x7EA8] = value;
        }

        public void SelectMember(int index) => machine.SelectCharacter(index);

        public IPartyRoster? Roster => session.Roster;

        public BaseItemTable? BaseItems => machine.BaseItems;

        private CampWork? work;

        public CampWork Work => work ??= machine.BeginCampWork();

        public void ResetHealTicks() => Work.Time.HealTicks = 0;

        public bool AntiMagic => machine.Memory[AntiMagicAddress] > 0;

        public byte RobeMoonPhase(byte robeOrder) => machine.Memory[(ushort)(robeOrder + 0x4CF8)];

        public IReadOnlyList<int> MoonPhases => [machine.Memory[MoonPhaseAddress], machine.Memory[MoonPhaseAddress + 1], machine.Memory[MoonPhaseAddress + 2]];

        public DkkViewScene? Scene => session.Scene;

        public InterfaceState Interface
        {
            get => session.campInterface;
            set => session.campInterface = value;
        }

        public (int Steel, int Gems, int Jewelry) PooledMoney
        {
            get => machine.PooledMoney;
            set => machine.PooledMoney = value;
        }

        public IList<Item> TreasureItems => session.treasureItems;

        // vault.pas:30-36: the treasure list and the pool are the vault's, from its file.
        public void LoadVault()
        {
            session.treasureItems.Clear();
            DkkVault? held = session.vault;
            try
            {
                held ??= session.VaultStore?.Load();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Console.Error.WriteLine($"Could not read the vault: {exception.Message}");
            }
            if (held is null)
            {
                // saveload.pas:1006-1015: with no file, the zone's vaultFunds times 100 steel.
                var pool = new MoneyPool();
                SaveRules.VaultFromFunds(session.VaultFunds, pool);
                machine.PooledMoney = ((int)pool.Coins[MoneyRules.Steel], 0, 0);
                return;
            }
            session.treasureItems.AddRange(held.Items);
            machine.PooledMoney = ((int)held.Steel, (int)held.Gems, (int)held.Jewelry);
        }

        // vault.pas:95: WriteVaultFile on leaving.
        public void WriteVault()
        {
            var (steel, gems, jewelry) = machine.PooledMoney;
            session.vault = new DkkVault(steel, gems, jewelry, session.treasureItems.ToArray());
            try
            {
                session.VaultStore?.WritePending(session.vault);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Console.Error.WriteLine($"Could not write the vault: {exception.Message}");
            }
        }

        public byte PriceLevel => machine.Memory[0x7F6D];

        public byte PartyMoveModifier => machine.Memory[0x7F72];

        public byte Difficulty
        {
            get => machine.Memory[DifficultyAddress];
            set => machine.Memory[DifficultyAddress] = value;
        }

        public bool RecentlySaved
        {
            get => session.RecentlySaved;
            set => session.RecentlySaved = value;
        }

        public byte TextDelay
        {
            get => session.TextDelay;
            set => session.TextDelay = value;
        }
    }

    /// <summary>The Search word.</summary>
    public void ToggleSearch() => Movement.ToggleSearch();

    /// <summary>The Look word: a turn of time and the after-move script run once.</summary>
    public void Look()
    {
        Movement.BeginLook();
        Play(machine.Look());
    }

    /// <summary>An overland arrow: the facing, then the step with its scripts.</summary>
    public void StepOverland(int direction)
    {
        Movement.FaceOverland(direction);
        Play(Movement.StepWithScripts());
    }

    /// <summary>The exploration view of where the party stands, or null when no map is loaded.</summary>
    public DkkViewScene? Scene => machine.Map is null ? null : PlaceScene;

    /// <summary>
    /// Where the party stands, with the map when one is loaded: the camp, shop, temple and vault screens draw it on the overland map too
    /// (charhlp.pas:DisplayNoncombatInterface 1511-1545, whose PrintMiscInfo reads only the position and the time).
    /// </summary>
    /// <summary>GDVars.automapOn (explore.pas:112): the 3D view shows the automap; mapview.pas:75 turns it off where the area locks it.</summary>
    public bool AutomapOn { get; set; }

    /// <summary>Whether the area forbids the area map (zone0.automapLock).</summary>
    // DECIDED (user, 2027-01-01): ECL1 script 33 locks the map in Vingaard (explore.pas:111, mapview.pas:75); the port
    // shows it there. The coordinates stay hidden, as the lock hides them (charhlp.pas:1563).
    private bool AreaMapLocked =>
        machine.Memory[PartyMovement.AutomapLockAddress] != 0 && machine.ScriptId != VingaardScript;

    private const byte VingaardScript = 33;

    /// <summary>
    /// explore.pas:108-113, the Area word: flips the automap when the area does not lock it (zone0.automapLock = 0); false when locked.
    /// </summary>
    // PORT DEFECT: explore.pas:108 also allows the automap when ParamStr(2) is the debug password; the port has no such argument.
    public bool ToggleAutomap()
    {
        if (AreaMapLocked)
        {
            return false;
        }
        AutomapOn = !AutomapOn;
        return true;
    }

    public DkkViewScene PlaceScene
    {
        get
        {
            var memory = machine.Memory;
            return new DkkViewScene(
                machine.Map,
                memory.X,
                memory.Y,
                memory.Facing,
                memory.Event,
                memory[SkyAAddress],
                memory[SkyBAddress],
                memory[HourAddress],
                [memory[MoonPhaseAddress], memory[MoonPhaseAddress + 1], memory[MoonPhaseAddress + 2]],
                machine.ScriptId,
                memory[MinuteTensAddress],
                memory[MinutesAddress],
                memory[PartyMovement.AutomapLockAddress] != 0,
                Movement.Searching,
                AutomapOn && !AreaMapLocked && !Movement.Overland,
                machine.MapId,
                machine.Explored,
                machine.SpottedDoors);
        }
    }
}
