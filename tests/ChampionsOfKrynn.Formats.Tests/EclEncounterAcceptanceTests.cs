using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclEncounterAcceptanceTests
{
    [Fact]
    public void ExecutesEclMonsterGroupFromDaxIntoCombatSession()
    {
        var script = CreateScript(
        [
            0x0B, 0, 7, 0, 2, 0, 3,
            0x00,
        ]);
        var encounter = new EclEncounterState();
        var coordinator = new EclScriptCoordinator(
            new EclVirtualMachine(new FixedRandom()),
            new GameClock(),
            new EclEncounterEventHandler(encounter, view3d: false));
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

        var scriptResult = coordinator.Run(script);
        var combatants = factory.CreateCombatants(
            encounter,
            [CreatePlayer()],
            index => new(10 + index, 10));
        var combat = new CombatSession(combatants, new FixedRandom());

        Assert.True(scriptResult.Stopped);
        Assert.Equal(2, scriptResult.InstructionsExecuted);
        Assert.Equal(3, combat.Combatants.Count);
        Assert.All(
            combat.Combatants.Where(combatant => !combatant.IsPartyMember),
            combatant =>
            {
                Assert.Equal(7, combatant.Character.Identity.CreatureId);
                Assert.Equal(25, combatant.Character.CurrentHitPoints);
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
            CurrentHitPoints = 25,
            MaximumHitPoints = 30,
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

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
