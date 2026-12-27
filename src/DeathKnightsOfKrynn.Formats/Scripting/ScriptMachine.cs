using Krynn.Core.Combat;
using ModernGoldBox.Core.Scripting;
using Krynn.Core.Scripting;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Core;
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
    private readonly CombatRolls rolls;
    private readonly Queue<ScriptEvent> pending = new();

    public const byte NewGameScript = 16;

    // Zone 0 and 1 addresses the engine itself uses (types.pas:TZone0, TZone1).
    public const ushort GeoMapAddress = 0x4BC5;
    public const ushort InDungeonAddress = 0x4BE6;
    public const ushort TargetGateAAddress = 0x4BE7;
    public const ushort TargetGateBAddress = 0x4BE8;
    public const ushort ScriptIdAddress = 0x4BF2;
    public const ushort DifficultyAddress = 0x4CF4;

    /// <summary>zone0^.moonPhase (types.pas:370): three bytes from $4CF9.</summary>
    public const ushort MoonPhaseAddress = 0x4CF9;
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
        rolls = new CombatRolls(random);
        Memory.Character = window;
        // gameinit.pas:133-135 (and 268-270): the three moons start at phase 2, full, before any game is loaded; the main menu draws them so.
        for (var moon = 0; moon < 3; moon++)
        {
            Memory[(ushort)(MoonPhaseAddress + moon)] = 2;
        }
    }

    public ScriptMemory Memory { get; } = new();

    /// <summary>GDVars.diskNumber: the disk whose archives the scripts and pictures come from.</summary>
    public int Disk { get; private set; } = 1;

    /// <summary>Raised when a script swaps the disk.</summary>
    public event Action<int>? DiskChanged;

    /// <summary>Sets the disk without raising <see cref="DiskChanged"/> (a new or loaded game).</summary>
    public void SetDisk(int disk) => Disk = disk;

    /// <summary>daxio.pas:PushState (402-406), reached by a write to $7F12: the disk becomes (value + 1) div 2.</summary>
    internal void SwapDisk(byte value)
    {
        // SOURCE DEFECT: daxio.pas:402-406 stores any value, so 0 gives disk 0 and 7 or more a disk with no files.
        // The port keeps the disk when the result is not one of the three (daxio.pas has no archive to open for it either).
        var disk = (value + 1) / 2;
        if (disk is < 1 or > 3)
        {
            return;
        }
        Disk = disk;
        DiskChanged?.Invoke(disk);
    }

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
            Memory[PartySizeAddress] = (byte)party.Count;
        }
    }

    /// <summary>The position of GDVars.currentCharacter, or -1 with no party.</summary>
    public int CurrentIndex { get; private set; } = -1;

    /// <summary>The rest and Fix of the camp (gametime.pas, camp.pas): the party, an effect engine and the clock over the zone.</summary>
    public CampWork BeginCampWork() => new(this, BaseItems, random);

    /// <summary>Replaces a member the clock aged (gametime.pas:ValidateClock 154-162).</summary>
    public void ReplaceMember(int index, DeathKnightsCharacter character) => party[index] = character;

    /// <summary>Makes a member the current one (a load restores GDVars.currentCharacter).</summary>
    public void SelectCharacter(int index)
    {
        if (index < -1 || index >= party.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
        CurrentIndex = index;
    }

    public DeathKnightsCharacter? CurrentCharacter => CurrentIndex >= 0 ? party[CurrentIndex] : null;

    /// <summary>GDVars.characterNotFound: the last LOAD CHARACTER found no one.</summary>
    public bool CharacterNotFound { get; private set; }

    /// <summary>GDVars.pooledMoney[4..6]: steel, gems and jewelry the party has found.</summary>
    public (int Steel, int Gems, int Jewelry) PooledMoney { get; set; }

    /// <summary>The item template ids of GDVars.treasureItems, the newest first.</summary>
    // Without item templates a template of type 255, which the source skips
    // (eclvm.pas:1049), cannot be told and is kept here.
    public IReadOnlyList<byte> TreasureItems => treasure;

    /// <summary>GDVars.itemTemplates by kind (gameinit.pas:LoadItems); null kinds are the ones of type 255.</summary>
    public IReadOnlyList<DeathKnightsOfKrynn.Core.Characters.Item?>? ItemTemplates { get; set; }

    /// <summary>GDVars.itemTemplates[kind], or null for none.</summary>
    public DeathKnightsOfKrynn.Core.Characters.Item? ItemTemplate(int kind) => TemplateOf(kind);

    private DeathKnightsOfKrynn.Core.Characters.Item? TemplateOf(int id) =>
        ItemTemplates is { } templates && id >= 0 && id < templates.Count ? templates[id] : null;

    /// <summary>The treasure list as items (the first of the list first); nothing without the item templates.</summary>
    public IReadOnlyList<DeathKnightsOfKrynn.Core.Characters.Item> TreasureAsItems() =>
        treasure.Select(id => TemplateOf(id)).OfType<DeathKnightsOfKrynn.Core.Characters.Item>().ToArray();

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
            var id = (byte)Value(item);
            if (ItemTemplates is null || TemplateOf(id) is not null)
            {
                treasure.Insert(0, id);
            }
        }
    }

    // eclvm.pas:EclShop (1582-1620): the treasure list is replaced by one of the eight stock lists, then the shop opens.
    private ShopEvent Shop(ushort stockList)
    {
        treasure.Clear();
        foreach (var id in ShopRules.StockIds(stockList))
        {
            if (ItemTemplates is null || TemplateOf(id) is not null)
            {
                treasure.Insert(0, id);
            }
        }
        // The shop's items are known to the buyer: the unidentified bits are cleared (eclvm.pas:1603).
        return new ShopEvent(treasure.Select(id => TemplateOf(id)).OfType<DeathKnightsOfKrynn.Core.Characters.Item>()
            .Select(item => item.With(_w => { _w.UnidentifiedMask = (byte)(item.UnidentifiedMask & 0xF8); })).ToArray());
    }

    // eclvm.pas:EclDump (1445-1451) with CharGen.RemoveCreature(False, True)
    // (chargen.pas:1284-1311): the member before the removed one becomes
    // current, or the one after when the first is removed.
    // Unimplemented: redrawing the party and freeing its icon.
    /// <summary>saveload.pas:AddCharToParty: the character joins the end of the party; with no one current it becomes current.</summary>
    public void AddMember(DeathKnightsCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        party.Add(character);
        if (CurrentIndex < 0)
        {
            CurrentIndex = 0;
        }
        Memory[0x7F3E] = (byte)party.Count;
    }

    // eclvm.pas:EclAddNpc (1300-1316), saveload.pas:AddCreatureToParty (632-646) and AddCharToParty (648-676): a monster joins the party
    // as a non-player character whose morale is half the argument, in the first free order slot, and becomes the current character.
    // Unimplemented: the creature's combat icon from CPIC (MapTiles.LoadIconAnim).
    // DECIDED (user, 2026-12-23, Keep): saveload.pas:AddCreatureToParty reads MON1* files; a monster the source file lacks stops the game there and is a
    // KeyNotFoundException here.
    private void AddNpc(byte id, byte morale)
    {
        if (party.Count > 7 || MonsterSource is null)
        {
            return;
        }
        var creature = MonsterSource(id);
        var order = 0;
        while (order < 8 && party.Any(member => member.Appearance.PartyOrder == order))
        {
            order++;
        }
        creature.Identity.CreatureId = id;
        creature.Identity.Npc = (byte)((morale >> 1) | 0x80);
        creature.Appearance.PartyOrder = (byte)order;
        if (BaseItems is not null)
        {
            ClassCalculator.RecalcClassStats(creature, BaseItems);
            // eclvm.pas:1314: CharHlp.RecalcStats.
            CharacterStats.Recalculate(creature, BaseItems, Memory[0x7F72]);
        }
        party.Add(creature);
        CurrentIndex = party.Count - 1;
        Memory[0x7F3E] = (byte)party.Count;
    }

    public void RemoveCurrent()
    {
        if (CurrentIndex < 0)
        {
            return;
        }
        party.RemoveAt(CurrentIndex);
        CurrentIndex = party.Count == 0 ? -1 : Math.Max(CurrentIndex - 1, 0);
        // eclvm.pas:1449 (EclDump): the saved character is the one now current.
        savedIndex = CurrentIndex;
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

    /// <summary>
    /// GDVars.baseItems, read from ITEMS at start-up (gameinit.pas:232-234). Null until a host loads it.
    /// Unimplemented: nothing reads it yet; the stand-in combat turn does not use items or movement.
    /// </summary>
    public BaseItemTable? BaseItems { get; set; }

    /// <summary>The monsters of the encounter, in load order (the end of the source's party chain).</summary>
    public IReadOnlyList<DeathKnightsCharacter> Monsters => monsters;

    /// <summary>The CPIC picture loaded into each combat icon slot (MapTiles.LoadIconAnim).</summary>
    public IReadOnlyDictionary<int, byte> CombatIcons => combatIcons;

    private const int MonsterLimit = 63;
    private readonly List<DeathKnightsCharacter> monsters = [];
    private readonly Dictionary<int, byte> combatIcons = [];

    // eclvm.pas:EclLoadMonster, lines 383-487.
    // Unimplemented: loading the icon's picture; only the picture id is kept.
    // DECIDED (user, 2026-12-23, Keep): a monster that is not in MON1CHA stops the game in the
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
            creature.HitPoints.Current = hitPoints;
            creature.HitPoints.Maximum = maximum;
        }
        if (creature.Combat.LevelUndead != 0)
        {
            UndeadCount++;
        }

        count = count == 0 ? (byte)1 : count;
        var slot = IconAnimation;
        combatIcons[slot] = pictureId;
        DeathKnightsCharacter Placed(DeathKnightsCharacter monster)
        {
            monster.Appearance.PartyOrder = (byte)slot;
            return monster;
        }

        monsters.Add(Placed(creature));
        LoadedMonsterCount++;
        for (var copies = 2; copies <= count && LoadedMonsterCount < MonsterLimit; copies++)
        {
            // The copy's items and effects are linked newest first, so they
            // come out in reverse order (eclvm.pas:446-472).
            var copy = creature.Clone();
            copy.Items = copy.Items.Reverse().ToArray();
            copy.Effects = copy.Effects.Reverse().ToArray();
            monsters.Add(Placed(copy));
            LoadedMonsterCount++;
        }
        IconAnimation++;
        MonstersLoaded = true;
    }

    /// <summary>The party size byte at $7F3E (types.pas:partySize), which damage rolls its target by.</summary>
    public const ushort PartySizeAddress = 0x7F3E;

    /// <summary>
    /// GDVars.partyDefeated: no member is in play after DAMAGE, or the party lost a fight. No script runs any more (eclvm.pas:1690,
    /// 1826-1834), and the host ends the game.
    /// </summary>
    public bool PartyDefeated { get; private set; }

    // eclvm.pas:EclDamage, lines 1155-1246.
    // Unimplemented: the message window's paging (DisplayMessageWindow, and the
    // pause when the window is full, eclmenu.pas:915-919) and the party redraw;
    // each hit is one text. The effects that change a saving throw or an attack
    // roll are in CombatRolls.
    private void Damage(IReadOnlyList<ushort> values)
    {
        var attack = (byte)values[0];
        var diceCount = (byte)values[1];
        var sides = (byte)values[2];
        var bonus = (byte)values[3];
        var variable = (byte)values[4];
        var savedCurrent = CurrentIndex;
        var amount = (ushort)(rolls.Roll(diceCount, sides) + bonus);
        var halfOnSave = (attack & 0x10) != 0;
        var all = (attack & 0x40) != 0;
        var position = all || party.Count == 0 ? 0 : rolls.Roll(1, Memory[PartySizeAddress]);
        Func<byte, byte> moon = robe => Memory[(ushort)(0x4B00 + 0x1F8 + robe)];

        if (party.Count > 0 && (attack & 0x80) != 0)
        {
            var modifier = (byte)(attack & 0x0F);
            var saveType = (byte)(variable & 0x07);
            if (all)
            {
                for (var index = 0; index < party.Count; index++)
                {
                    if ((attack & 0x20) != 0 || !rolls.RollSavingThrow(party[index], saveType, modifier, moon))
                    {
                        Hurt(index, amount);
                    }
                    else if (halfOnSave)
                    {
                        Hurt(index, (ushort)(amount / 2));
                    }
                }
            }
            else if ((variable & 0x80) != 0)
            {
                // A save type of 0 is no save; otherwise the type is one less.
                var current = Math.Max(CurrentIndex, 0);
                if (saveType == 0 || !rolls.RollSavingThrow(party[current], (byte)(saveType - 1), modifier, moon))
                {
                    Hurt(current, amount);
                }
                else if (halfOnSave)
                {
                    Hurt(current, (ushort)(amount / 2));
                }
            }
            else
            {
                var target = Math.Clamp(position - 1, 0, party.Count - 1);
                if (!rolls.RollSavingThrow(party[target], saveType, modifier, moon))
                {
                    Hurt(target, amount);
                }
                else if (halfOnSave)
                {
                    Hurt(target, (ushort)(amount / 2));
                }
            }
        }
        else if (party.Count > 0)
        {
            for (var attacks = 0; attacks < attack; attacks++)
            {
                var target = Math.Clamp(rolls.Roll(1, Memory[PartySizeAddress]) - 1, 0, party.Count - 1);
                if (rolls.AttackRollNoAttacker(party[target], variable))
                {
                    Hurt(target, amount);
                }
                amount = (ushort)(rolls.Roll(diceCount, sides) + bonus);
            }
        }

        PartyDefeated = party.All(member => !member.Enabled);
        if (PartyDefeated)
        {
            pending.Enqueue(new PartyDestroyedEvent(InCombat: false));
            CurrentIndex = savedCurrent;
            return;
        }
        CurrentIndex = savedCurrent;
        pending.Enqueue(new ContinueEvent());
    }

    // eclmenu.pas:EclInflictDamage, lines 900-925: the dead are skipped, a hit
    // 10 or more past the hit points is "dies", and the damage then reaches
    // CharHlp.InflictDamage as a byte.
    private void Hurt(int index, ushort amount)
    {
        var member = party[index];
        if (member.Status == CreatureStatus.Dead)
        {
            return;
        }
        pending.Enqueue(new TextEvent(
            member.HitPoints.Current + 10 < amount
                ? $"  {member.Identity.Name} dies. "
                : $"  {member.Identity.Name} is hit FOR {amount} points of Damage.",
            NewPage: false,
            Damage: true));
        CombatRolls.InflictDamage(member, (byte)amount);
    }

    // Zone 0 and 1 bytes the COMBAT command reads and writes (types.pas:325-436).
    private const ushort EnterVaultAddress = 0x4D00;
    private const ushort EnterShopAddress = 0x7F6C;
    private const ushort EnterTempleAddress = 0x7EE2;
    private const ushort CombatResultAddress = 0x7EC7;
    private const ushort MonstersDefeatedAddress = 0x7EC8;
    private const ushort FirstMonsterDownAddress = 0x4CF8;
    private const ushort MirrorDuelAddress = 0x4CF5;
    private const ushort NoCombatItemsAddress = 0x7EE3;
    private const ushort ReviveFlagAddress = 0x7EE6;
    private const ushort ModMonsterThac0Address = 0x7F70;
    private const ushort ModPartyThac0Address = 0x7F71;
    private const ushort ModPartyMoveAddress = 0x7F72;

    /// <summary>GDVars.monstersLoaded: LOAD MONSTER has run since the last CLEAR MONSTERS.</summary>
    public bool MonstersLoaded { get; private set; }

    /// <summary>GDVars.duelFlag: the fight is a duel of party members; set by the host, cleared after a fight.</summary>
    // DECIDED (user, 2026-12-25, CS-5; DUEL CODE, a candidate for removal): Death Knights of Krynn never sets duelFlag
    // nonzero either: gameinit.pas:174,287 and eclvm.pas:986 only clear it; combatst.pas:778, eclvm.pas:965 and postcbt.pas
    // only read it, and it is a program variable, not script memory. The flag and its branches are kept, settable only by the
    // host and tests, and may be removed later with CoK's (docs/krynn/dkk/compare/combatst.md, "Duel code").
    public bool DuelFlag { get; set; }

    /// <summary>The zone-1 combat result: 0 won, 1 a monster got away, $80 lost, $81 fled.</summary>
    public byte CombatResult => Memory[CombatResultAddress];

    // eclvm.pas:EclCombat, lines 955-1001: with no monsters (and no duel) the
    // command opens the vault, shop or temple the zone asks for, or else settles
    // the encounter; with monsters it runs the fight and settles it.
    // Unimplemented: the party's manual turns (see FightServices: the computer plays every turn); the interface state, the picture redraws and the cursor, which the
    // host owns.
    // PORT DEFECT: the source also stops and restarts the sound driver around
    // each overlay (CoK only; DKK has none), which the port does not have.
    private void Combat()
    {
        var route = EclCombatRouting.Choose(
            MonstersLoaded,
            DuelFlag,
            vault: Memory[EnterVaultAddress] == 1,
            shop: Memory[EnterShopAddress] == 1,
            temple: Memory[EnterTempleAddress] == 1);
        if (route != EclCombatRoute.Fight)
        {
            switch (route)
            {
                case EclCombatRoute.Vault:
                    Memory[EnterVaultAddress] = 0;
                    pending.Enqueue(new VaultEvent());
                    break;
                case EclCombatRoute.Shop:
                    Memory[EnterShopAddress] = 0;
                    pending.Enqueue(new ShopEvent(TreasureAsItems()));
                    break;
                case EclCombatRoute.Temple:
                    Memory[EnterTempleAddress] = 0;
                    pending.Enqueue(new TempleEvent());
                    break;
                default:
                    PostCombat();
                    break;
            }
        }
        else
        {
            var wallDistance = MaxMonsterDistance();
            if (Memory[MonsterDistanceAddress] > wallDistance)
            {
                Memory[MonsterDistanceAddress] = wallDistance;
            }
            var start = BeginCombat();
            if (start is null)
            {
                pending.Enqueue(new CombatEvent(monsters.ToArray(), start));
                // No arena to fight on: the monsters are simply defeated.
                for (var index = 0; index < monsters.Count; index++)
                {
                    Defeated(monsters[index]);
                }
                PostCombat();
                DuelFlag = false;
            }
            else
            {
                // The host plays the fight a step at a time (or the machine runs it out when nothing does); the settling follows in
                // FinishFight, once the CombatEvent has been consumed.
                activeFight = PrepareFight(start);
                pending.Enqueue(new CombatEvent(monsters.ToArray(), start, activeFight));
                return;
            }
        }
        Memory[PartyMovement.SearchFlagsAddress] &= 1;
    }

    private static void Defeated(DeathKnightsCharacter monster)
    {
        monster.Enabled = false;
        monster.Status = CreatureStatus.Dead;
        monster.HitPoints.Current = 0;
    }

    private const ushort SurpriseAddress = 0x7ECB;

    // combat.pas:CombatMain (98-136) over the creatures CombatStart placed, in the order of the party's list: the party
    // first, then the monsters. The party and the monsters take back what the fight changed.
    // Unimplemented: a party member's manual turn (FightServices plays it through CombatAi) and the displays. A creature's turn is
    // CombatAi.Control over FightAiServices, which leaves the attacks of opportunity and the display out.
    private FightSession PrepareFight(CombatState start)
    {
        var fighters = start.Combatants
            .Select(c => new RoundCreature(c.Character)
            {
                X = c.X,
                Y = c.Y,
                IconSize = c.Placed ? c.IconSize : (byte)0,
                Facing = c.Facing,
            })
            .ToList();
        var services = new FightAiServices(fighters, start, BaseItems, UndeadCount, Memory[MoraleBaseAddress],
            Memory[ModPartyMoveAddress], random, unchecked((sbyte)Memory[ModPartyThac0Address]),
            unchecked((sbyte)Memory[ModMonsterThac0Address]), (int)Memory.Facing,
            robe => Memory[(ushort)(0x4B00 + 0x1F8 + robe)]);
        var ai = new CombatAi(services, random);
        services.Ai = ai;
        services.InDungeon = Memory[InDungeonAddress] != 0;
        services.ColumnOffset = Memory[ColumnOffsetAddress];
        services.AntiMagic = Memory[AntiMagicAddress] > 0;
        services.QuickFightMagic = QuickFightMagic;
        var hook = new ManualHook();
        var fightServices = new FightServices(fighters, services, start, ai, new ZoneClock(Memory), hook);
        fightServices.PrepareFight();
        var loop = new CombatLoop(fighters, start, fightServices, random, DemoMode)
        {
            SurpriseMask = Memory[SurpriseAddress],
        };
        services.Spells.DelayTurn = loop.DelayTurn;
        hook.Actions = new ManualActions(services, loop, fighters);
        var members = start.Combatants.Select((combatant, slot) => (combatant, slot)).Where(pair => pair.combatant.Index < party.Count).ToList();
        return new FightSession(loop, fighters, start, services.Map, hook, () =>
        {
            Memory[SurpriseAddress] = loop.SurpriseMask;

            monsters.Clear();
            for (var index = 0; index < fighters.Count; index++)
            {
                var combatant = start.Combatants[index];
                if (combatant.Index < party.Count)
                {
                    party[combatant.Index] = fighters[index].Character;
                }
                else
                {
                    monsters.Add(fighters[index].Character);
                }
            }
        })
        {
            // The party's members in the fight, for the screens that work on the party's own list (the View sheet).
            PartyIndexOf = creature =>
            {
                foreach (var (combatant, slot) in members)
                {
                    if (ReferenceEquals(fighters[slot], creature))
                    {
                        return combatant.Index;
                    }
                }

                return -1;
            },
            MonsterIcons = new Dictionary<int, byte>(combatIcons),
            TakePoses = () =>
            {
                var posed = services.Posed.Distinct().ToList();
                services.Posed.Clear();
                return posed;
            },
            TakeTurnCursor = () =>
            {
                var shown = services.TurnCursor;
                services.TurnCursor = null;
                return shown;
            },
            TakeMoves = () =>
            {
                var moves = services.MoveSteps.ToList();
                services.MoveSteps.Clear();
                return moves;
            },
            TakeCues = () =>
            {
                var cues = services.Cues.Cues.ToList();
                services.Cues.Cues.Clear();
                return cues;
            },
            TakeFlights = () =>
            {
                var flights = services.Flights.ToList();
                services.Flights.Clear();
                return flights;
            },
            Shown = shown => services.Present = shown,
            PushParty = () =>
            {
                foreach (var (combatant, slot) in members)
                {
                    party[combatant.Index] = fighters[slot].Character;
                }
            },
            PullParty = () =>
            {
                foreach (var (combatant, slot) in members)
                {
                    fighters[slot].Character = party[combatant.Index];
                }
            },
        };
    }

    private FightSession? activeFight;

    // The rest of eclvm.pas:EclCombat (996-1001) once the fight is over: the party and monsters take back what it changed, then the
    // summary and the loot.
    private void FinishFight()
    {
        var fight = activeFight!;
        activeFight = null;
        fight.RunToEnd();
        PostCombat();
        DuelFlag = false;
        Memory[PartyMovement.SearchFlagsAddress] &= 1;
    }

    private const ushort ColumnOffsetAddress = 0x4CFF;
    private const ushort AntiMagicAddress = 0x4BE5;
    private const ushort CombatDecorAddress = 0x4BF3;
    private const ushort MoraleBaseAddress = 0x7EC6;

    // combatst.pas:CombatStart (821-865) over the encounter: the arena of the ground the party stands on
    // (LoadCombatTileSet, 454-476), then everyone placed. A monster that finds no square leaves the encounter.
    // Null when a dungeon fight has no map to build the arena from.
    private CombatState? BeginCombat()
    {
        var overland = Memory[InDungeonAddress] == 0;
        CombatArena arena;
        if (overland)
        {
            arena = CombatArena.ForWilderness(Memory[CombatDecorAddress], random);
        }
        else if (Map is { } map)
        {
            arena = CombatArena.ForDungeon(new GeoDungeonArenaSource(map), OntoMap(Memory.X), OntoMap(Memory.Y), random);
        }
        else
        {
            return null;
        }

        var everyone = party.Concat(monsters).ToList();
        var settings = new PlacementSettings(
            (GridDirection)(int)Memory.Facing,
            Memory[MonsterDistanceAddress],
            CombatDirectionFlags,
            DuelFlag,
            DemoMode,
            overland ? null : new GeoDungeonArenaSource(Map!),
            OntoMap(Memory.X),
            OntoMap(Memory.Y));
        var state = CombatStart.Begin(arena, everyone, Memory[PartySizeAddress], settings, Memory[MoraleBaseAddress]);

        // Allies that were given a morale, and monsters that left, change the encounter's list.
        foreach (var combatant in state.Combatants)
        {
            if (combatant.Index >= party.Count)
            {
                monsters[combatant.Index - party.Count] = combatant.Character;
            }
        }
        foreach (var index in state.RemovedIndexes.OrderDescending())
        {
            if (index >= party.Count)
            {
                monsters.RemoveAt(index - party.Count);
            }
        }
        return state;
    }

    // postcbt.pas:PostCombat (520-575) and PostCombatCreatureCleanup (486-518).
    // postcbt.pas:DetermineCombatResults (140-232) removes the whole party when it is defeated; here the members stay in the machine, and
    // the host replaces the whole session once the script has stopped (see PartyDefeated).
    private void PostCombat()
    {
        Memory[CombatResultAddress] = 0;
        if (DemoMode)
        {
            // postcbt.pas:530-533: a demo fight settles nothing (no results, experience, summary or loot); only the monsters are cleaned up.
            CleanUpMonsters();
            return;
        }
        var settled = SettleFight();
        CleanUpMonsters();
        // postcbt.pas:540-546: every member is recalculated, whatever the outcome, before the zone's modifiers are cleared.
        // PORT DEFECT: skipped without the ITEMS table; the source always has it.
        if (BaseItems is not null)
        {
            foreach (var member in party)
            {
                CharacterStats.Recalculate(member, BaseItems, Memory[ModPartyMoveAddress]);
            }
        }
        if (!PartyDefeated || DuelFlag)
        {
            pending.Enqueue(settled);
        }
        else
        {
            Memory[CombatResultAddress] = 0x80;
            pending.Enqueue(new PartyDestroyedEvent(InCombat: true));
        }
        Memory[ModMonsterThac0Address] = 0;
        Memory[ModPartyThac0Address] = 0;
        Memory[ModPartyMoveAddress] = 0;
        Memory[NoCombatItemsAddress] = 0;
        Memory[ReviveFlagAddress] = 0;
        Memory[MirrorDuelAddress] = 0;
    }

    // postcbt.pas:DetermineCombatResults (140-232) over the party and the monsters of the fight, then the summary's decisions (237-290).
    private PostCombatEvent SettleFight()
    {
        if (party.Count == 0)
        {
            // No one to settle for (a script with no party).
            return new PostCombatEvent(PostCombatOutcome.NoFight, 0, DuelFlag, Memory[MirrorDuelAddress] != 0, TreasureAsItems());
        }
        var work = BeginCampWork();
        var members = party.Select(member => new RoundCreature(member)).ToList();
        var foes = monsters.Select(monster => new RoundCreature(monster)).ToList();
        var everyone = members.Concat(foes).ToList();
        var state = new PostCombatState
        {
            Duel = DuelFlag,
            MirrorDuel = Memory[MirrorDuelAddress] != 0,
            Revive = Memory[ReviveFlagAddress] != 0,
            NoCombatItems = Memory[NoCombatItemsAddress] != 0,
            PartySize = Memory[PartySizeAddress],
        };
        state.PooledMoney[0] = PooledMoney.Steel;
        state.PooledMoney[1] = PooledMoney.Gems;
        state.PooledMoney[2] = PooledMoney.Jewelry;
        // The treasure so far, newest first: the pile adds at its head, so it is filled from the oldest.
        foreach (var item in treasure.Select(id => TemplateOf(id)).OfType<Item>().Reverse())
        {
            state.Treasure.AddAtHead(item);
        }
        var removed = new List<RoundCreature>();
        var fight = new PostCombat(work.Engine, state, everyone, creature => foes.Contains(creature), creature =>
        {
            // Only a flight takes members out of the party; a defeat is the host's to end (see the PORT DEFECT above).
            if (!state.PartyDefeated)
            {
                removed.Add(creature);
            }
        });
        fight.DetermineCombatResults(members[Math.Clamp(CurrentIndex, 0, members.Count - 1)]);
        PartyDefeated = state.PartyDefeated;
        var kept = new List<DeathKnightsCharacter>();
        for (var index = 0; index < members.Count; index++)
        {
            if (!removed.Contains(members[index]))
            {
                kept.Add(members[index].Character);
            }
        }
        var currentMember = CurrentIndex >= 0 && CurrentIndex < members.Count ? members[CurrentIndex] : null;
        party.Clear();
        party.AddRange(kept);
        Memory[PartySizeAddress] = (byte)party.Count;
        CurrentIndex = party.Count == 0 ? -1 : currentMember is not null && kept.Count > 0
            ? Math.Clamp(members.Where(member => !removed.Contains(member)).ToList().IndexOf(currentMember), 0, party.Count - 1)
            : 0;
        if (state.CombatResult != 0)
        {
            Memory[CombatResultAddress] = state.CombatResult;
        }

        // The pool and the treasure the fight left, then the summary's line.
        PooledMoney = ((int)state.PooledMoney[0], (int)state.PooledMoney[1], (int)state.PooledMoney[2]);
        var loot = state.Treasure.Items.ToList();
        treasure.Clear();
        var killed = foes.Count > 0 || state.MonstersKilled;
        var share = state.ExperienceShare;
        PostCombatOutcome outcome;
        if (killed || DuelFlag)
        {
            if (state.PartyFled)
            {
                outcome = PostCombatOutcome.Fled;
                share = 0;
                loot.Clear();
                PooledMoney = (0, 0, 0);
            }
            else if ((DuelFlag && !state.CombatWon) || (!state.CombatWon && state.Revive))
            {
                outcome = PostCombatOutcome.Lost;
                Memory[CombatResultAddress] = 0x80;
                share = 0;
            }
            else
            {
                outcome = DuelFlag ? PostCombatOutcome.WonDuel : PostCombatOutcome.Won;
            }
        }
        else
        {
            outcome = PostCombatOutcome.NoFight;
        }
        return new PostCombatEvent(outcome, share, DuelFlag, state.MirrorDuel, loot);
    }

    // postcbt.pas:486-518: the monsters leave the party's chain. Each that is
    // not up counts as defeated, the first of them sets firstMonsterDown, and a
    // monster still running makes the result 1 ("one got away").
    private void CleanUpMonsters()
    {
        var (defeated, firstDown, anyRunning) =
            AfterCombatRules.CountRemoved(monsters.Select(monster => (monster.Status, monster.Enabled)));
        Memory[MonstersDefeatedAddress] = unchecked((byte)defeated);
        if (firstDown)
        {
            Memory[FirstMonsterDownAddress] = 1;
        }
        if (anyRunning && Memory[CombatResultAddress] == 0)
        {
            Memory[CombatResultAddress] = 1;
        }
        monsters.Clear();
        combatIcons.Clear();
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
        MonstersLoaded = false;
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

    public byte ScriptId { get; private set; }

    public GeoMap? Map { get; private set; }

    /// <summary>
    /// gameinit.pas:ResetGameState (236-290): the script variables, the map position and the treasure are cleared, as when the party menu
    /// is left with no one in it (chargen.pas:252-257). <see cref="StartNewGame"/> then begins facing east.
    /// </summary>
    public void ResetGameState()
    {
        Memory.LoadZones(new byte[0x400], new byte[0x400], new byte[0x200]);
        Memory.X = 7;
        Memory.Y = 13;
        Memory.Facing = MapFacing.East;
        Memory.Event = 0;
        Memory.WallAhead = 0;
        ScriptId = 0;
        Map = null;
        loadedSave = false;
        calls.Clear();
        ClearMonsters();
        wasReset = true;
    }

    private bool wasReset;

    /// <summary>
    /// A new game (gameinit.pas:ResetGameState, lines 236-262, and
    /// eclvm.pas:GameLoop, lines 1748-1791), up to where the map menu opens.
    /// </summary>
    // Unimplemented: loading a save, and the search and camp
    // handling of the rest of GameLoop.
    public IEnumerable<ScriptEvent> StartNewGame()
    {
        Memory[DifficultyAddress] = 3;
        Memory[InDungeonAddress] = 1;
        Memory[ScriptIdAddress] = 0;
        // gameinit.pas:246-248 ResetGameState: every moon at phase 2.
        for (ushort moon = 0; moon < 3; moon++)
        {
            Memory[(ushort)(MoonPhaseAddress + moon)] = 2;
        }
        Memory.X = 7;
        Memory.Y = 13;
        // PORT DEFECT: a game begun from the party menu keeps the state GameInit.InitializeGame made at start-up, which faces north
        // (gameinit.pas:144-146); ResetGameState (gameinit.pas:257-259, east) runs only after a game ends or when the party menu is left
        // with no party (chargen.pas:238-243), so it is not the usual start. Found by comparing the first fight with DOS (2026-12-23).
        Memory.Facing = wasReset ? MapFacing.East : MapFacing.North;
        wasReset = false;

        foreach (var item in RunNewGameScript())
        {
            yield return item;
        }
    }

    private IEnumerable<ScriptEvent> RunNewGameScript()
    {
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

    /// <summary>GDVars.magicOn: every fight of the machine reads and changes this one; a host that makes a new machine carries it over.</summary>
    public QuickFightMagic QuickFightMagic { get; set; } = new();

    /// <summary>GDVars.demoMode: the computer plays the attract demo (fixmain.pas:64, 69-72).</summary>
    public bool DemoMode { get; set; }

    /// <summary>The script of the demo on disk 5 (eclvm.pas:1750-1752), which the first disk's ECL archive holds (eclmenu.pas:274).</summary>
    public const byte DemoScript = 2;

    /// <summary>
    /// The demo (eclvm.pas:GameLoop, lines 1748-1771): the demo script's main entry runs, then the party is removed and the loop ends.
    /// </summary>
    // PORT DEFECT: the party is removed through CharGen.RemoveCreature(True, True), which also frees the characters' items; the port only
    // empties the party, as the demo session is thrown away.
    public IEnumerable<ScriptEvent> StartDemo()
    {
        DemoMode = true;
        // gameinit.pas:131 and 251: ResetGameState starts in a dungeon, so the script's LOAD FILES loads its map.
        Memory[DifficultyAddress] = 3;
        Memory[InDungeonAddress] = 1;
        Memory[ScriptIdAddress] = 0;
        // gameinit.pas:134-136 InitializeGame: every moon at phase 2.
        for (ushort moon = 0; moon < 3; moon++)
        {
            Memory[(ushort)(MoonPhaseAddress + moon)] = 2;
        }
        Load(DemoScript);
        foreach (var item in Run(Entry.Main))
        {
            yield return item;
        }
        Party = [];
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
        yield return new PartyMovedEvent();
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

    /// <summary>
    /// The Look word's run (eclvm.pas:1821-1830): the search flags are 1 for the after-move script, which runs once with no step, and
    /// then the searching bit returns to what it was; the Look bit is gone.
    /// </summary>
    public IEnumerable<ScriptEvent> Look()
    {
        const ushort searchFlags = PartyMovement.SearchFlagsAddress;
        var saved = (byte)(Memory[searchFlags] & 0x01);
        Memory[searchFlags] = 1;
        changedScript = false;
        try
        {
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
        finally
        {
            Memory[searchFlags] = saved;
        }
    }

    /// <summary>
    /// eclvm.pas:EnterCamp (1389-1405) calls the script's before-camp entry (entry point 3) or, after an interrupted rest, its
    /// camp-interrupted entry (4), and runs a script it jumps to.
    /// </summary>
    public IEnumerable<ScriptEvent> CampScript(bool afterCamp)
    {
        changedScript = false;
        foreach (var item in Run(afterCamp ? Entry.AfterCamp : Entry.BeforeCamp))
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
    // eclvm.pas:GameLoop 1747-1760 takes the script from the saved zone (zone0.scriptId), and the first script (16) when it is 0: a game
    // saved before the first script's main entry ended. saveload.pas:750 sets loadedSave, so EclInit keeps the script's variables
    // (eclmenu.pas:253-256).
    public void Resume(int x, int y, MapFacing facing, byte mapEvent, byte wallAhead)
    {
        loadedSave = true;
        var zoneScript = Memory[ScriptIdAddress];
        Load(zoneScript != 0 ? zoneScript : NewGameScript);
        Memory.X = x;
        Memory.Y = y;
        Memory.Facing = facing;
        Memory.Event = mapEvent;
        Memory.WallAhead = wallAhead;
        Map = Memory[InDungeonAddress] != 0 ? loadMap(Memory[GeoMapAddress]) : null;
    }

    /// <summary>
    /// Begin Adventuring after a load (eclvm.pas:GameLoop 1762-1782): the saved script's main entry runs again with the saved variables,
    /// so a script that had already asked a question goes past it; then, as after any main entry, the zone keeps the script id, or a
    /// script it changed to runs (NewEclDone).
    /// </summary>
    public IEnumerable<ScriptEvent> ContinueSaved()
    {
        changedScript = false;
        try
        {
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
        finally
        {
            // eclvm.pas:1782.
            loadedSave = false;
        }
    }

    // GDVars.loadedSave: from a load until the first main entry after it has run.
    private bool loadedSave;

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
        if (loadedSave)
        {
            // eclmenu.pas:253-256: a loaded game keeps the script's variables.
            return;
        }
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
    private bool restoreCharacter;
    private int savedIndex = -1;

    private IEnumerable<ScriptEvent> Run(Entry entry)
    {
        if (entry == Entry.Main)
        {
            // eclvm.pas:1707 (GameLoop): the character current as the script starts.
            savedIndex = CurrentIndex;
        }
        if (PartyDefeated)
        {
            yield break;
        }
        next = script.EntryPoints[(int)entry];
        stopped = false;
        // Scripts loop on their menus, so only a run with no event is bounded.
        var silent = 0;
        while (!stopped && !PartyDefeated)
        {
            var instruction = codec.Decode(script, next, Value);
            next = (ushort)(next + instruction.Length);
            var raised = Execute(instruction);
            while (pending.Count > 0 || activeFight is not null)
            {
                silent = 0;
                if (pending.Count == 0)
                {
                    FinishFight();
                    continue;
                }
                yield return pending.Dequeue();
            }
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
            if (raised is CommandEvent { Opcode: 0x38, Values: [9, ..] })
            {
                // eclvm.pas:EclProgram 1437-1441: program 9 enters the camp (EnterCamp: the before-camp entry, then the camp menu) and
                // the script goes on where it was (eclIp is saved and restored); on the overland map it ends instead (EclExit).
                // Unimplemented: eclvm.pas:1398-1401, the camp-interrupted entry after an interrupted rest, for a camp entered this way.
                var savedNext = next;
                foreach (var item in Run(Entry.BeforeCamp))
                {
                    yield return item;
                }
                yield return new CampEvent();
                next = savedNext;
                stopped = Memory[PartyMovement.WildOnAddress] == 1;
            }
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
                Combat();
                return null;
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
                    // gdconsts.pas:whatDoYouDoText (1029).
                    instruction.Opcode == 0x31 ? "what do you do" : string.Empty,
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
            case 0x0F:
                return new InputNumberEvent();
            case 0x10:
                return new InputStringEvent();
            case 0x1F:
                return new JournalEntryEvent((ushort)Value(operands[0]));
            case 0x27:
                Treasure(operands);
                return null;
            case 0x36:
                // eclvm.pas:1315: the host redraws the party panel.
                AddNpc((byte)Value(operands[0]), (byte)Value(operands[1]));
                return new CommandEvent(0x36, []);
            case 0x39:
                // eclvm.pas:1292: characterNotFound is cleared; the prompt is the first string.
                CharacterNotFound = false;
                return new WhoEvent(IsString(operands[0]) ? strings[0] : Value(operands[0]).ToString());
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
            case 0x2E:
                Damage(operands.Select(Value).ToArray());
                return null;
            case 0x3C:
                pending.Enqueue(Shop((ushort)Value(operands[0])));
                return null;
            case 0x41:
                if (AwardExperience(Value(operands[0]) != 0, Value(operands[1])) is { } award)
                {
                    pending.Enqueue(award);
                    pending.Enqueue(new PauseEvent());
                }
                return null;
            case 0x34:
                Clock((byte)Value(operands[0]), (sbyte)Value(operands[1]));
                return null;
            case 0x1E:
                CheckParty(operands);
                return null;
            case 0x28:
                Rob((byte)Value(operands[0]), (byte)Value(operands[1]), (byte)Value(operands[2]));
                return null;
            case 0x32:
                FindItem((byte)Value(operands[0]));
                return null;
            case 0x3F:
                FindSpecial((byte)Value(operands[0]));
                return null;
            case 0x40:
                DestroyItems((byte)Value(operands[0]));
                return null;
            case 0x0B or 0x38 or 0x3A or 0x3D:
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
                ScriptComparison.SetMatch(comparison, answer.Yes);
                break;
            case InputNumberEvent number:
                Store(instruction.Operands[1], number.Value);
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
    // ported. The saved character is restored when the script exits (Exit).
    private void LoadCharacter(byte argument)
    {
        restoreCharacter = true;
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
    /// AWARD EXPERIENCE ($41, eclvm.pas:EclAwardExperience 1497-1540): the amount, split over each member's classes, goes to every enabled
    /// member, or to the current character when <paramref name="wholeParty"/> is false, and the host shows the message.
    /// </summary>
    // SOURCE DEFECT: eclvm.pas:1526 tests cursor^.enabled before cursor is set to the current character, so the source reads whatever the
    // pointer held (nil or the end of the party list). The port tests the current character, which the source meant.
    // SOURCE DEFECT (C# requirement): eclvm.pas:1522 and 1534 divide by the number of classes with a level, which is 0 for a character with
    // none (run-time error 200); such a character gets nothing here.
    // SOURCE DEFECT: gdconsts.pas:1001 types partyGainsText as String[40], so the message is cut after "experien".
    // The message is DisplayMessageWindow(1, 17, 38, 22, ..., clearFirst True) at row 17, column 1 (eclvm.pas:1510-1511, 1527-1529), so it is a new page.
    // Unimplemented: the window frame (DisplayMessageWindow 1, 17, 38, 22). The pause after the message is a PauseEvent (eclvm.pas:1512, 1530).
    private TextEvent? AwardExperience(bool wholeParty, ushort amount)
    {
        void Give(DeathKnightsCharacter member)
        {
            var classes = member.Progression.ClassLevels.Count(level => level > 0);
            if (classes == 0)
            {
                return;
            }
            member.Progression.Experience += amount / classes;
            member.Progression.LevelUpReady = CharacterRules.CanLevelUp(member) ? (byte)1 : (byte)0;
        }

        if (wholeParty)
        {
            foreach (var member in Party.Where(member => member.Enabled))
            {
                Give(member);
            }
            return new TextEvent("Congratulations the party gains experien", NewPage: true);
        }

        if (CurrentCharacter is { Enabled: true } current)
        {
            Give(current);
            return new TextEvent("congratulations..." + current.Identity.Name + " gains experience!", NewPage: true);
        }
        return null;
    }

    /// <summary>CLOCK ($34, eclvm.pas:EclClock 1248-1257): GameTime.AdvanceTime(amount, unit) on the zone's clock; the party's timed effects age with it.</summary>
    // SOURCE DEFECT (C# requirement): eclvm.pas:1256 passes the unit unchecked to a clock of seven units; a unit outside 0 to 6 writes outside
    // the clock in Pascal. Here such a command does nothing.
    private void Clock(byte amount, sbyte unit)
    {
        if (unit is < 0 or > 6)
        {
            return;
        }
        AdvanceZoneClock(amount, unit);
    }

    /// <summary>
    /// gametime.pas:AdvanceTime(amount, unit) on the zone's clock, over the camp's effect engine so that the party's timed effects age with it
    /// and run out (TimeOutEffects).
    /// </summary>
    internal void AdvanceZoneClock(byte amount, int unit)
    {
        var work = BeginCampWork();
        work.Refresh();
        work.Time.AdvanceTime(amount, unit);
        work.Commit();
    }

    /// <summary>
    /// CHECK PARTY ($1E, eclvm.pas:EclCheckParty 864-960): the first operand names the quantity to read (a word that is 0x7C00 plus a
    /// code: 0 = whether any member has the effect, 0x19 = Charisma, 0xA5 to 0xAC = a thief skill, 0x9F = movement); the lowest,
    /// highest and average value across the party and whether the effect was found go to the four addresses after the effect id.
    /// </summary>
    // SOURCE DEFECT (C# requirement): eclvm.pas:925-928 and the other averages divide by the number of members, which is 0 for an empty
    // party (a run-time error 200). Here an empty party stores the starting minimum 255, maximum 0 and average 0.
    // SOURCE DEFECT: eclvm.pas:914 (FillChar(minValue, 3, 0)) zeroes three bytes from minValue; the port zeroes the lowest, highest and
    // average, which is what the next lines store. A code that is none of the four reads nothing and stores nothing.
    private void CheckParty(IReadOnlyList<EclOperand> operands)
    {
        var attribute = Value(operands[0]) - 0x7C00;
        var effectId = (byte)Value(operands[1]);
        byte min = 255;
        byte max = 0;
        var sum = 0;
        var found = 0;
        IEnumerable<byte>? values = null;
        switch (attribute)
        {
            case -0x7C00:
                found = Party.Any(member => CharacterRules.HasEffect(member, effectId) is not null) ? 1 : 0;
                min = 0;
                break;
            case 0x19:
                values = Party.Select(member => member.Abilities[(int)Ability.Charisma].Current);
                break;
            case >= 0xA5 and <= 0xAC:
                values = Party.Select(member => member.Combat.ThiefSkills[attribute - 0xA5]);
                break;
            case 0x9F:
                values = Party.Select(member => member.Combat.CurrentMovement);
                break;
            default:
                return;
        }

        byte average = 0;
        if (values is not null)
        {
            foreach (var value in values)
            {
                min = Math.Min(min, value);
                max = Math.Max(max, value);
                sum += value;
            }
            average = Party.Count == 0 ? (byte)0 : (byte)(sum / Party.Count);
        }

        Store(operands[2], min);
        Store(operands[3], max);
        Store(operands[4], average);
        Store(operands[5], (ushort)found);
    }

    /// <summary>
    /// FIND ITEM ($32, eclvm.pas:EclFindItem 1115-1143): the comparison is "equal" when any member carries an item of the type, else "not equal".
    /// </summary>
    private void FindItem(byte itemType)
    {
        ScriptComparison.SetMatch(comparison, Party.Any(member => member.Items.Any(item => item.Type == itemType)));
    }

    /// <summary>FIND SPECIAL ($3F, eclvm.pas:EclFindSpecial 1453-1464): whether the current character has the effect.</summary>
    private void FindSpecial(byte effectId)
    {
        var has = CurrentCharacter is { } current && CharacterRules.HasEffect(current, effectId) is not null;
        ScriptComparison.SetMatch(comparison, has);
    }

    /// <summary>
    /// DESTROY ITEMS ($40, eclvm.pas:EclDestroyItems 1466-1495): every item of the type is taken from every member, an equipped one unreadied
    /// first, then each member's statistics are recalculated.
    /// </summary>
    // PORT DEFECT: viewchar.pas:ToggleReadyItem refuses a cursed item ("It's Cursed") and the source removes it anyway (eclvm.pas:1485-1487);
    // here the item's effect is taken away and the item removed, with no message.
    private void DestroyItems(byte itemType)
    {
        var work = BeginCampWork();
        work.Refresh();
        foreach (var member in Party)
        {
            if (member.Items.Any(item => item.Type == itemType))
            {
                foreach (var item in member.Items.Where(item => item.Type == itemType && item.Equipped))
                {
                    UnreadyItem(work, member, item);
                }
                member.Items = member.Items.Where(item => item.Type != itemType).ToList();
            }
            if (BaseItems is not null)
            {
                CharacterStats.Recalculate(member, BaseItems, Memory[0x7F72]);
            }
        }
        work.Commit();
    }

    /// <summary>ViewChar.ToggleReadyItem for an equipped item put away: the item's effect (viewchar.pas:569-613) is taken from the creature.</summary>
    private static void UnreadyItem(CampWork work, DeathKnightsCharacter member, Item item)
    {
        item.Equipped = false;
        if (item.Special > 0x7F && work.Creatures.FirstOrDefault(c => ReferenceEquals(c.Character, member)) is { } creature)
        {
            work.Engine.ToggleItemEffect(creature, item, false);
        }
    }

    /// <summary>
    /// ROB ($28, eclvm.pas:EclRob 1062-1085): the current character, or every member when <paramref name="wholeParty"/> is not 0, loses a
    /// percentage of the steel, gems and jewelry and each item with the given chance.
    /// </summary>
    private void Rob(byte wholeParty, byte percentMoney, byte itemChance)
    {
        var keep = (100 - percentMoney) / 100.0;
        var victims = wholeParty == 0
            ? (CurrentCharacter is { } current ? [current] : [])
            : Party.ToList();
        var work = BeginCampWork();
        work.Refresh();
        foreach (var victim in victims)
        {
            ScriptRobberyRules.RobMoney(victim, keep);
            ScriptRobberyRules.RobItems(victim, itemChance, () => random.Next(1, 100), (member, item) => UnreadyItem(work, member, item));
        }
        work.Commit();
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
                // eclmenu.pas:UpdateEclDisplay: the host redraws the view.
                RefreshView();
                return Command(0x2D, [address]);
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
        // eclvm.pas:230-233: the character the script was started with is current again.
        if (restoreCharacter)
        {
            CurrentIndex = Math.Min(savedIndex, party.Count - 1);
            restoreCharacter = false;
        }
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
            // eclmenu.pas:DerefGbString (722-723): the string at $7C00, the start of the character window, is the current character's name.
            strings[slot++] = operand.Kind == EclOperandKind.InlineString
                ? operand.Text!
                : operand.Value == 0x7C00
                    ? CurrentCharacter?.Identity.Name ?? string.Empty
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
        ScriptComparison.SetMatch(comparison, first && second);
    }

    private void Compare(int left, int right) => SetFlags(left.CompareTo(right));

    private void CompareStrings(string left, string right) => SetFlags(string.CompareOrdinal(left, right));

    private void SetFlags(int order) => ScriptComparison.Set(comparison, order);
}
