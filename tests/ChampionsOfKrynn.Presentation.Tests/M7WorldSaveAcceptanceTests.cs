using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Saves;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Combat;
using ChampionsOfKrynn.Presentation.Exploration;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class M7WorldSaveAcceptanceTests
{
    [Fact]
    public void ExplorationExposesTheSharedMoonPhases()
    {
        var party = new Party([CreateCharacter()]);
        var world = new KrynnWorldState();
        for (var day = 0; day < 2; day++)
        {
            world.AdvanceTopJunctions();
        }
        var map = new GeoMap(
            new byte[256],
            new byte[256],
            new byte[256],
            new byte[256]);

        var exploration = new ExplorationSession(
            party,
            new GameClock(),
            map,
            5,
            5,
            MapFacing.North,
            new FixedRandom(),
            worldState: world);

        Assert.Equal((0, 1, 0), exploration.TopJunctions);
    }

    [Fact]
    public void EnteringTheHallAfterRestingKeepsTheMoonPhases()
    {
        // gametime.pas:46-75 keeps the moon phases in zone 0, the same
        // memory the scripts use (types.pas:506-509), so a rest in camp
        // and the next script share one copy. eclvm.pas:1809-1815 runs
        // the party menu from PROGRAM 0 without touching them.
        var startup = new StartupMenuSession(new FixedRandom());
        startup.Party.Add(CreateCharacter());
        var world = new KrynnWorldState();
        startup.Camp.RestoreWorldState(world);
        var begin = startup.Options
            .Select((option, index) => (option, index))
            .Single(pair =>
                pair.option.Action ==
                    StartupMenuAction.BeginAdventuring)
            .index;
        startup.MoveSelection(begin);
        startup.Activate();

        var code = new byte[0x40];
        byte[] program = [0x38, 0, 0];
        Array.Copy(program, 0, code, 0x20, program.Length);
        ushort[] entries = [0x8000, 0x8020, 0x8000, 0x8000, 0x8000];
        var events = new byte[256];
        events[4 * 16 + 5] = 1;
        var exploration = new ExplorationSession(
            startup.Party,
            startup.Camp.Clock,
            new GeoMap(
                new byte[256],
                new byte[256],
                events,
                new byte[256]),
            5,
            5,
            MapFacing.North,
            new FixedRandom(),
            new EclScript(entries, code, 0),
            worldState: world);
        Assert.True(exploration.InitializeScene(), exploration.Status);
        exploration.Execute(ExplorationAction.TurnLeft);
        exploration.Execute(ExplorationAction.TurnRight);

        // Two days of rest: the red moon's counter limit is 1, so its
        // phase steps on the second day (gametime.pas:73).
        startup.Camp.RestFor(2 * 1_440);
        startup.Camp.SetDifficulty(Difficulty.Champion);
        Assert.Equal((0, 1, 0), exploration.TopJunctions);

        exploration.Execute(ExplorationAction.MoveForward);

        Assert.Equal((0, 1, 0), exploration.TopJunctions);
        Assert.True(exploration.ConsumeMainMenuEntry());
        startup.ReturnFromActiveAdventure(exploration.TrainingMask);
        Assert.Equal((0, 1, 0), startup.TopJunctions);
        Assert.Equal(2, world.TopJunctionCounter(0));
        Assert.Equal(0, world.TopJunctionCounter(1));
        Assert.Equal(2, world.TopJunctionCounter(2));
        Assert.Equal(5, world.Difficulty);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    public void EclDamageAcknowledgementControlsResumeAndDefeat(
        int entry, bool fatal)
    {
        // EclDamage, eclvm.pas:1560-1574; CallEclScript:2005;
        // GameLoop:2144-2152; fixmain.pas:131-135.
        var startup = new StartupMenuSession(new FixedRandom());
        var hero = CreateCharacter();
        startup.Party.Add(hero);
        var world = new KrynnWorldState();
        startup.Camp.RestoreWorldState(world);
        var begin = startup.Options
            .Select((option, index) => (option, index))
            .Single(pair => pair.option.Action == StartupMenuAction.BeginAdventuring)
            .index;
        startup.MoveSelection(begin);
        startup.Activate();

        var code = new byte[0x40];
        byte[] instructions =
        [
            0x2E, 0, 0xE0, 0, 0, 0, 0, 0, fatal ? (byte)21 : (byte)9, 0, 0,
            0x09, 0, 9, 2, 0, 0x4B, 0x00,
        ];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        ushort[] entries = [0x8000, 0x8000, 0x8000, 0x8000, 0x8000];
        entries[entry == 0 ? 4 : entry == 1 ? 2 : 1] = 0x8020;
        var events = new byte[256];
        events[4 * 16 + 5] = 1;
        var map = new GeoMap(new byte[256], new byte[256], events, new byte[256]);
        var exploration = new ExplorationSession(
            startup.Party, startup.Camp.Clock, map, 5, 5, MapFacing.North,
            new FixedRandom(), new EclScript(entries, code, 0), worldState: world);

        Assert.True(exploration.InitializeScene(), exploration.Status);
        if (entry == 1)
        {
            Assert.False(exploration.BeginCamp());
        }
        else if (entry == 2)
        {
            exploration.Execute(ExplorationAction.MoveForward);
        }

        Assert.Equal(EclEventKind.Damage, exploration.InteractionKind);
        Assert.Equal(0, exploration.WorldMemory.ReadWord(0x4B00));
        Assert.Equal(fatal ? "The entire party is killed!" : "Damage suffered.",
            exploration.InteractionTitle);
        Assert.Contains(
            fatal
                ? "M7 Hero dies."
                : "M7 Hero is hit FOR 9 points of Damage.",
            exploration.SceneText);
        Assert.False(exploration.PartyDefeated);
        var position = (exploration.Map.X, exploration.Map.Y);
        exploration.Execute(ExplorationAction.MoveForward);
        Assert.Equal(position, (exploration.Map.X, exploration.Map.Y));
        Assert.False(exploration.BeginCamp());
        Assert.True(exploration.SubmitInteraction(), exploration.Status);
        Assert.Equal(fatal, exploration.PartyDefeated);
        Assert.Equal(fatal ? 0 : 9, exploration.WorldMemory.ReadWord(0x4B00));
        Assert.Equal(!fatal, hero.InPlay);
        Assert.Equal(entry == 1 && !fatal, exploration.ConsumeCampEntry());
        if (fatal)
        {
            startup.ReturnAfterPartyDefeat();
            Assert.Empty(startup.Party.Members);
            Assert.Null(startup.Camp.WorldState);
            Assert.Equal(StartupMenuMode.MainMenu, startup.Mode);
            Assert.False(startup.ExitRequested);
        }
        else
        {
            Assert.Same(world, startup.Camp.WorldState);
            Assert.Equal(StartupMenuMode.Adventure, startup.Mode);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DemoDamageAutomaticallyAcknowledgesAndReportsDefeat(bool fatal)
    {
        // EclDamage always pauses; fixmain.pas:136-148 restarts the demo selector.
        var hero = CreateCharacter();
        var startup = new StartupMenuSession(new FixedRandom());
        startup.BeginDemo();
        startup.Party.Add(hero);
        var code = new byte[0x40];
        byte[] instructions =
        [
            0x2E, 0, 0xE0, 0, 0, 0, 0, 0, fatal ? (byte)10 : (byte)9, 0, 0,
            0x09, 0, 9, 2, 0, 0x4B, 0x00,
        ];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript([0x8000, 0x8000, 0x8000, 0x8000, 0x8020], code, 0);
        var exploration = new ExplorationSession(
            startup.Party, startup.Camp.Clock, OpenMap(), 5, 5,
            MapFacing.North, new FixedRandom(), script, automatic: true);

        Assert.True(exploration.InitializeScene());
        Assert.Equal(EclEventKind.Damage, exploration.InteractionKind);
        Assert.True(exploration.SubmitAutomaticInteraction());
        Assert.True(exploration.SceneCompleted);
        Assert.Equal(fatal, exploration.PartyDefeated);
        Assert.Equal(fatal ? 0 : 9, exploration.WorldMemory.ReadWord(0x4B00));
        startup.ReturnFromDemo();
        Assert.False(startup.IsDemo);
        Assert.Empty(startup.Party.Members);
    }

    [Fact]
    public void LethalDamageAfterCombatWaitsBeforeReturningToMenu()
    {
        // EclDamage and CallEclScript, eclvm.pas:1560-1574, 2005.
        var startup = new StartupMenuSession(new FixedRandom());
        startup.Party.Add(CreateCharacter());
        var world = new KrynnWorldState();
        startup.Camp.RestoreWorldState(world);
        var begin = startup.Options
            .Select((option, index) => (option, index))
            .Single(pair => pair.option.Action == StartupMenuAction.BeginAdventuring)
            .index;
        startup.MoveSelection(begin);
        startup.Activate();
        var code = new byte[0x40];
        byte[] instructions =
        [
            0x24,
            0x2E, 0, 0xE0, 0, 0, 0, 0, 0, 10, 0, 0,
            0x09, 0, 9, 2, 0, 0x4B, 0x00,
        ];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript([0x8000, 0x8000, 0x8000, 0x8000, 0x8020], code, 0);
        var exploration = new ExplorationSession(
            startup.Party, startup.Camp.Clock, OpenMap(), 5, 5,
            MapFacing.North, new FixedRandom(), script, worldState: world);

        Assert.True(exploration.InitializeScene());
        Assert.Equal(EclEventKind.Combat, exploration.InteractionKind);
        startup.GameLoop.StartCombat();
        startup.GameLoop.EnterPostCombat();
        Assert.True(exploration.SubmitCombat(
            CombatOutcome.PlayerVictory, 0, 0, bankFlagRaised: false));
        startup.CompletePostCombat(CombatOutcome.PlayerVictory);
        Assert.Equal(EclEventKind.Damage, exploration.InteractionKind);
        Assert.False(exploration.PartyDefeated);
        Assert.True(exploration.SubmitInteraction());
        Assert.True(exploration.PartyDefeated);
        Assert.Equal(0, exploration.WorldMemory.ReadWord(0x4B00));
        startup.ReturnAfterPartyDefeat();
        Assert.Equal(StartupMenuMode.MainMenu, startup.Mode);
        Assert.Empty(startup.Party.Members);
        Assert.Null(startup.Camp.WorldState);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CombatLossStopsOrResumesEclBeforeMenuTransition(bool reviveZone)
    {
        // CallEclScript and GameLoop, eclvm.pas:2005, 2144-2152;
        // PostCombatSummary, postcbt.pas:290-304; fixmain.pas:131-135.
        var startup = new StartupMenuSession(new FixedRandom());
        var hero = CreateCharacter();
        startup.Party.Add(hero);
        var world = new KrynnWorldState();
        startup.Camp.RestoreWorldState(world);
        var begin = startup.Options
            .Select((option, index) => (option, index))
            .Single(pair => pair.option.Action == StartupMenuAction.BeginAdventuring)
            .index;
        startup.MoveSelection(begin);
        startup.Activate();

        var code = new byte[0x40];
        byte[] instructions = [0x24, 0x09, 0, 9, 2, 0, 0x4B, 0x00];
        Array.Copy(instructions, 0, code, 0x20, instructions.Length);
        var script = new EclScript([0x8000, 0x8000, 0x8000, 0x8000, 0x8020], code, 0);
        var exploration = new ExplorationSession(
            startup.Party, startup.Camp.Clock, OpenMap(), 5, 5,
            MapFacing.North, new FixedRandom(), script, worldState: world);
        if (reviveZone)
        {
            exploration.WorldMemory.WriteWord(KrynnZone1Registers.ReviveFlag, 1);
        }
        Assert.True(exploration.InitializeScene(), exploration.Status);
        startup.GameLoop.StartCombat();
        startup.GameLoop.EnterPostCombat();

        hero.Status = CreatureStatus.Dying;
        hero.CurrentHitPoints = 0;
        var enemy = new Character(
            new(new(2), "Enemy", Race.Monster, CharacterClass.Fighter, 0, 0),
            new(), new())
        {
            Status = CreatureStatus.Running,
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var combat = new CombatEncounterResult(
            new(CombatOutcome.PlayerDefeat, 1, 0, 1,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()), [], []);
        var screen = new PostCombatScreenSession(
            startup.Party, combat, combatants, reviveZone: exploration.CombatReviveZone);
        Assert.Equal(0x80, screen.SourceCombatResult);
        Assert.Equal(!reviveZone, screen.Resolution.PartyDestroyed);
        Assert.True(exploration.SubmitCombat(
            screen.Resolution.Outcome, screen.SourceCombatResult,
            screen.MonstersDefeated, screen.BankFlagRaised), exploration.Status);
        Assert.Equal(0x80, world.CombatResult);
        Assert.Equal(reviveZone ? 9 : 0, exploration.WorldMemory.ReadWord(0x4B00));

        startup.CompletePostCombat(screen.Resolution.Outcome);

        Assert.False(startup.ExitRequested);
        Assert.Equal(reviveZone ? GameLoopPhase.Exploration : GameLoopPhase.MainMenu, startup.GameLoop.Phase);
        Assert.Equal(reviveZone ? StartupMenuMode.Adventure : StartupMenuMode.MainMenu, startup.Mode);
        if (reviveZone)
        {
            Assert.Same(world, startup.Camp.WorldState);
            Assert.Single(startup.Party.Members);
        }
        else
        {
            Assert.Null(startup.Camp.WorldState);
            Assert.Empty(startup.Party.Members);
        }
    }

    [Fact]
    public void LoadedWorldSurvivesMovementScriptCombatCampAndReload()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"m7-flow-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var zone0 = new byte[KrynnWorldState.Zone0Length];
            zone0[0x40] = 7;
            var seed = new CampSession(new Party([CreateCharacter()]));
            seed.RestoreWorldState(new KrynnWorldState(
                zone0,
                new byte[KrynnWorldState.Zone1Length],
                new byte[KrynnWorldState.Zone2Length],
                1, 5, 5, (byte)MapFacing.North, 0, 0, 1, 4,
                [-1, -1, -1], [0, 0, 0]));
            seed.RequireKrynnWorld().SetSearchFlags(3);
            new LegacyGameSaveWriter().Write(seed, directory, 'A');

            var camp = new LegacyGameSaveReader().Read(directory, 'A').Session;
            var world = camp.RequireKrynnWorld();
            var events = new byte[256];
            events[4 * 16 + 5] = 7;
            var map = new GeoMap(new byte[256], new byte[256], events, new byte[256]);
            var code = new byte[0x60];
            // EclArithmetic/EclSave, eclvm.pas:115-163; EclCombat:909-1004.
            byte[] onMove =
            [
                0x04, 1, 0x20, 0x4B, 0, 1, 2, 0x20, 0x4B,
                0x0B, 0, 7, 0, 1, 0, 3,
                0x24,
                0x09, 1, 0xF8, 0x4C, 2, 0x23, 0x4B,
                0x09, 0, 9, 2, 0x21, 0x4B,
                0x00,
            ];
            byte[] preCamp = [0x09, 0, 11, 2, 0x22, 0x4B, 0x00];
            Array.Copy(onMove, 0, code, 0x14, onMove.Length);
            Array.Copy(preCamp, 0, code, 0x40, preCamp.Length);
            var script = new EclScript(
                [0x8000, 0x8014, 0x8040, 0x8000, 0x8000], code, 0);
            var exploration = new ExplorationSession(
                camp.Party, camp.Clock, map, world.MapX, world.MapY,
                (MapFacing)world.Facing, new FixedRandom(), script, worldState: world);

            exploration.Execute(ExplorationAction.MoveForward);
            Assert.Equal(EclEventKind.Combat, exploration.InteractionKind);
            Assert.Equal(8, exploration.WorldMemory.ReadWord(0x4B20));
            Assert.Equal(1, exploration.Encounter.CreatureCount);
            Assert.Equal((5, 4), (world.MapX, world.MapY));

            var hero = camp.Party.Members[0];
            var enemy = new Character(
                new(new(2), "Enemy", Race.Monster, CharacterClass.Fighter, 0, 0),
                new(), new())
            {
                CurrentHitPoints = 2,
                MaximumHitPoints = 2,
            };
            var player = new CombatantState(hero, CombatSide.Player, new(1, 1), true)
            {
                InitiativeModifier = 10,
            };
            var monster = new CombatantState(enemy, CombatSide.Enemy, new(2, 1), false);
            var combat = new CombatSession([player, monster], new FixedRandom());
            combat.Start();
            combat.BeginRound();
            var attack = new CombatAttackCommand(new MaximumRandom()).Execute(
                combat, player, monster, 4);
            Assert.True(attack.Hit);
            while (combat.AdvanceTurn()) { }
            var round = combat.EndRound();
            Assert.Equal(CombatOutcome.PlayerVictory, round.Outcome);
            var result = new CombatEncounterResult(combat.EndAndCleanup(round.Outcome), [], [round]);
            var postCombat = new PostCombatScreenSession(camp.Party, result, [player, monster]);
            exploration.SetCombatGameDelay(4);
            exploration.SetCombatAttackedAlly(true);
            Assert.True(exploration.SubmitCombat(
                postCombat.Resolution.Outcome,
                postCombat.SourceCombatResult,
                postCombat.MonstersDefeated,
                postCombat.BankFlagRaised));

            Assert.Equal(9, exploration.WorldMemory.ReadWord(0x4B21));
            Assert.Equal(1, exploration.WorldMemory.ReadWord(0x4B23));
            Assert.True(exploration.BeginCamp());
            Assert.True(exploration.ConsumeCampEntry());
            camp.Enter();
            camp.AdvanceTime(7);
            new LegacyGameSaveWriter().Write(camp, directory, 'B');
            camp.Exit();

            // SaveLoad.SaveGame and LoadGame, saveload.pas:625-713, 759-825.
            var reloaded = new LegacyGameSaveReader().Read(directory, 'B').Session;
            var restored = reloaded.RequireKrynnWorld();
            var resumed = new ExplorationSession(
                reloaded.Party, reloaded.Clock, map, restored.MapX, restored.MapY,
                (MapFacing)restored.Facing, new FixedRandom(), worldState: restored);
            Assert.Equal((5, 4, MapFacing.North), (resumed.Map.X, resumed.Map.Y, resumed.Map.Facing));
            Assert.Equal(8, resumed.WorldMemory.ReadWord(0x4B20));
            Assert.Equal(9, resumed.WorldMemory.ReadWord(0x4B21));
            Assert.Equal(11, resumed.WorldMemory.ReadWord(0x4B22));
            Assert.Equal(1, resumed.WorldMemory.ReadWord(0x4B23));
            Assert.Equal(1, restored.BankFlag);
            Assert.Equal(0, restored.CombatResult);
            Assert.Equal(1, restored.MonstersDefeated);
            Assert.Equal(1, restored.SearchFlags);
            Assert.Equal(4, restored.GameDelay);
            Assert.True(restored.AttackedAlly);
            Assert.Equal(hero.CurrentHitPoints, Assert.Single(reloaded.Party.Members).CurrentHitPoints);
            Assert.Equal(camp.Clock[GameClockUnit.Minute], reloaded.Clock[GameClockUnit.Minute]);
            Assert.Equal(camp.Clock[GameClockUnit.TenMinutes], reloaded.Clock[GameClockUnit.TenMinutes]);
            Assert.True(resumed.Searching);
            resumed.Execute(ExplorationAction.ToggleSearch);
            Assert.False(resumed.Searching);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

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
            world.SetMonstersDefeated(5);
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
                loaded.Session.RequireKrynnWorld();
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
            Assert.Equal(5, restored.MonstersDefeated);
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

    private sealed class MaximumRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            maximumInclusive;
    }
}
