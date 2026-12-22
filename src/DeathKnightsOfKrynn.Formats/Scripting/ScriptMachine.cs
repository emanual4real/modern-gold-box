using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// Runs Death Knights of Krynn's scripts (eclvm.pas). Its command numbers are
/// its own; a command not handled here stops with an error.
/// </summary>
public sealed class ScriptMachine
{
    private readonly List<DeathKnightsCharacter> party = [];
    private readonly CharacterWindow window;

    public const byte NewGameScript = 16;

    // Zone 0 and 1 addresses the engine itself uses (types.pas:TZone0, TZone1).
    public const ushort GeoMapAddress = 0x4BC5;
    public const ushort InDungeonAddress = 0x4BE6;
    public const ushort TargetGateAAddress = 0x4BE7;
    public const ushort TargetGateBAddress = 0x4BE8;
    public const ushort ScriptIdAddress = 0x4BF2;
    public const ushort DifficultyAddress = 0x4CF4;
    private const ushort PreviousXAddress = 0x4BF0;
    private const ushort PreviousYAddress = 0x4BF1;
    private const ushort MoveLockedAddress = 0x7EC9;
    private const ushort RestPeriodAddress = 0x7ED2;
    private const ushort InterruptChanceAddress = 0x7ED3;
    private const ushort LeaveMapAddress = 0x7ED5;
    private const ushort DivisionRemainderAddress = 0x7F3F;

    private readonly Func<byte, byte[]> loadScript;
    private readonly Func<byte, GeoMap> loadMap;
    private readonly IRandom random;
    private readonly EclScriptCodec codec = new(DeathKnightsEclOpcodes.Layout);
    private readonly EclScriptCodec skipCodec = new(DeathKnightsEclOpcodes.SkipLayout);
    private readonly bool[] comparison = new bool[6];
    private readonly Stack<ushort> calls = new();
    // gdvars.pas:680 declares 10; a longer menu would write past them.
    private readonly string[] strings = Enumerable.Repeat(string.Empty, 256).ToArray();
    private EclScript script = null!;
    private ushort next;
    private bool stopped;
    private bool changedScript;

    /// <param name="loadScript">A script block of the disk's ECL archive, its two-byte prefix included.</param>
    /// <param name="loadMap">A map block of the disk's GEO archive.</param>
    public ScriptMachine(Func<byte, byte[]> loadScript, Func<byte, GeoMap> loadMap, IRandom random)
    {
        this.loadScript = loadScript ?? throw new ArgumentNullException(nameof(loadScript));
        this.loadMap = loadMap ?? throw new ArgumentNullException(nameof(loadMap));
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        window = new CharacterWindow(this);
        Memory.Character = window;
    }

    public ScriptMemory Memory { get; } = new();

    /// <summary>The party, in order (GDVars.partyHead and its next links).</summary>
    /// <remarks>A script can change a member, so read this again after one runs.</remarks>
    public IReadOnlyList<DeathKnightsCharacter> Party
    {
        get => party;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            party.Clear();
            party.AddRange(value);
            CurrentIndex = party.Count > 0 ? 0 : -1;
        }
    }

    /// <summary>The position of GDVars.currentCharacter, or -1 with no party.</summary>
    public int CurrentIndex { get; private set; } = -1;

    public DeathKnightsCharacter? CurrentCharacter => CurrentIndex >= 0 ? party[CurrentIndex] : null;

    /// <summary>GDVars.characterNotFound: the last LOAD CHARACTER found no one.</summary>
    public bool CharacterNotFound { get; private set; }

    /// <summary>GDVars.pooledMoney[4..6]: steel, gems and jewelry the party has found.</summary>
    public (int Steel, int Gems, int Jewelry) PooledMoney { get; private set; }

    /// <summary>The item template ids of GDVars.treasureItems, the newest first.</summary>
    // Unimplemented: the item templates (itemTemplates), so a template of type
    // 255, which the source skips (eclvm.pas:1049), is kept here.
    public IReadOnlyList<byte> TreasureItems => treasure;

    private readonly List<byte> treasure = [];

    // eclvm.pas:EclTreasure, lines 1029-1060.
    private void Treasure(IReadOnlyList<EclOperand> operands)
    {
        PooledMoney = (
            PooledMoney.Steel + Value(operands[0]),
            PooledMoney.Gems + Value(operands[1]),
            PooledMoney.Jewelry + Value(operands[2]));
        foreach (var item in operands.Skip(4).Take(Value(operands[3])))
        {
            treasure.Insert(0, (byte)Value(item));
        }
    }

    // eclvm.pas:EclDump (1445-1451) with CharGen.RemoveCreature(False, True)
    // (chargen.pas:1284-1311): the member before the removed one becomes
    // current, or the one after when the first is removed.
    // Unimplemented: redrawing the party and freeing its icon.
    private void RemoveCurrent()
    {
        if (CurrentIndex < 0)
        {
            return;
        }
        party.RemoveAt(CurrentIndex);
        CurrentIndex = party.Count == 0 ? -1 : Math.Max(CurrentIndex - 1, 0);
        // The party size at $7F3E drops by one (chargen.pas:1298).
        Memory[0x7F3E]--;
    }

    // gdconsts.pas:monsterMaxDistIndex and monsterDistIndex, lines 356-358,
    // in zone 1 ($7C00 + $2C0 and $2C1).
    private const ushort MonsterMaxDistanceAddress = 0x7EC0;
    private const ushort MonsterDistanceAddress = 0x7EC1;

    /// <summary>GDVars.loadedMonsterCount: the monsters of the encounter so far.</summary>
    public int LoadedMonsterCount { get; private set; }

    /// <summary>GDVars.undeadCount.</summary>
    public int UndeadCount { get; private set; }

    /// <summary>GDVars.monsterSpriteId (255 for none).</summary>
    public byte MonsterSpriteId { get; private set; }

    /// <summary>GDVars.monsterPictureId.</summary>
    public byte MonsterPictureId { get; private set; }

    /// <summary>GDVars.combatDirectionFlags.</summary>
    public byte CombatDirectionFlags { get; private set; }

    /// <summary>GDVars.iconAnimation: the next combat icon slot, 8 after a clear.</summary>
    public int IconAnimation { get; private set; } = 8;

    /// <summary>Reads a monster by id (saveload.pas:LoadCreatureData); null leaves LOAD MONSTER a stub.</summary>
    public Func<byte, DeathKnightsCharacter>? MonsterSource { get; set; }

    /// <summary>The monsters of the encounter, in load order (the end of the source's party chain).</summary>
    public IReadOnlyList<DeathKnightsCharacter> Monsters => monsters;

    /// <summary>The CPIC picture loaded into each combat icon slot (MapTiles.LoadIconAnim).</summary>
    public IReadOnlyDictionary<int, byte> CombatIcons => combatIcons;

    private const int MonsterLimit = 63;
    private readonly List<DeathKnightsCharacter> monsters = [];
    private readonly Dictionary<int, byte> combatIcons = [];

    // eclvm.pas:EclLoadMonster, lines 383-487.
    // Unimplemented: loading the icon's picture; only the picture id is kept.
    // PORT DEFECT: a monster that is not in MON1CHA stops the game in the
    // source (saveload.pas:570-573); here it is a KeyNotFoundException.
    private void LoadMonster(byte id, byte count, byte pictureId)
    {
        if (LoadedMonsterCount >= MonsterLimit)
        {
            return;
        }
        var creature = MonsterSource!(id);
        var difficulty = Memory[DifficultyAddress];
        // The source's integer arithmetic, kept in a byte (eclvm.pas:405-415).
        if (creature.Combat.Side == 1 && difficulty is > 0 and < 6)
        {
            var hitPoints = (byte)(creature.HitPoints.Current * (difficulty + 1) / 4);
            var maximum = (byte)(creature.HitPoints.Maximum * (difficulty + 1) / 4);
            if (hitPoints == 0 || maximum == 0)
            {
                hitPoints = 1;
                maximum = 1;
            }
            creature = creature with { HitPoints = creature.HitPoints with { Current = hitPoints, Maximum = maximum } };
        }
        if (creature.Combat.LevelUndead != 0)
        {
            UndeadCount++;
        }

        count = count == 0 ? (byte)1 : count;
        var slot = IconAnimation;
        combatIcons[slot] = pictureId;
        DeathKnightsCharacter Placed(DeathKnightsCharacter monster) =>
            monster with { Appearance = monster.Appearance with { PartyOrder = (byte)slot } };

        monsters.Add(Placed(creature));
        LoadedMonsterCount++;
        for (var copies = 2; copies <= count && LoadedMonsterCount < MonsterLimit; copies++)
        {
            // The copy's items and effects are linked newest first, so they
            // come out in reverse order (eclvm.pas:446-472).
            monsters.Add(Placed(creature with
            {
                Items = creature.Items.Reverse().ToArray(),
                Effects = creature.Effects.Reverse().ToArray(),
            }));
            LoadedMonsterCount++;
        }
        IconAnimation++;
    }

    // eclvm.pas:EclSetupMonster, lines 362-382.
    private MonsterEvent SetupMonster(IReadOnlyList<EclOperand> operands)
    {
        MonsterSpriteId = (byte)Value(operands[0]);
        Memory[MonsterMaxDistanceAddress] = (byte)Value(operands[1]);
        MonsterPictureId = (byte)Value(operands[2]);
        CombatDirectionFlags = (byte)Value(operands[3]);
        var distance = MaxMonsterDistance();
        Memory[MonsterDistanceAddress] = Math.Min(distance, Memory[MonsterMaxDistanceAddress]);
        return new MonsterEvent(MonsterSpriteId, MonsterPictureId, Memory[MonsterDistanceAddress]);
    }

    // eclvm.pas:EclApproach, lines 489-500: one step nearer, unless adjacent.
    private MonsterEvent? Approach()
    {
        if (Memory[MonsterDistanceAddress] == 0)
        {
            return null;
        }
        Memory[MonsterDistanceAddress]--;
        return new MonsterEvent(MonsterSpriteId, MonsterPictureId, Memory[MonsterDistanceAddress]);
    }

    // eclvm.pas:EclClearMonsters, lines 846-863.
    private void ClearMonsters()
    {
        UndeadCount = 0;
        LoadedMonsterCount = 0;
        IconAnimation = 8;
        PooledMoney = (0, 0, 0);
        treasure.Clear();
        monsters.Clear();
        combatIcons.Clear();
    }

    // eclmenu.pas:MaxMonsterDist, lines 296-320: how many open cells lie ahead,
    // at most two. Overland it is always two, and it sets the distance itself.
    private byte MaxMonsterDistance()
    {
        if (Memory[InDungeonAddress] == 0)
        {
            Memory[MonsterDistanceAddress] = 2;
            return 2;
        }
        if (Map is not { } map)
        {
            return 0;
        }
        byte distance = 0;
        int x = Memory.X, y = Memory.Y;
        while (distance < 2)
        {
            // View3D.GetWallType (view3d.pas:209-224) reads no wall off the map
            // in scripts 0 and 80 and wraps the coordinates otherwise.
            var offMap = x is < 0 or > 15 || y is < 0 or > 15;
            var wall = offMap && ScriptId is 0 or 80
                ? (byte)0
                : map.WallType(x > 15 ? 0 : x < 0 ? 15 : x, y > 15 ? 0 : y < 0 ? 15 : y, Memory.Facing);
            if (wall != 0)
            {
                break;
            }
            distance++;
            switch (Memory.Facing)
            {
                case MapFacing.North: y--; break;
                case MapFacing.East: x++; break;
                case MapFacing.South: y++; break;
                default: x--; break;
            }
        }
        return distance;
    }

    internal void ReplaceCurrent(DeathKnightsCharacter character) => party[CurrentIndex] = character;

    public byte ScriptId { get; private set; }

    public GeoMap? Map { get; private set; }

    /// <summary>
    /// A new game (gameinit.pas:ResetGameState, lines 236-262, and
    /// eclvm.pas:GameLoop, lines 1748-1791), up to where the map menu opens.
    /// </summary>
    // Unimplemented: the demo, loading a save, and the search and camp
    // handling of the rest of GameLoop.
    public IEnumerable<ScriptEvent> StartNewGame()
    {
        Memory[DifficultyAddress] = 3;
        Memory[InDungeonAddress] = 1;
        Memory[ScriptIdAddress] = 0;
        Memory.X = 7;
        Memory.Y = 13;
        Memory.Facing = MapFacing.East;

        Load(NewGameScript);
        foreach (var item in Run(Entry.Main))
        {
            yield return item;
        }
        if (!changedScript)
        {
            Memory[ScriptIdAddress] = ScriptId;
            yield break;
        }

        foreach (var item in NewScriptDone())
        {
            yield return item;
        }
    }

    /// <summary>
    /// One move of the party (eclvm.pas:GameLoop, lines 1809-1830): the
    /// before-move entry, the move itself, then the after-move entry. A script
    /// that jumps to another runs the new one first (NewEclDone).
    /// </summary>
    /// <param name="resolveMovement">Takes the step (explore.pas:ResolveMovement).</param>
    // Unimplemented: the search and camp loop before the before-move entry
    // (eclvm.pas:1796-1815), and the menu choices that do not move.
    public IEnumerable<ScriptEvent> MoveParty(Action resolveMovement)
    {
        ArgumentNullException.ThrowIfNull(resolveMovement);
        changedScript = false;
        foreach (var item in Run(Entry.BeforeMove))
        {
            yield return item;
        }
        if (changedScript)
        {
            foreach (var item in NewScriptDone())
            {
                yield return item;
            }
            yield break;
        }
        Memory[PreviousXAddress] = (byte)Memory.X;
        Memory[PreviousYAddress] = (byte)Memory.Y;
        resolveMovement();
        foreach (var item in Run(Entry.AfterMove))
        {
            yield return item;
        }
        if (changedScript)
        {
            foreach (var item in NewScriptDone())
            {
                yield return item;
            }
        }
    }

    // eclvm.pas:NewEclDone, lines 1698-1727.
    private IEnumerable<ScriptEvent> NewScriptDone()
    {
        do
        {
            changedScript = false;
            Memory.Event = EventHere();
            Memory[LeaveMapAddress] = 0;
            foreach (var entry in new[] { Entry.Main, Entry.BeforeMove, Entry.AfterMove })
            {
                foreach (var item in Run(entry))
                {
                    yield return item;
                }
                if (changedScript)
                {
                    break;
                }
                if (entry == Entry.Main)
                {
                    Memory[ScriptIdAddress] = ScriptId;
                    RefreshView();
                }
            }
        }
        while (changedScript);
    }

    /// <summary>
    /// Continues a saved game: the script the area runs and, in a dungeon, its
    /// map. The memory is already restored (<see cref="ScriptMemory.LoadZones"/>).
    /// </summary>
    // Unimplemented: gameinit.pas:LoadGame's other state (the saved text delay
    // and options bytes act on settings the port keeps elsewhere).
    public void Resume(byte scriptId, int x, int y, MapFacing facing, byte mapEvent, byte wallAhead)
    {
        Load(scriptId);
        Memory[ScriptIdAddress] = scriptId;
        Memory.X = x;
        Memory.Y = y;
        Memory.Facing = facing;
        Memory.Event = mapEvent;
        Memory.WallAhead = wallAhead;
        Map = Memory[InDungeonAddress] != 0 ? loadMap(Memory[GeoMapAddress]) : null;
    }

    // The order of a script's header (types.pas:TEclEntryPoints).
    private enum Entry
    {
        BeforeMove,
        AfterMove,
        BeforeCamp,
        AfterCamp,
        Main,
    }

    // eclmenu.pas:LoadEclScript and EclInit, lines 221-281.
    private void Load(byte id)
    {
        var block = loadScript(id);
        var parsed = codec.Read(block);
        ScriptId = id;
        Memory.LoadScript(block.AsSpan(2));
        script = new(parsed.EntryPoints, Memory.Script, parsed.HeaderLength);
        Array.Clear(comparison);
        calls.Clear();
        Memory[RestPeriodAddress] = 0;
        Memory[InterruptChanceAddress] = 0;
        for (var address = 0x4C00; address < 0x4C20; address++)
        {
            Memory[(ushort)address] = 0;
        }
        for (var address = 0x7F79; address <= 0x7F82; address++)
        {
            Memory[(ushort)address] = 0;
        }
    }

    // eclvm.pas:CallEclScript, lines 1682-1696.
    private IEnumerable<ScriptEvent> Run(Entry entry)
    {
        next = script.EntryPoints[(int)entry];
        stopped = false;
        // Scripts loop on their menus, so only a run with no event is bounded.
        var silent = 0;
        while (!stopped)
        {
            var instruction = codec.Decode(script, next, Value);
            next = (ushort)(next + instruction.Length);
            var raised = Execute(instruction);
            if (raised is null)
            {
                if (++silent > 100_000)
                {
                    throw new InvalidOperationException(
                        $"Script {ScriptId} runs without end at 0x{instruction.Address:X4}.");
                }
                continue;
            }

            silent = 0;
            yield return raised;
            Answer(instruction, raised);
        }
    }

    private ScriptEvent? Execute(EclInstruction instruction)
    {
        var operands = instruction.Operands;
        var layout = DeathKnightsEclOpcodes.Layout[instruction.Opcode];
        // LoadEclVars fills the string slots from 1 on each of its two calls
        // (eclmenu.pas:166-199).
        LoadStrings(operands.Take(layout.Fixed));
        var prompt = strings[0];
        if (layout.HasList)
        {
            LoadStrings(operands.Skip(layout.Fixed));
        }

        switch (instruction.Opcode)
        {
            case 0x00:
                Exit();
                return null;
            case 0x01:
                next = operands[0].Value;
                return null;
            case 0x02:
                Gosub(operands[0].Value);
                return null;
            case 0x03:
                if (IsString(operands[0]) || IsString(operands[1]))
                {
                    CompareStrings(strings[0], strings[1]);
                }
                else
                {
                    Compare(Value(operands[0]), Value(operands[1]));
                }
                return null;
            case >= 0x04 and <= 0x07:
                Arithmetic(instruction.Opcode, operands);
                return null;
            case 0x08:
                var range = (byte)Value(operands[0]);
                var limit = range < byte.MaxValue ? range + 1 : range;
                Store(operands[1], (ushort)random.Next(0, limit - 1));
                return null;
            case 0x09:
                if (IsString(operands[0]))
                {
                    Memory.WriteString(operands[1].Value, strings[0]);
                }
                else
                {
                    Store(operands[1], Value(operands[0]));
                }
                return null;
            case 0x0E:
                return new PictureEvent((byte)Value(operands[0]));
            case 0x11 or 0x12:
                var text = IsString(operands[0]) ? strings[0] : Value(operands[0]).ToString();
                return new TextEvent(text, instruction.Opcode == 0x12);
            case 0x13:
                if (calls.TryPop(out var address))
                {
                    next = address;
                }
                else
                {
                    Exit();
                }
                return null;
            case 0x14:
                CompareAnd(operands);
                return null;
            case 0x15:
                return new MenuEvent(Vertical: true, prompt, OptionStrings(operands.Count - layout.Fixed));
            case >= 0x16 and <= 0x1B:
                if (!comparison[instruction.Opcode - 0x16])
                {
                    Skip();
                }
                return null;
            case 0x1D:
                return new ContinueEvent();
            case 0x20:
                Memory[ScriptIdAddress] = ScriptId;
                Load((byte)Value(operands[0]));
                changedScript = true;
                stopped = true;
                return null;
            case 0x21 or 0x37:
                return LoadFiles(instruction.Opcode, operands);
            case 0x22:
                return new YesNoEvent();
            case 0x23:
                RefreshView();
                Exit();
                return null;
            case 0x24:
                return new CombatEvent();
            case 0x25 or 0x26:
                var choice = (byte)Value(operands[0]);
                if (choice < operands.Count - layout.Fixed)
                {
                    var target = operands[layout.Fixed + choice].Value;
                    if (instruction.Opcode == 0x25)
                    {
                        next = target;
                    }
                    else
                    {
                        Gosub(target);
                    }
                }
                return null;
            case 0x29:
                return null;
            case 0x2A:
                var entryAddress = (ushort)(operands[0].Value + (byte)Value(operands[1]));
                Store(operands[2], Memory.Read(entryAddress, operands[2].Kind));
                return null;
            case 0x2B or 0x31:
                return new MenuEvent(
                    Vertical: false,
                    instruction.Opcode == 0x31 ? "What do you do?" : string.Empty,
                    OptionStrings(operands.Count - layout.Fixed));
            case 0x2C:
                return new SoundEvent((byte)Value(operands[0]));
            case 0x2D:
                return Call(operands[0].Value);
            case 0x2F or 0x30:
                var first = Value(operands[0]);
                var second = Value(operands[1]);
                var result = (byte)(instruction.Opcode == 0x2F ? first & second : first | second);
                Compare(0, result);
                Store(operands[2], result);
                return null;
            case 0x33:
                return new NewLineEvent();
            case 0x35:
                Memory.Write(
                    (ushort)(operands[1].Value + Value(operands[2])),
                    Value(operands[0]),
                    operands[0].Kind);
                return null;
            case 0x0A:
                LoadCharacter((byte)Value(operands[0]));
                return null;
            case 0x0C:
                return SetupMonster(operands);
            case 0x0D:
                return Approach();
            case 0x1C:
                ClearMonsters();
                return null;
            case 0x10:
                return new InputStringEvent();
            case 0x1F:
                return new JournalEntryEvent((ushort)Value(operands[0]));
            case 0x27:
                Treasure(operands);
                return null;
            case 0x3E:
                RemoveCurrent();
                return null;
            case 0x3B:
                FindSpell((byte)Value(operands[0]), operands[1], operands[2]);
                return null;
            // Unimplemented: what these do to the game. The host is told.
            case 0x0B when MonsterSource is not null:
                LoadMonster((byte)Value(operands[0]), (byte)Value(operands[1]), (byte)Value(operands[2]));
                return null;
            // Unimplemented: $0B with no MonsterSource is passed on, as it was
            // before the monster files were read.
            case 0x0B or 0x2E or 0x34 or 0x38 or 0x3A or 0x3C or 0x3D or 0x41:
                return Command(instruction.Opcode, operands.Select(Value));
            default:
                throw new NotSupportedException(
                    $"Script {ScriptId}: command 0x{instruction.Opcode:X2} at 0x{instruction.Address:X4} is not implemented.");
        }
    }

    private void Answer(EclInstruction instruction, ScriptEvent raised)
    {
        switch (raised)
        {
            case YesNoEvent answer:
                Array.Clear(comparison);
                comparison[answer.Yes ? 0 : 1] = true;
                break;
            case InputStringEvent input:
                // A reply of nothing is a space (eclvm.pas:556).
                Memory.WriteString(instruction.Operands[1].Value, input.Reply.Length == 0 ? " " : input.Reply);
                break;
            case MenuEvent menu:
                Store(instruction.Operands[0], (ushort)menu.Choice);
                break;
        }
    }

    /// <summary>
    /// eclvm.pas:EclLoadCharacter, lines 328-361. Makes the member at a position
    /// the current character, or notes that there is none.
    /// </summary>
    // Bit 7 asks to remove the member and redraw the party, but only when
    // statusCellWritten is set (eclvm.pas:353), and nothing in the game sets it
    // (gdvars.pas:692, eclmenu.pas:229), so that branch never runs and is not
    // ported. Unimplemented: restoring the saved character when a script exits
    // (eclvm.pas:230, 1420).
    private void LoadCharacter(byte argument)
    {
        var steps = argument & 0x7F;
        if (steps < party.Count)
        {
            CurrentIndex = steps;
            CharacterNotFound = false;
        }
        else
        {
            CharacterNotFound = true;
        }
    }

    /// <summary>
    /// eclvm.pas:EclSpell, lines 1318-1355. Looks for the first enabled member
    /// with <paramref name="spellId"/> memorized and stores the slot in
    /// <paramref name="indexTarget"/> (255 when no one has it) and the number of
    /// members passed over in <paramref name="countTarget"/>.
    /// </summary>
    // A pending (not yet memorized) spell has bit 7 set in its slot byte, so it
    // matches only a spellId that has that bit (eclvm.pas:1337).
    // When no one has the spell the count is the number of members less one
    // (eclvm.pas:1343-1346), and a member with no spell block still adds to it.
    private void FindSpell(byte spellId, EclOperand indexTarget, EclOperand countTarget)
    {
        var found = false;
        var index = 0;
        var count = 0;
        for (var member = 0; member < Party.Count && !found; member++)
        {
            index = 0;
            var character = Party[member];
            if (character.Spells is { } spells && character.Enabled)
            {
                var slots = new byte[SpellBlock.MemorizedSlotCount];
                foreach (var memorized in spells.Memorized)
                {
                    slots[memorized.Slot] = (byte)(memorized.Spell | (memorized.Pending ? 0x80 : 0));
                }

                for (index = 0; index < slots.Length && !found;)
                {
                    if (slots[index] == spellId)
                    {
                        found = true;
                    }
                    else if (index < slots.Length - 1)
                    {
                        index++;
                    }
                    else
                    {
                        break;
                    }
                }
            }

            if (member + 1 < Party.Count && !found)
            {
                count++;
            }
        }

        Store(indexTarget, found ? (ushort)index : (ushort)255);
        Store(countTarget, (ushort)count);
    }

    // eclvm.pas:EclCall, lines 1358-1387: the selector is the address less $7FFF.
    private ScriptEvent? Call(ushort address)
    {
        switch ((ushort)(address - 0x7FFF))
        {
            case 0xADCC:
                RefreshView();
                return null;
            case 0x401F:
                MoveForward();
                return null;
            case 0x4019:
                if (Memory[InDungeonAddress] == 0)
                {
                    Memory.WallAhead = WallHere();
                }
                return null;
            default:
                return Command(0x2D, [address]);
        }
    }

    // eclvm.pas:EclLoadFiles, lines 642-693.
    /// <summary>
    /// eclvm.pas:EclLoadFiles, lines 658-682: which WALLDEF blocks go into which
    /// slots. A slot a script leaves out is marked unloaded.
    /// </summary>
    // SOURCE DEFECT: eclvm.pas:659-660 loads block 0 into slot 1 when the first
    // id is 127; block 0 has no archive suffix (view3d.pas:LoadWallSet, lines
    // 468-474 leave it unset), so the host ignores that load.
    private IReadOnlyList<WallSetLoad> ResolveWallSets(byte[] ids)
    {
        if (ids[0] == 127)
        {
            return [new(1, 0)];
        }
        var loads = new List<WallSetLoad>();
        if (Memory[TargetGateAAddress] != 0 && Memory[TargetGateBAddress] != 0)
        {
            loads.Add(new(0, ids[0] != 255 ? ids[0] : null));
            loads.Add(new(3, ids[2] is not (255 or 127) ? ids[2] : null));
            return loads;
        }
        for (var index = 1; index <= 3; index++)
        {
            loads.Add(new(index, ids[index - 1] != 255 ? ids[index - 1] : null));
        }
        return loads;
    }

    private ScriptEvent? LoadFiles(byte opcode, IReadOnlyList<EclOperand> operands)
    {
        var ids = operands.Select(operand => (byte)Value(operand)).ToArray();
        if (opcode == 0x37)
        {
            return new WallSetsEvent(ResolveWallSets(ids));
        }
        if (ids[0] is 255 or 127 || Memory[InDungeonAddress] == 0)
        {
            return null;
        }
        Map = loadMap(ids[0]);
        Memory[GeoMapAddress] = ids[0];
        Memory[MoveLockedAddress] = 0;
        return new MapLoadedEvent(ids[0]);
    }

    // eclmenu.pas:UpdateEclDisplay, lines 927-944, without the drawing.
    private void RefreshView()
    {
        Memory.Event = EventHere();
        Memory.WallAhead = WallHere();
    }

    // eclmenu.pas:EclMoveForward, lines 839-850.
    private void MoveForward()
    {
        switch (Memory.Facing)
        {
            case MapFacing.North:
                Memory.Y = Memory.Y > 0 ? Memory.Y - 1 : 15;
                break;
            case MapFacing.East:
                Memory.X = Memory.X < 15 ? Memory.X + 1 : 0;
                break;
            case MapFacing.South:
                Memory.Y = Memory.Y < 15 ? Memory.Y + 1 : 0;
                break;
            case MapFacing.West:
                Memory.X = Memory.X > 0 ? Memory.X - 1 : 15;
                break;
        }
        RefreshView();
    }

    private byte EventHere() =>
        Map is null || Outside() ? (byte)0 : Map.EventAt(OntoMap(Memory.X), OntoMap(Memory.Y));

    private byte WallHere() =>
        Map is null || Outside()
            ? (byte)0
            : Map.WallType(OntoMap(Memory.X), OntoMap(Memory.Y), Memory.Facing);

    // view3d.pas:GetMapEvent, lines 226-237: scripts 0 and 80 have nothing
    // off the map; the others wrap.
    private bool Outside() =>
        ScriptId is 0 or 80 && (Memory.X is < 0 or > 15 || Memory.Y is < 0 or > 15);

    private static int OntoMap(int coordinate) =>
        coordinate > 15 ? 0 : coordinate < 0 ? 15 : coordinate;

    private void Exit()
    {
        stopped = true;
        calls.Clear();
    }

    private void Gosub(ushort target)
    {
        calls.Push(next);
        next = target;
    }

    // eclvm.pas:EclIf and eclmenu.pas:SkipEclCmd, lines 884-898.
    private void Skip()
    {
        var skipped = skipCodec.Decode(script, next, Value);
        LoadStrings(skipped.Operands);
        next = (ushort)(next + skipped.Length);
    }

    private static bool IsString(EclOperand operand) =>
        operand.Kind is EclOperandKind.InlineString or EclOperandKind.StringAddress;

    private void LoadStrings(IEnumerable<EclOperand> operands)
    {
        var slot = 0;
        foreach (var operand in operands.Where(IsString))
        {
            strings[slot++] = operand.Kind == EclOperandKind.InlineString
                ? operand.Text!
                : Memory.ReadString(operand.Value);
        }
    }

    private string[] OptionStrings(int count) => strings[..count];

    // eclmenu.pas:GetEclVar, lines 201-219.
    private ushort Value(EclOperand operand) => operand.Kind switch
    {
        EclOperandKind.WordAddress or EclOperandKind.ByteAddress => Memory.Read(operand.Value, operand.Kind),
        // PORT DEFECT: eclmenu.pas:217 reads an inline string used as a
        // number from an address made with an earlier command's high byte;
        // the port gives 0.
        EclOperandKind.InlineString => 0,
        _ => operand.Value,
    };

    private void Store(EclOperand destination, ushort value) =>
        Memory.Write(destination.Value, value, destination.Kind);

    private CommandEvent Command(byte opcode, IEnumerable<ushort> values) => new(opcode, values.ToArray());

    // eclvm.pas:EclArithmetic, lines 280-300.
    private void Arithmetic(byte opcode, IReadOnlyList<EclOperand> operands)
    {
        var first = Value(operands[0]);
        var second = Value(operands[1]);
        int answer;
        switch (opcode)
        {
            case 0x04:
                answer = first + second;
                break;
            case 0x05:
                answer = second - first;
                break;
            case 0x06:
                // Dividing by zero ends the original with a run-time error.
                answer = first / second;
                Memory[DivisionRemainderAddress] = (byte)(first % second);
                break;
            default:
                answer = first * second;
                break;
        }
        Store(operands[2], (ushort)answer);
    }

    // eclvm.pas:EclCompareAnd, lines 589-613.
    private void CompareAnd(IReadOnlyList<EclOperand> operands)
    {
        bool first;
        bool second;
        if (IsString(operands[0]))
        {
            first = strings[0] == strings[1];
            second = IsString(operands[2])
                ? strings[2] == strings[3]
                : Value(operands[2]) == Value(operands[3]);
        }
        else
        {
            first = Value(operands[0]) == Value(operands[1]);
            second = IsString(operands[2])
                ? strings[0] == strings[1]
                : Value(operands[2]) == Value(operands[3]);
        }
        Array.Clear(comparison);
        comparison[first && second ? 0 : 1] = true;
    }

    private void Compare(int left, int right) => SetFlags(left.CompareTo(right));

    private void CompareStrings(string left, string right) => SetFlags(string.CompareOrdinal(left, right));

    // eclmenu.pas:EclCompareStr and EclCompareInt, lines 803-823.
    private void SetFlags(int order)
    {
        comparison[0] = order == 0;
        comparison[1] = order != 0;
        comparison[2] = order < 0;
        comparison[3] = order > 0;
        comparison[4] = order <= 0;
        comparison[5] = order >= 0;
    }
}
