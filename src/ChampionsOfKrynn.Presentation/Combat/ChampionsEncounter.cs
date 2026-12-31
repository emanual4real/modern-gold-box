using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Exploration;
using ModernGoldBox.Core.Characters;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using Krynn.Core.Combat;
using Krynn.Core.Moons;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>What a fight is set up from: the party, the script's monsters, and where they stand.</summary>
public sealed record ChampionsEncounterSetup(
    Party Party,
    EclEncounterState Encounter,
    IEclCreatureCatalog Creatures,
    BaseItemCatalog BaseItems,
    IRandom Random)
{
    /// <summary>The map the fight is on; not needed overland.</summary>
    public ExplorationMapState? Map { get; init; }

    public bool Overland { get; init; }

    public OverlandFacing? OverlandFacing { get; init; }

    /// <summary>zone1^.moraleBase.</summary>
    public byte HostileMoraleBase { get; init; }

    /// <summary>The zone's change to the party's movement.</summary>
    public byte PartyMovementModifier { get; init; }

    /// <summary>zone0^.castLock.</summary>
    public bool AntiMagic { get; init; }

    public ZoneThac0Modifiers ZoneThac0 { get; init; }

    public IRobeMoonSource? RobeMoon { get; init; }

    public GameClock? Clock { get; init; }

    /// <summary>Quick-fight magic, kept from fight to fight.</summary>
    public QuickFightMagic? QuickFightMagic { get; init; }

    public bool DemoMode { get; init; }
}

/// <summary>A fight ready to be played, and the CPIC picture of each monster the script loaded.</summary>
public sealed record ChampionsEncounterFight(ChampionsFightSession Session, IReadOnlyDictionary<CharacterId, byte> MonsterPictures);

/// <summary>combatst.pas CombatStart (CoK): makes the fight's creatures and arena and puts them on it.</summary>
public static class ChampionsEncounter
{
    private const int RoundLimit = 15;
    private const byte CorpseTerrain = 31;

    // soundIds[3] a hit (cbtacts.pas:796, 844), soundIds[5] a miss (861), soundIds[1] a creature going down (cbtmap.pas:530).
    private static readonly AttackSounds Sounds = new(7, 9, 5);

    public static ChampionsEncounterFight Create(ChampionsEncounterSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        var random = setup.Random;
        var party = setup.Party.Members
            .Select((character, index) => new CombatantState(
                character,
                CombatTeamRules.SideOf(character),
                new(1 + index % 47, 1 + index / 47),
                isPartyMember: true))
            .ToArray();
        var combatants = new EclCombatEncounterFactory(setup.Creatures).CreateCombatants(
            setup.Encounter, party, index => new(1 + index % 47, 2 + index / 47));

        var pictureIds = setup.Encounter.Monsters.SelectMany(group => Enumerable.Repeat(group.CombatPictureId, group.Count));
        var pictures = combatants.Skip(party.Length).Zip(pictureIds)
            .ToDictionary(pair => pair.First.Character.Identity.Id, pair => pair.Second);

        // combatst.pas:524-528 InitCreatureCombatData: every creature's statistics are recalculated before combat.
        var recalculation = new EquipmentRecalculationService(setup.BaseItems);
        foreach (var combatant in combatants)
        {
            recalculation.Recalculate(combatant.Character);
            // combatst.pas:537-540 InitCreatureCombatData.
            combatant.Character.Identity.SetNpc(CombatEntryRules.NpcOnEntry(
                combatant.Character.Identity.Npc, combatant.Side, combatant.IsPartyMember, setup.HostileMoraleBase));
        }

        CombatArenaState arena;
        PlacementSettings placement;
        if (setup.Overland)
        {
            arena = new WildernessArenaGenerator(random).Generate(15);
            placement = new(
                (GridDirection)(setup.OverlandFacing ?? Core.Exploration.OverlandFacing.North), setup.Encounter.Distance);
        }
        else
        {
            var map = setup.Map ?? throw new ArgumentException("A fight in a dungeon needs its map.", nameof(setup));
            var dungeon = new GeoDungeonArenaSource(map.Map);
            arena = new DungeonArenaGenerator(random).Generate(dungeon, map.X, map.Y);
            placement = new(
                (GridDirection)map.Facing, setup.Encounter.Distance, Map: dungeon, PartyX: map.X, PartyY: map.Y);
        }

        var bodies = new List<PlacedBody>();
        // combatst.pas:796-803 PlaceAllCreatures: a non-party creature with no free square is removed from the fight.
        var unplaced = ChampionsPlacement.PlaceAll(arena, combatants, placement, bodies).ToHashSet();
        foreach (var body in bodies)
        {
            arena.SetTerrain(body.X, body.Y, CorpseTerrain);
        }

        var placed = combatants.Where(combatant => combatant.IsPartyMember || !unplaced.Contains(combatant)).ToArray();
        var fight = new ChampionsFight(
            placed, arena, new ReadiedItemQuery(setup.BaseItems), random, Sounds, setup.RobeMoon, setup.ZoneThac0)
        {
            PartyMovementModifier = setup.PartyMovementModifier,
            Bodies = bodies,
            InDungeon = !setup.Overland,
        };
        fight.State.RoundLimit = RoundLimit;
        var settings = new ChampionsAiSettings
        {
            // eclvm.pas:266: one for each LOAD MONSTER of an undead creature, however many copies it loads and whether
            // or not they find a square. It limits each cleric's turn attempts.
            UndeadCount = UndeadGroups(setup.Encounter, combatants, party.Length),
            AntiMagic = setup.AntiMagic,
            MoraleBase = setup.HostileMoraleBase,
            MapFacing = (int)placement.Facing,
            Magic = setup.QuickFightMagic ?? new(),
        };
        return new(new ChampionsFightSession(fight, settings, setup.Clock, demoMode: setup.DemoMode), pictures);
    }

    // The creatures after the party are the groups' copies, in the order of the groups.
    private static int UndeadGroups(EclEncounterState encounter, IReadOnlyList<CombatantState> combatants, int first)
    {
        var undead = 0;
        foreach (var group in encounter.Monsters)
        {
            if (group.Count > 0 && combatants[first].UndeadLevel > 0)
            {
                undead++;
            }
            first += group.Count;
        }
        return undead;
    }
}
