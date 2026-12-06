using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Saves;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class M7WorldSaveAcceptanceTests
{
    [Fact]
    public void MoveEclSaveReloadRestoresOneWorldState()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            $"m7-world-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var character = CreateCharacter();
            var camp = new CampSession(
                new Party([character]));
            var world = new KrynnWorldState(
                new byte[
                    KrynnWorldState.Zone0Length],
                new byte[
                    KrynnWorldState.Zone1Length],
                new byte[
                    KrynnWorldState.Zone2Length],
                1,
                5,
                5,
                (byte)MapFacing.North,
                0,
                0,
                1,
                4,
                [-1, -1, -1],
                [0, 0, 0]);
            world.SetEncounterDistance(4);
            world.SetEncounterMorale(73);
            world.SetCombatResult(0x81);
            world.SetMonstersDefined(5);
            world.SetMoveLocked(0);
            world.SetSearchFlags(3);
            world.SetSurpriseMask(2);
            world.SetPartyMovementModifier(6);
            world.SetPreviousEclId(27);
            camp.RestoreWorldState(world);
            var exploration = new ExplorationSession(
                camp.Party,
                camp.Clock,
                OpenMap(),
                5,
                5,
                MapFacing.North,
                new FixedRandom(),
                worldState: world);

            exploration.Execute(
                ExplorationAction.MoveForward);
            exploration.WorldMemory.WriteWord(
                0x4B20,
                0x2468);
            exploration.SynchronizeWorldState();
            world.SetMoveLocked(255);
            new LegacyGameSaveWriter()
                .Write(
                    camp,
                    directory,
                    'A');

            var loaded =
                new LegacyGameSaveReader()
                    .Read(directory, 'A');
            var restored =
                loaded.Session.WorldState!;
            var resumed = new ExplorationSession(
                loaded.Session.Party,
                loaded.Session.Clock,
                OpenMap(),
                restored.MapX,
                restored.MapY,
                (MapFacing)restored.Facing,
                new FixedRandom(),
                worldState: restored);

            Assert.Equal(
                5,
                resumed.Map.X);
            Assert.Equal(
                4,
                resumed.Map.Y);
            Assert.Equal(
                MapFacing.North,
                resumed.Map.Facing);
            Assert.Equal(
                0x2468,
                resumed.WorldMemory.ReadWord(
                    0x4B20));
            Assert.Equal(4, resumed.Encounter.Distance);
            Assert.Equal(2, resumed.Encounter.SurpriseMask);
            Assert.True(resumed.Searching);
            Assert.Equal(73, resumed.CombatMorale);
            Assert.Equal(6, resumed.CombatMovementModifier);
            Assert.True(restored.IsRestored);
            Assert.Equal(0x81, restored.CombatResult);
            Assert.Equal(5, restored.MonstersDefined);
            Assert.Equal(255, restored.MoveLocked);
            Assert.Equal(3, restored.SearchFlags);
            Assert.Equal(27, restored.PreviousEclId);
            Assert.Equal(
                loaded.Save.Zone0,
                restored.Zone0.ToArray());
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(
                    directory,
                    recursive: true);
            }
        }
    }

    private static GeoMap OpenMap() =>
        new(
            new byte[256],
            new byte[256],
            new byte[256],
            new byte[256]);

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(
                new(1),
                "M7 Hero",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}
