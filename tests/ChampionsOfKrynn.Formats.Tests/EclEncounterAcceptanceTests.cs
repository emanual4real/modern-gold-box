using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclEncounterAcceptanceTests
{
    [Fact]
    public void ExecutesEclMonsterGroupFromDaxIntoCombatSession()
    {
        var script = CreateScript(
        [
            0x0B, 0, 7, 0, 1, 0, 3,
            0x24,
            0x00,
        ]);
        var encounter = new EclEncounterState();
        var records = new CharacterSaveMapper().ToRecords(
            CreateMonster());
        var catalog = new DaxEclCreatureCatalog(
            CreateDaxArchive(
                7,
                new CharacterRecordCodec().Write(records.Character)),
            ReadOnlyMemory<byte>.Empty,
            ReadOnlyMemory<byte>.Empty,
            (_, index) => new(1_000 + index));
        var factory = new EclCombatEncounterFactory(catalog);
        var combatHandler = new AcceptanceCombatHandler(
            encounter,
            factory);
        var coordinator = new EclScriptCoordinator(
            new EclVirtualMachine(new FixedRandom()),
            new GameClock(),
            new EclEncounterEventHandler(
                encounter,
                view3d: false,
                next: combatHandler));

        var scriptResult = coordinator.Run(script);

        Assert.True(scriptResult.Stopped);
        Assert.Equal(3, scriptResult.InstructionsExecuted);
        Assert.Equal(2, combatHandler.CombatantCount);
        Assert.All(
            combatHandler.Enemies,
            combatant =>
            {
                Assert.Equal(7, combatant.Character.Identity.CreatureId);
                Assert.Equal(2, combatant.Character.MaximumHitPoints);
            });
        Assert.Equal(
            CombatOutcome.PlayerVictory,
            combatHandler.Outcome);
        Assert.Empty(encounter.Monsters);
        Assert.Equal(0, encounter.CreatureCount);
        Assert.Contains(
            combatHandler.Actions,
            action => action.Attack is not null);
    }

    [Fact]
    public void LoadMonsterScalesEnemyHitPointsByZoneDungeonLevel()
    {
        // eclvm.pas:258-265: on dungeon level 5 an enemy's hit points are
        // multiplied by (5 + 1) div 4, so the record's 2 become 3.
        var script = CreateScript(
        [
            0x0B, 0, 7, 0, 2, 0, 3,
            0x00,
        ]);
        script.Memory.WriteWord(
            checked((ushort)(GbvmMemory.Zone0Base + 0x3E8 / 2)),
            5);
        var encounter = new EclEncounterState();
        var records = new CharacterSaveMapper().ToRecords(
            CreateMonster());
        var catalog = new DaxEclCreatureCatalog(
            CreateDaxArchive(
                7,
                new CharacterRecordCodec().Write(records.Character)),
            ReadOnlyMemory<byte>.Empty,
            ReadOnlyMemory<byte>.Empty,
            (_, index) => new(1_000 + index));
        var coordinator = new EclScriptCoordinator(
            new EclVirtualMachine(new FixedRandom()),
            new GameClock(),
            new EclEncounterEventHandler(encounter, view3d: false));

        coordinator.Run(script);

        Assert.Equal(5, Assert.Single(encounter.Monsters).DungeonLevel);
        var enemies = new EclCombatEncounterFactory(catalog)
            .CreateCombatants(
                encounter,
                [CreatePlayer()],
                index => new(3 + index, 1))
            .Skip(1)
            .ToArray();
        Assert.Equal(2, enemies.Length);
        Assert.All(
            enemies,
            combatant =>
            {
                Assert.Equal(3, combatant.Character.CurrentHitPoints);
                Assert.Equal(3, combatant.Character.MaximumHitPoints);
            });
    }

    private static EclSession CreateScript(byte[] instructions)
    {
        const int headerLength = 20;
        var code = new byte[0x30];
        Array.Copy(instructions, 0, code, headerLength, instructions.Length);
        return new(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                code,
                headerLength));
    }

    private static Character CreateMonster() =>
        new(
            new CharacterIdentity(
                new(1),
                "Synthetic mob",
                Race.Monster,
                CharacterClass.Fighter,
                0,
                0)
            {
                CreatureId = 7,
            },
            new(),
            new())
        {
            Runtime = { Hostile = 1 },
            CurrentHitPoints = 2,
            MaximumHitPoints = 2,
            Progression = new()
            {
                BaseThac0 = 15,
                BaseArmorClass = 5,
                MovementBase = 18,
            },
        };

    private static CombatantState CreatePlayer() =>
        new(
            new Character(
                new CharacterIdentity(
                    new(100),
                    "Player",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 20,
                MaximumHitPoints = 20,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            },
            CombatSide.Player,
            new(1, 1),
            isPartyMember: true);

    private static byte[] CreateDaxArchive(byte id, byte[] decoded)
    {
        var stored = new List<byte>();
        for (var offset = 0; offset < decoded.Length;)
        {
            var count = Math.Min(127, decoded.Length - offset);
            stored.Add((byte)(count - 1));
            stored.AddRange(decoded.AsSpan(offset, count).ToArray());
            offset += count;
        }

        var data = new byte[11 + stored.Count];
        var writer = new LittleEndianWriter(data);
        writer.WriteUInt16(DaxArchiveCodec.EntrySize);
        writer.WriteByte(id);
        writer.WriteUInt32(0);
        writer.WriteUInt16((ushort)decoded.Length);
        writer.WriteUInt16((ushort)stored.Count);
        stored.CopyTo(data, 11);
        return data;
    }

    private sealed class FixedRandom(int value = 1) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class FlatArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private sealed class AcceptanceCombatHandler(
        EclEncounterState encounter,
        EclCombatEncounterFactory factory) : IEclEventHandler
    {
        public int CombatantCount { get; private set; }
        public CombatOutcome? Outcome { get; private set; }
        public IReadOnlyList<CombatEncounterAction> Actions { get; private set; } =
            [];
        public IReadOnlyList<CombatantState> Enemies { get; private set; } =
            [];

        public EclEventResponse? Handle(
            EclEvent eclEvent,
            EclSession session)
        {
            if (eclEvent.Kind != EclEventKind.Combat)
            {
                throw new InvalidOperationException(
                    $"Unexpected ECL event {eclEvent.Kind}.");
            }

            var combatants = factory.CreateCombatants(
                encounter,
                [CreatePlayer()],
                index => new(3 + index, 1));
            foreach (var combatant in combatants)
            {
                combatant.SetPrimaryWeapon(new(2, 1, 4));
            }

            combatants[0].Character.Abilities[Ability.Dexterity] = new(25, 25);
            var combat = new CombatSession(
                combatants,
                new FixedRandom(),
                roundLimit: 3,
                arenaMap: new FlatArena());
            Enemies = combatants
                .Where(combatant => !combatant.IsPartyMember)
                .ToArray();
            CombatantCount = combatants.Count;
            var result = new CombatEncounterCoordinator(
                new CombatAttackCommand(new FixedRandom(20))).Run(
                    combat,
                    new(
                        MaximumRounds: 3,
                        SurpriseMask: encounter.SurpriseMask));
            Outcome = result.Outcome.Outcome;
            Actions = result.Actions;
            return new(
                CombatOutcome: Outcome,
                SourceCombatResult: PostCombatResolver.GetSourceCombatResult(
                    new Party(combatants.Where(c => c.IsPartyMember)
                        .Select(c => c.Character)),
                    combatants,
                    duel: false,
                    reviveZone: false),
                MonstersDefeated: PostCombatResolver.CountDefeatedCreatures(combatants),
                BankFlagRaised: PostCombatResolver.ShouldRaiseBankFlag(
                    new Party(combatants.Where(c => c.IsPartyMember).Select(c => c.Character)),
                    combatants));
        }
    }
}
