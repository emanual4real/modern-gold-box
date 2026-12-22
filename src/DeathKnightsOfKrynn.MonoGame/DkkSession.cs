using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Formats.Scripting;
using DeathKnightsOfKrynn.Presentation;

namespace DeathKnightsOfKrynn.MonoGame;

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

    /// <summary>The party as the scripts have left it.</summary>
    public IReadOnlyList<DeathKnightsCharacter> Party => machine.Party;

    /// <summary>The steel the vault holds (the vault file's money, vault.pas), for the save.</summary>
    public ushort VaultFunds => (ushort)vaultMoney.Steel;

    /// <summary>GDVars.textDelay (gameinit.pas:166, 280): the pause of a timed message is this times 100 ms.</summary>
    public byte TextDelay { get; set; } = 4;

    public int Disk { get; } = disk;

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
            TextDelay);
    }

    /// <summary>The up arrow: the before-move script, a step, the after-move script.</summary>
    public void Step() => Play(Movement.StepWithScripts());

    /// <summary>
    /// The new game's script, not yet played: the window plays it so its text, prompts and pictures are seen and answered
    /// (eclvm.pas:GameLoop starts with script 16).
    /// </summary>
    public IEnumerable<ScriptEvent>? Opening { get; set; }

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
    }

    public PartyMovement Movement { get; } = new(machine);

    /// <summary>The member the menus act on (GDVars.currentCharacter), or -1.</summary>
    public int CurrentCharacter => machine.CurrentIndex;

    /// <summary>zone0^.quitCounter (types.pas:365): at 0x4CF6, three bytes before wildOn.</summary>
    private const ushort QuitCounterAddress = 0x4CF6;

    /// <summary>eclvm.pas:EnterCamp (1389-1405): the script's before-camp entry; the camp menu follows once it has played.</summary>
    public void EnterCamp() => Play(machine.CampScript(false));

    /// <summary>eclvm.pas:EnterCamp (1393-1397): after an interrupted rest, the camp-interrupted entry.</summary>
    public void AfterCamp() => Play(machine.CampScript(true));

    /// <summary>camp.pas:1331-1332: counts a save; true when the rule-book check would come (every tenth).</summary>
    public bool CountSave()
    {
        var counter = machine.Memory[QuitCounterAddress];
        var due = CampRules.CountSave(ref counter);
        machine.Memory[QuitCounterAddress] = counter;
        return due;
    }

    // The vault file (saveload.pas:LoadVault, WriteVaultFile): the money and the items the vault holds, and GDVars.treasureItems, the list
    // the shop sells from and the vault screen works on.
    // Unimplemented: the vault file on disk, so the items last only while the game runs; the money is saved with the game as VaultFunds.
    private readonly List<Item> vaultItems = [];
    private (int Steel, int Gems, int Jewelry) vaultMoney = (vaultFunds, 0, 0);
    private readonly List<Item> treasureItems = [];

    /// <summary>zone0^.difficulty (types.pas:362): 1..5, at 0x4CF4.</summary>
    private const ushort AntiMagicAddress = 0x4BE5;
    private const ushort DifficultyAddress = 0x4CF4;

    /// <summary>The camp's view of the game (camp.pas Alter menu): the party, its order, the difficulty and the text delay.</summary>
    public ICampState Camp => new CampState(this, machine);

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
            if (key == 72)
            {
                machine.SelectCharacter(index <= 0 ? count - 1 : index - 1);
            }
            else if (key == 80)
            {
                machine.SelectCharacter(index >= count - 1 ? 0 : index + 1);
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
            var to = up ? CampRules.OrderMoveUp(party, index) : CampRules.OrderMoveDown(party, index);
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

        public BaseItemTable? BaseItems => machine.BaseItems;

        private CampWork? work;

        public CampWork Work => work ??= machine.BeginCampWork();

        public bool AntiMagic => machine.Memory[AntiMagicAddress] > 0;

        public byte RobeMoon(int robeOrder) => machine.Memory[(ushort)(robeOrder + 0x4CF8)];

        public IReadOnlyList<int> MoonPhases => [machine.Memory[MoonPhaseAddress], machine.Memory[MoonPhaseAddress + 1], machine.Memory[MoonPhaseAddress + 2]];

        public DkkViewScene? Scene => session.Scene;

        public InterfaceState Interface { get; set; } = InterfaceState.Camping;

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
            session.treasureItems.AddRange(session.vaultItems);
            machine.PooledMoney = session.vaultMoney;
        }

        // vault.pas:95: WriteVaultFile on leaving.
        public void WriteVault()
        {
            session.vaultItems.Clear();
            session.vaultItems.AddRange(session.treasureItems);
            session.vaultMoney = machine.PooledMoney;
        }

        public byte PriceLevel => machine.Memory[0x7F6D];

        public byte PartyMoveModifier => machine.Memory[0x7F72];

        public byte Difficulty
        {
            get => machine.Memory[DifficultyAddress];
            set => machine.Memory[DifficultyAddress] = value;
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
    public DkkViewScene? Scene
    {
        get
        {
            var memory = machine.Memory;
            return machine.Map is { } map
                ? new DkkViewScene(
                    map,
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
                    Movement.Searching)
                : null;
        }
    }
}
