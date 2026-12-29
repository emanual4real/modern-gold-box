using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Scripting;
using ModernGoldBox.Formats;
using ModernGoldBox.Scripting;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Formats.Scripting;

/// <summary>The five places a script is entered at, in the order of its header (OVL07.PAS:InitScript, 156-166).</summary>
public enum PoolScriptEntry
{
    Step,
    Search,
    BeforeCamp,
    CampInterrupted,
    Initial,
}

/// <summary>A script opens a shop, which sells the machine's treasure.</summary>
public sealed record ShopVisitEvent : ScriptEvent;

/// <summary>
/// Command 36 with monsters added: a fight. The script stops after it, as the fight is not ported.
/// </summary>
/// <param name="Morale">The monsters' morale (word $6DC6).</param>
/// <param name="Distance">How many cells ahead the monsters start (word $6DC1).</param>
public sealed record BattleEvent(
    IReadOnlyList<PoolCharacter> Party, IReadOnlyList<EncounterGroup> Groups, int Distance, int Morale, int TileSet,
    byte ScriptBlock) : ScriptEvent;

/// <summary>A script opens a temple.</summary>
public sealed record TempleVisitEvent : ScriptEvent;

/// <summary>A script opens the party menu, which trains the classes of <paramref name="Classes"/> (the game's word 680).</summary>
public sealed record TrainingHallEvent(byte Classes) : ScriptEvent;

/// <summary>A member has joined the party, so its list is to be drawn again.</summary>
public sealed record PartyChangedEvent : ScriptEvent;

/// <summary>A script lays treasure before the party, with nothing to fight.</summary>
public sealed record TreasureFoundEvent : ScriptEvent;

/// <summary>A script makes the party camp, and ends.</summary>
public sealed record CampVisitEvent : ScriptEvent;

/// <summary>Monsters a script added to the coming fight (command 11), and the CPIC block of their combat picture.</summary>
public sealed record EncounterGroup(IReadOnlyList<PoolCharacter> Members, byte Picture);

/// <summary>Runs Pool of Radiance's scripts (OVL03.PAS). A command not handled yet stops with an error.</summary>
// Unimplemented: every command but those of ScriptInterpreter and the text, menu, input and picture commands
// (OVL03.PAS:DispatchCommand, 2166).
public sealed class PoolScriptMachine : ScriptInterpreter
{
    // The addresses ScanPartyCommand knows (OVL03.PAS:ScanPartyCommand): a member's third thief skill and movement.
    private const ushort ScanThiefSkill = 0x6BA7, ScanMovement = 0x6C1B;

    private const ushort SurpriseAddress = 0x6DCB;

    /// <summary>GameVars2 words 714, 738 and 876: searching, and the temple and shop a script asks for.</summary>
    private const ushort SearchingAddress = 0x6DCA, TempleRequestAddress = 0x6DE2, ShopRequestAddress = 0x6E6C;

    // OVL17.PAS:501: a party of more than seven takes no monster.
    private const int MaximumPartyBeforeJoining = 7;

    /// <summary>A monster of the set, as a character, or null when the set has none of the number.</summary>
    public Func<int, byte, PoolCharacter?> Monsters { get; set; } = (_, _) => null;

    // OVL05.PAS:28-36: the battle's outcome, the combatants removed, no item loot, fixed experience, and three words
    // of unknown meaning.
    private static readonly ushort[] ClearedAfterBattle = [0x6DC7, 0x6DC8, 0x6DE3, 0x6DE6, 0x6E70, 0x6E71, 0x6E72];

    // OVL16.PAS:45, TrainableClassesWord: word 680 of the second block.
    private const ushort TrainableClassesAddress = 0x6DA8;

    private const byte RandomTreasure = 0x80, NoItems = 0xFF;

    private const byte EncounterMenuCommand = 41, AttitudeCommand = 44;

    // OVL03.PAS:156, AttitudeMenu.
    private static readonly string[] Attitudes = ["HAUGHTY", "SLY", "NICE", "MEEK", "ABUSIVE"];

    // OVL07.PAS:MovementRange: the effects that double and halve a member's movement.
    private const byte HasteEffect = 0x27, SlowEffect = 0x2A;

    /// <summary>Game variable 197: the GEO block of the loaded map.</summary>
    private const ushort MapBlockAddress = 0x49C5;

    /// <summary>Game variable 230: the 3D wall view is shown.</summary>
    private const ushort WallViewAddress = 0x49E6;

    /// <summary>GameVars2 words 704 and 705: the encounter's farthest and present distance.</summary>
    private const ushort EncounterLimitAddress = 0x6DC0, StepsAheadAddress = 0x6DC1, MoraleAddress = 0x6DC6;
    private bool fightShown;

    private MonsterEvent? encounter;
    private readonly List<EncounterGroup> monsters = [];
    private (byte[] Block, byte Number)? start;

    /// <summary>Game variable 242: the block of the script that is running.</summary>
    private const ushort ScriptBlockAddress = 0x49F2;

    // OVL03.PAS:2255-2272: the blocks that show the map of the land in place of the 3D view.
    private const byte FirstLandBlock = 0x19, LastLandBlock = 0x1B;

    // The tile set the running block came from.
    private byte blockTileSet;
    private readonly IRandom random;
    // OVL03.PAS:RunWilderness keeps the member selected at the last key, which the end of a script selects again after the
    // select-character command.
    private PoolCharacter? reselect;
    private bool reselectPending;
    private readonly EclScriptCodec header = new(PoolOfRadianceEcl.Layout, PoolOfRadianceEcl.CodeBase);

    public PoolScriptMachine(IRandom random)
        : this(random, new PoolScriptMemory())
    {
    }

    private PoolScriptMachine(IRandom random, PoolScriptMemory memory)
        : base(memory, PoolOfRadianceEcl.Layout, PoolOfRadianceEcl.SkipLayout, random, PoolOfRadianceEcl.CodeBase)
    {
        Memory = memory;
        this.random = random;
    }

    public PoolScriptMemory Memory { get; }

    /// <summary>The wall of a cell facing a way, 0 for none, which the host reads from its map (OVL29.PAS:WallIdAt).</summary>
    public Func<int, int, MapFacing, byte> WallAt { get; set; } = (_, _, _) => 0;

    /// <summary>The number of the running block in its ECL archive.</summary>
    public byte Block { get; private set; }

    /// <summary>A script has started another block (ScriptBlockStarted); the host steps the area and clears this.</summary>
    public bool BlockStarted { get; set; }

    /// <summary>A block of an ECL archive by tile set and number, or null when there is none.</summary>
    public Func<int, byte, byte[]?> Blocks { get; set; } = (_, _) => null;

    /// <summary>The treasure lying before the party, which a shop sells.</summary>
    public PoolTreasure Treasure { get; } = new();

    /// <summary>The items of a block of an ITEM archive by tile set and number, or null when there is none.</summary>
    public Func<int, byte, IReadOnlyList<Item>?> ItemBlocks { get; set; } = (_, _) => null;

    /// <summary>The monsters waiting to be fought.</summary>
    // PORT DEFECT: OVL03.PAS:474-540 adds them to the end of the party list until the fight or command 28, so the
    // commands that walk the party would see them; the port keeps them apart.
    public IReadOnlyList<EncounterGroup> EncounterMonsters => monsters;

    /// <summary>A command of the player starts (OVL03.PAS:RunWilderness keeps the running block in its word).</summary>
    public void BeginCommand()
    {
        Memory[ScriptBlockAddress] = Block;
        BlockStarted = false;
    }

    /// <summary>
    /// What a saved game keeps. The running block is in its word by the time the camp can be reached (OVL03.PAS:2348).
    /// </summary>
    public PoolScriptState Snapshot()
    {
        Memory[ScriptBlockAddress] = Block;
        return Memory.Snapshot();
    }

    /// <summary>Loads a script block and resets the machine and the script's own variables (OVL07.PAS:LoadEcl and InitScript, 134-200).</summary>
    /// <param name="block">A block of an ECL archive, its two-byte prefix included.</param>
    /// <param name="number">The block's number in its archive.</param>
    public void Load(byte[] block, byte number = 0)
    {
        ArgumentNullException.ThrowIfNull(block);
        start = ([.. block], number);
        Enter(block, number);
        Memory[ScriptBlockAddress] = number;
        monsters.Clear();
        BlockStarted = false;
        reselectPending = false;
    }

    private void Enter(byte[] block, byte number)
    {
        Memory.LoadCode(block.AsSpan(2));
        Block = number;
        blockTileSet = Memory.TileSet;
        Initialize(keepVariables: false);
    }

    /// <summary>Goes back to the loaded block with every variable zero, as in a game not yet played.</summary>
    public void Restart()
    {
        Memory.Clear();
        Treasure.Clear();
        var (block, number) = start ?? throw new InvalidOperationException("No script is loaded.");
        Load(block, number);
    }

    /// <summary>
    /// Takes up a saved game's script, keeping its variables (OVL16.PAS:276-279 sets SkipAreaScriptLoad for a game saved
    /// in play, so OVL03.PAS:2326 does not load the script again).
    /// </summary>
    public void Resume(PoolScriptState state)
    {
        Memory.Restore(state);
        Treasure.Clear();
        monsters.Clear();
        Block = (byte)Memory[ScriptBlockAddress];
        blockTileSet = Memory.TileSet;
        BlockStarted = false;
        reselectPending = false;
        Initialize(keepVariables: true);
    }

    // OVL07.PAS:InitScript (134-180).
    private void Initialize(bool keepVariables)
    {
        // The header reader wants the two bytes an archive block starts with.
        var parsed = header.Read([0, 0, .. Memory.Code.Span]);
        Begin(new(parsed.EntryPoints, Memory.Code, parsed.HeaderLength));
        Memory.ActiveCleared = false;
        Memory.NameCleared = false;
        // Spells are allowed again, the 3D view is shown, and the words the engine marks are reset.
        Memory[0x49E5] = 0;
        Memory[WallViewAddress] = 1;
        Memory[0x6DE1] = 0xFF;
        Memory[0x6DD2] = 0;
        Memory[0x6DD3] = 0;
        if (keepVariables)
        {
            return;
        }
        for (ushort address = 0x4A00; address < 0x4A20; address++)
        {
            Memory[address] = 0;
        }
        for (ushort address = 0x6E79; address <= 0x6E82; address++)
        {
            Memory[address] = 0;
        }
    }

    /// <summary>Runs from an entry point until the script ends (OVL03.PAS:RunScriptFrom, 2225).</summary>
    /// <returns>What the script shows and asks, one at a time; a question is answered on the event before the next is asked for.</returns>
    public IEnumerable<ScriptEvent> Run(PoolScriptEntry entry)
    {
        Next = EntryPoint((int)entry);
        Stopped = false;
        reselect = Memory.Character;
        // Scripts loop on their menus, so only a run with nothing to show is bounded.
        var silent = 0;
        while (!Stopped)
        {
            var instruction = Fetch();
            var prompt = LoadOperandStrings(instruction);
            if (instruction.Opcode == EncounterMenuCommand)
            {
                silent = 0;
                foreach (var item in RunEncounterMenu(instruction))
                {
                    yield return item;
                }
                continue;
            }
            if (fightShown)
            {
                fightShown = false;
                throw new NotSupportedException("Fights are not ported.");
            }
            var raised = TryExecuteShared(instruction) ? null : Execute(instruction, prompt);
            if (raised is null)
            {
                if (++silent > 100_000)
                {
                    throw new InvalidOperationException($"A script runs without end at 0x{instruction.Address:X4}.");
                }
                continue;
            }
            silent = 0;
            yield return raised;
            Answer(instruction, raised);
        }
    }

    private ScriptEvent? Execute(EclInstruction instruction, string prompt)
    {
        var operands = instruction.Operands;
        switch (instruction.Opcode)
        {
            // OVL03.PAS:AddEncounterGroupCommand (440-541).
            case 11:
                AddMonsters((byte)Value(operands[0]), (byte)Value(operands[1]), (byte)Value(operands[2]));
                return null;
            // OVL03.PAS:ChooseAttitudeCommand (1689-1710).
            case AttitudeCommand:
                return new MenuEvent(Vertical: false, " ", Attitudes);
            case 10:
                SelectCharacter((byte)Value(operands[0]));
                return null;
            case 36:
                return VisitTown();
            case 54:
                return AddComputerMember((byte)Value(operands[0]), (byte)Value(operands[1]));
            case 56:
                return SpecialScreen((byte)Value(operands[0]));
            case 39:
                LayOutTreasure(operands);
                return null;
            // OVL03.PAS:ComputePartyValueCommand: the party's strength, in a byte.
            case 29:
                Memory[operands[0].Value] = PartyStrength();
                return null;
            case 30:
                ScanParty(operands);
                return null;
            // OVL03.PAS:CheckPartyHasRangerCommand: the second word is always 0.
            case 34:
                var ranger = Members.Any(member => member.Classes is ClassCombination.Ranger or ClassCombination.ClericRanger);
                Memory[operands[0].Value] = (ushort)(ranger ? 1 : 0);
                Memory[operands[1].Value] = 0;
                return null;
            case 35:
                Memory[SurpriseAddress] = ScriptPartyRules.Surprise(
                    (byte)Value(operands[0]), (byte)Value(operands[1]), (byte)Value(operands[2]), (byte)Value(operands[3]),
                    () => random.Next(1, 6));
                return null;
            // OVL03.PAS:ComparePartyItemCommand: equal when a member carries an item of the kind.
            case 50:
                var kind = (byte)Value(operands[0]);
                ScriptComparison.SetMatch(Comparison, Members.Any(member => member.Items.Any(item => item.Type == kind)));
                return null;
            // OVL03.PAS:PassTimeCommand: minutes pass.
            // SOURCE DEFECT (C# requirement): the source takes the operand whose number is in a variable it has not set
            // (OperandValue(Amount)); the port takes the command's one operand.
            case 52:
                if (Memory.Party is { } travellers)
                {
                    Memory.SetClock(travellers.PassMinutes((byte)Value(operands[0])));
                }
                return null;
            // SOURCE DEFECT: OVL03.PAS:FindMemorizedSpellCommand keeps only the low byte of the two addresses it writes to,
            // where nothing is stored, so the command has no effect.
            case 59:
                return null;
            case 32:
                StartBlock((byte)Value(operands[0]));
                return null;
            // OVL03.PAS:LoseMoneyAndItemsCommand (1432-1464): mode 0 is the selected member, another the whole party.
            case 40:
                LoseMoneyAndItems((byte)Value(operands[0]), (byte)Value(operands[1]));
                return null;
            // OVL03.PAS:ChoosePartyMemberCommand (1935-1943).
            // DECIDED (user, 2026-12-29): the shared prompt chooses the member by Up and Down; RES12.PAS:1706 (SelectPartyMember) uses
            // Home and End.
            case 57:
                return new WhoEvent(IsString(operands[0]) ? Strings[0] : Value(operands[0]).ToString());
            // OVL03.PAS:ShowEncounterCommand (418-438): a sprite, how far away it may start, and its close-up.
            case 12:
                var sprite = (byte)Value(operands[0]);
                var limit = Value(operands[1]);
                var close = (byte)Value(operands[2]);
                var steps = (ushort)Math.Min(StepsAhead(), limit);
                Memory[EncounterLimitAddress] = limit;
                Memory[StepsAheadAddress] = steps;
                encounter = new(sprite, close, (byte)steps);
                return encounter;
            // OVL03.PAS:ApproachEncounterCommand (543-558): one step nearer.
            case 13:
                if (Memory[StepsAheadAddress] == 0 || encounter is null)
                {
                    return null;
                }
                Memory[StepsAheadAddress]--;
                encounter = encounter with { Distance = (byte)Memory[StepsAheadAddress] };
                return encounter;
            // OVL03.PAS:ClearEncounterCommand (955-978): the encounter's monsters and loot.
            case 28:
                monsters.Clear();
                Treasure.Clear();
                return null;
            // OVL03.PAS:ShowCloseUpCommand (560-595): a picture, or 255 for none.
            case 14:
                return new PictureEvent((byte)Value(operands[0]));
            // OVL03.PAS:ReadNumberCommand and ReadStringCommand (597-633): the first operand is not used.
            case 15:
                return new InputNumberEvent();
            case 16:
                return new InputStringEvent();
            // OVL03.PAS:ShowTextCommand (635-655): 17 goes on from the cursor, 18 starts a new page.
            case 17 or 18:
                return new TextEvent(IsString(operands[0]) ? Strings[0] : Value(operands[0]).ToString(), instruction.Opcode == 18);
            // OVL03.PAS:ChooseFromListCommand (855-905).
            case 21:
                return new MenuEvent(Vertical: true, prompt, Strings[..(operands.Count - FixedOperands(21))]);
            // OVL03.PAS:AskMenuCommand (908-953): a lone continue prompt is reworded.
            // DECIDED (user, 2026-12-29): the shared menu highlights a word and Enter chooses it; in OVL07.PAS:AskMenu (806-837) Enter
            // answers only a menu of one word.
            case 43:
                var words = Strings[..(operands.Count - FixedOperands(43))];
                if (words is ["PRESS <RETURN> OR BUTTON TO CONTINUE"])
                {
                    words = ["PRESS <ENTER>/<RETURN> TO CONTINUE"];
                }
                return new MenuEvent(Vertical: false, string.Empty, words);
            // OVL03.PAS:LoadAreaGraphics (738-788): command 33 loads the map, unless the block is 255 or 127.
            // Unimplemented: the combat tile set of its third operand, outside the wall view.
            case 33:
                var map = (byte)Value(operands[0]);
                if (map is 0xFF or 0x7F || Memory[WallViewAddress] == 0)
                {
                    return null;
                }
                Memory[MapBlockAddress] = map;
                return new MapLoadedEvent(map);
            // Command 55 loads wall sets into slots 1 to 3; 127 first loads block 0 into slot 1.
            case 55:
                return new WallSetsEvent(WallSets((byte)Value(operands[0]), (byte)Value(operands[1]), (byte)Value(operands[2])));
            // OVL03.PAS:EngineActionCommand: word $2C90 draws the area view again, $BA03 plays a sound, and a word that
            // names no action does nothing.
            // Unimplemented: the sound, the step forward ($C01E), the wall probe ($C018) and the duels ($8000, $8001).
            case 45 when operands[0].Value == 0x2C90:
                return new PictureEvent(255);
            case 45 when operands[0].Value is not (0xC01E or 0xC018 or 0x8000 or 0x8001):
                return null;
            // OVL03.PAS:RedrawAreaViewCommand: the view takes the place of a picture.
            case 49:
                return new PictureEvent(255);
            case 51:
                return new NewLineEvent();
            case 58:
                return new PauseEvent();
            default:
                throw new NotSupportedException(
                    $"Script command {instruction.Opcode} at 0x{instruction.Address:X4} is not implemented.");
        }
    }

    // OVL03.PAS:LoadAreaGraphics (766-785); words 231 and 232 of the game variables mark a gate, which fills slots 1 and 3.
    private List<WallSetLoad> WallSets(byte first, byte second, byte third)
    {
        if (first == 0x7F)
        {
            return [new(1, 0)];
        }
        if (Memory[0x49E7] != 0 && Memory[0x49E8] != 0)
        {
            return [new(1, first), new(3, third)];
        }
        return new[] { first, second, third }
            .Select((block, index) => new WallSetLoad(index + 1, block == 0xFF ? null : block))
            .ToList();
    }

    // OVL07.PAS:OpenStepsAhead: how many cells ahead of the party have no wall, up to 2; 2 outside the wall view.
    private int StepsAhead()
    {
        if (Memory[WallViewAddress] == 0)
        {
            return 2;
        }
        var (column, row) = (Memory.Column, Memory.Row);
        var steps = 0;
        while (steps < 2 && WallAt(column, row, Memory.Facing) == 0)
        {
            steps++;
            column += Memory.Facing == MapFacing.East ? 1 : Memory.Facing == MapFacing.West ? -1 : 0;
            row += Memory.Facing == MapFacing.South ? 1 : Memory.Facing == MapFacing.North ? -1 : 0;
        }
        return steps;
    }

    private void Answer(EclInstruction instruction, ScriptEvent raised)
    {
        var operands = instruction.Operands;
        switch (raised)
        {
            case MenuEvent menu when instruction.Opcode == AttitudeCommand:
                // The value of the attitude chosen, one of operands 1 to 5, goes to the address of operand 6.
                Store(operands[5], Value(operands[menu.Choice]));
                break;
            case MenuEvent menu:
                // The list menu stores at its first operand, as the prompt menu does.
                Store(operands[0], (ushort)menu.Choice);
                break;
            case InputNumberEvent number:
                Store(operands[1], number.Value);
                break;
            case InputStringEvent line:
                // An empty answer is stored as one space, so the script's string is never empty.
                Memory.WriteString(operands[1].Value, line.Reply.Length == 0 ? " " : line.Reply);
                break;
        }
    }

    // OVL03.PAS:EncounterActionCommand (1483-1665): the monsters are seen, and the party chooses until the script has
    // its outcome.
    // DECIDED (user, 2026-12-29): as in every script menu, Enter chooses the highlighted word; this menu refuses Enter (OVL03.PAS:1555).
    private IEnumerable<ScriptEvent> RunEncounterMenu(EclInstruction instruction)
    {
        var operands = instruction.Operands;
        var (fastest, slowest) = MovementRange();
        var setup = new EncounterMenuSetup(
            (byte)Value(operands[0]), Value(operands[1]), (byte)Value(operands[2]), operands[3].Value,
            [.. Enumerable.Range(4, 5).Select(index => (byte)Value(operands[index]))], Strings[..3],
            (byte)Value(operands[12]), (byte)Value(operands[13]));
        var distance = (ushort)Math.Min(StepsAhead(), setup.WantedDistance);
        Memory[EncounterLimitAddress] = setup.WantedDistance;
        Memory[StepsAheadAddress] = distance;
        encounter = new(setup.SpriteId, setup.PictureId, (byte)distance);
        yield return encounter;

        var state = new EncounterMenuState(setup, distance, Memory[WallViewAddress] != 0, fastest, slowest);
        EncounterMenuStep step;
        do
        {
            if (state.Message is { Length: > 0 } line)
            {
                yield return new TextEvent(line, NewPage: true);
            }
            var menu = new MenuEvent(Vertical: false, string.Empty, state.Options);
            yield return menu;
            step = state.Answer(menu.Choice);
            Memory[StepsAheadAddress] = step.Distance;
            if (step.RedisplayMonster)
            {
                encounter = encounter with { Distance = (byte)step.Distance };
                yield return encounter;
            }
            if (step.Message is { } message)
            {
                yield return new TextEvent(message, NewPage: true);
            }
            if (step.Result is { } result)
            {
                Store(operands[3], result);
            }
        }
        while (step.Repeat);
    }

    // OVL07.PAS:MovementRange: the fastest and slowest member, with haste and slow.
    // DECIDED (user, 2026-12-29): the source starts both from the first member's movement without haste or slow
    // (OVL07.PAS:MovementRange), so a hasted first member still counts as the slowest, and a slowed one as the fastest.
    // The port counts every member the same way.
    private (byte Fastest, byte Slowest) MovementRange()
    {
        var speeds = Members.Select(Speed).ToList();
        return speeds.Count == 0 ? ((byte)0, (byte)0) : (speeds.Max(), speeds.Min());
    }

    private static byte Speed(PoolCharacter member)
    {
        var speed = member.Combat.Movement;
        if (member.Effects.Any(effect => effect.Id == HasteEffect))
        {
            return unchecked((byte)(speed << 1));
        }
        return member.Effects.Any(effect => effect.Id == SlowEffect) ? (byte)(speed >> 1) : speed;
    }

    // OVL03.PAS:AddEncounterGroupCommand.
    // Unimplemented: the CPIC picture, which the battle screen draws.
    private void AddMonsters(byte number, byte count, byte picture)
    {
        var size = MonsterGroupRules.Size(count, monsters.Sum(group => group.Members.Count));
        if (size == 0)
        {
            return;
        }
        var first = LoadMonster(number);
        PoolCompanions.Color(first, Random);
        // The copies take each item and effect to the front of their lists, so theirs are in reverse.
        monsters.Add(new(MonsterGroupRules.Group(first, size, source =>
        {
            var copy = source.Clone();
            copy.Items.Reverse();
            copy.Effects.Reverse();
            return copy;
        }), picture));
    }

    // OVL17.PAS:398-400: a set without the number ends the game.
    private PoolCharacter LoadMonster(byte number) =>
        Monsters(Memory.TileSet, number) ??
            throw new InvalidDataException($"Monster {number} of set {Memory.TileSet} is missing.");

    private IReadOnlyList<PoolCharacter> Members => Memory.Party?.Members ?? [];

    private byte PartyStrength() => unchecked((byte)Members.Sum(member => ScriptPartyRules.Strength(
        member.Level(CharacterClass.Cleric), member.Level(CharacterClass.MagicUser), member.CurrentHitPoints,
        member.Combat.ArmorClass, member.Combat.ToHit)));

    // OVL03.PAS:ScanPartyCommand: whether a member has an effect, or the lowest, highest and average of a value; another
    // address writes nothing.
    private void ScanParty(IReadOnlyList<EclOperand> operands)
    {
        var address = operands[0].Kind == EclOperandKind.WordAddress ? operands[0].Value : Value(operands[0]);
        var effect = (byte)Value(operands[1]);
        var found = false;
        (byte Lowest, byte Highest, byte Average) spread = default;
        switch (address)
        {
            case 0:
                found = Members.Any(member => member.Effects.Any(held => held.Id == effect));
                break;
            case ScanThiefSkill:
                spread = ScriptPartyRules.Spread(Members.Select(member => member.ThiefSkills[2]));
                break;
            case ScanMovement:
                spread = ScriptPartyRules.Spread(Members.Select(member => member.Combat.Movement));
                break;
            default:
                return;
        }
        Memory[operands[2].Value] = spread.Lowest;
        Memory[operands[3].Value] = spread.Highest;
        Memory[operands[4].Value] = spread.Average;
        Memory[operands[5].Value] = (ushort)(found ? 1 : 0);
    }

    // OVL03.PAS:StartEclBlock (709-730): another block of the tile set's scripts takes over, and this run ends. The new
    // script sees the number of the block it was entered from.
    // Unimplemented: the blocks that show the map of the land.
    private void StartBlock(byte number)
    {
        var block = number is < FirstLandBlock or > LastLandBlock ? Blocks(Memory.TileSet, number) : null;
        if (block is null)
        {
            // The script chose the tile set of the block it could not start.
            Memory.TileSet = blockTileSet;
            throw new NotSupportedException($"Script block {number} is not ported.");
        }
        Memory[ScriptBlockAddress] = Block;
        Enter(block, number);
        BlockStarted = true;
        Stopped = true;
    }

    // OVL03.PAS:SelectCharacterCommand (379-415): a place past the end selects nobody new; bit 7 removes the member a script
    // has marked as gone.
    private void SelectCharacter(byte position)
    {
        reselectPending = true;
        if (Memory.Party is not { } party)
        {
            return;
        }
        if ((position & 0x7F) < party.Members.Count)
        {
            party.Selected = position & 0x7F;
        }
        if ((position & 0x80) != 0 && Memory.ActiveCleared && Memory.NameCleared && Memory.Character is { } member)
        {
            if (ReferenceEquals(member, reselect))
            {
                reselectPending = false;
            }
            party.RemoveSelected();
            Memory.ActiveCleared = false;
            Memory.NameCleared = false;
        }
    }

    // SOURCE DEFECT: OVL03.PAS:1444-1446 reads operand 2 again as the chance of losing each item; operand 3 is not used.
    private void LoseMoneyAndItems(byte mode, byte percent)
    {
        if (Memory.Party is not { } party)
        {
            return;
        }
        IEnumerable<PoolCharacter> losers = mode != 0 ? party.Members : Memory.Character is { } selected ? [selected] : [];
        foreach (var member in losers)
        {
            // OVL07.PAS:ScaleMoney (986-995): each of the seven amounts, truncated.
            for (var coin = 0; coin < member.Coins.Length; coin++)
            {
                member.Coins[coin] = unchecked((ushort)(member.Coins[coin] * (100 - percent) / 100));
            }
            if (LoseItems(member, percent))
            {
                party.ItemsChanged(member);
            }
        }
    }

    // OVL07.PAS:LoseItems (1000-1028): each item on the shared theft roll.
    private bool LoseItems(PoolCharacter member, byte chance)
    {
        var lost = false;
        foreach (var item in member.Items.ToArray())
        {
            if (RobberyRules.Takes(ref chance, item.Weight, () => random.Next(1, 100)))
            {
                member.Items.Remove(item);
                lost = true;
            }
        }
        return lost;
    }

    // OVL03.PAS:EndCommand (312).
    protected override void Exit()
    {
        base.Exit();
        if (reselectPending && Memory.Party is { } party && reselect is not null)
        {
            var index = party.Members.ToList().IndexOf(reselect);
            if (index >= 0)
            {
                party.Selected = index;
            }
        }
        reselectPending = false;
    }

    // OVL03.PAS:ReturnCommand (657-670): with no call to go back to, the script goes on after the command.
    protected override void ReturnWithoutCall()
    {
    }

    // OVL03.PAS:CompareBothPairsCommand (673-690) compares four numbers, never strings.
    protected override bool BothPairsMatch(IReadOnlyList<EclOperand> operands)
    {
        ArgumentNullException.ThrowIfNull(operands);
        return Value(operands[0]) == Value(operands[1]) && Value(operands[2]) == Value(operands[3]);
    }

    // OVL03.PAS:AddComputerMemberCommand (1950-1969) and OVL17.PAS:488-530, AddMonsterToParty.
    // Unimplemented: kind $18 joins the monsters' side, which matters in a fight (phase 4).
    private ScriptEvent? AddComputerMember(byte kind, byte morale)
    {
        if (Memory.Party is not { } party)
        {
            return null;
        }
        if (party.Members.Count <= MaximumPartyBeforeJoining)
        {
            var monster = LoadMonster(kind);
            if (!PoolCompanions.CanJoin(monster))
            {
                throw new InvalidDataException($"Monster {kind} of set {Memory.TileSet} cannot join the party.");
            }
            PoolCompanions.Dress(monster, Random);
            party.Join(monster);
        }
        // SOURCE DEFECT: OVL03.PAS:1958-1962 sets the morale even when a party of eight took nobody, which makes the
        // selected character a non-player one.
        if (Memory.Character is { } selected)
        {
            selected.Npc = (byte)((morale >> 1) | PartyAdditionRules.NonPlayer);
        }
        return new PartyChangedEvent();
    }

    // OVL03.PAS:ShowSpecialScreenCommand (2091-2118): 0 the party menu, which is how a script opens a training hall, 9
    // the camp, after which the script ends; any other number does nothing.
    // Unimplemented: 8, the ending narrative.
    private ScriptEvent? SpecialScreen(byte screen)
    {
        if (reselectPending && Memory.Party is { } party && reselect is not null)
        {
            var index = party.Members.ToList().IndexOf(reselect);
            if (index >= 0)
            {
                party.Selected = index;
            }
            reselectPending = false;
        }
        switch (screen)
        {
            case 0:
                return new TrainingHallEvent((byte)Memory[TrainableClassesAddress]);
            case 8:
                throw new NotSupportedException("The ending is not ported.");
            case 9:
                Exit();
                return new CampVisitEvent();
            default:
                return null;
        }
    }

    // OVL03.PAS:RunAreaEventCommand (1189-1232): the fight with the monsters added, or the shop or temple the script asks for.
    // Unimplemented: the fight itself (RunCombat); the script stops after it is shown.
    private ScriptEvent VisitTown()
    {
        if (monsters.Count > 0)
        {
            var battle = new BattleEvent(
                [.. Members], [.. monsters], Memory[StepsAheadAddress], Memory[MoraleAddress], Memory.TileSet, (byte)Block);
            monsters.Clear();
            fightShown = true;
            return battle;
        }
        ScriptEvent visit;
        if (Memory[ShopRequestAddress] == 1)
        {
            Memory[ShopRequestAddress] = 0;
            visit = new ShopVisitEvent();
        }
        else if (Memory[TempleRequestAddress] == 1)
        {
            Memory[TempleRequestAddress] = 0;
            visit = new TempleVisitEvent();
        }
        else
        {
            EndBattle();
            visit = new TreasureFoundEvent();
        }
        // Searching stays; the rest of word 714 goes.
        Memory[SearchingAddress] &= 1;
        return visit;
    }

    // OVL05.PAS:662-705, EndBattle with no fight: the words it clears, and the first member selected
    // (RemoveBattleCombatants, 560-601). The treasure menu is the host's.
    private void EndBattle()
    {
        foreach (var address in ClearedAfterBattle)
        {
            Memory[address] = 0;
        }
        if (Memory.Party is { Members.Count: > 0 } party)
        {
            party.Selected = 0;
        }
    }

    // OVL03.PAS:AddLootCommand (1300-1425): seven kinds of coin, then the items: a block of the tile set's ITEM archive, or
    // from $80 the number of random items above $80. Each item joins the treasure before the others.
    private void LayOutTreasure(IReadOnlyList<EclOperand> operands)
    {
        for (var kind = 0; kind < 7; kind++)
        {
            Treasure.Money[kind] = Value(operands[kind]);
        }
        var block = (byte)Value(operands[7]);
        if (block == NoItems)
        {
            return;
        }
        var items = block >= RandomTreasure
            ? PoolRandomTreasure.Roll(block - RandomTreasure, random)
            : ItemBlocks(Memory.TileSet, block) ?? throw new InvalidDataException($"Item block {block} is missing.");
        foreach (var item in items)
        {
            Treasure.Items.Insert(0, item);
        }
    }
}
