using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;
using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclScriptCoordinatorTests
{
    [Theory]
    [InlineData(9, false, 9)]
    [InlineData(10, true, 0)]
    public void DamageStopsScriptOnlyWhenNoPartyMemberIsInPlay(
        byte damage, bool defeated, ushort expected)
    {
        // EclDamage, eclvm.pas:1504-1508, 1520-1531, 1560-1565;
        // CallEclScript, eclvm.pas:2005.
        var hero = new Character(
            new(new(1), "Hero", Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        var party = new Party([hero]);
        var session = CreateSession(
        [
            0x2E, 0, 0xE0, 0, 0, 0, 0, 0, damage, 0, 0,
            0x09, 0, 9, 2, 0, 0x4B, 0x00,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()), new GameClock(),
            new EclPartyEventHandler(party, random: new FixedRandom()));

        coordinator.Run(session);

        Assert.Equal(defeated, session.State.PartyDefeated);
        Assert.Equal(expected, session.Memory.ReadWord(0x4B00));
        Assert.Equal(!defeated, hero.InPlay);
    }

    [Fact]
    public void DamageContinuesWhenAnotherPartyMemberRemainsInPlay()
    {
        // EclDamage, eclvm.pas:1560-1565, tests every party member.
        var first = new Character(
            new(new(1), "First", Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new()) { CurrentHitPoints = 10, MaximumHitPoints = 10 };
        var second = new Character(
            new(new(2), "Second", Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new()) { CurrentHitPoints = 20, MaximumHitPoints = 20 };
        var session = CreateSession(
        [
            0x2E, 0, 0xE0, 0, 0, 0, 0, 0, 10, 0, 0,
            0x09, 0, 9, 2, 0, 0x4B, 0x00,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()), new GameClock(),
            new EclPartyEventHandler(new Party([first, second]), random: new FixedRandom()));

        coordinator.Run(session);

        Assert.False(first.InPlay);
        Assert.True(second.InPlay);
        Assert.False(session.State.PartyDefeated);
        Assert.Equal(9, session.Memory.ReadWord(0x4B00));
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, false, 0x4321)]
    [InlineData(true, true, 1)]
    [InlineData(false, true, 0x4321)]
    public void CombatCleanupSetsBankFlagOrPreservesItsPriorWord(
        bool raised, bool demo, ushort expected)
    {
        // PostCombatCreatureCleanup, postcbt.pas:527-539, 655-656; types.pas:500-505.
        var session = CreateSession([]);
        const ushort bankFlag = 0x4CF8;
        session.Memory.WriteWord(bankFlag, 0x4321);
        var handler = new EclEncounterEventHandler(new EclEncounterState(), false);
        handler.CompleteCombat(session, new(
            CombatOutcome: CombatOutcome.PlayerVictory,
            SourceCombatResult: 0,
            MonstersDefeated: 1,
            ResetPostCombatFlags: !demo,
            BankFlagRaised: raised));

        Assert.Equal(expected, session.Memory.ReadWord(bankFlag));
    }

    [Fact]
    public void CombatCleanupRejectsMissingBankFlagResult()
    {
        var session = CreateSession([]);
        var handler = new EclEncounterEventHandler(new EclEncounterState(), false);
        var error = Assert.Throws<InvalidOperationException>(() =>
            handler.CompleteCombat(session, new(
                CombatOutcome: CombatOutcome.PlayerVictory,
                SourceCombatResult: 0,
                MonstersDefeated: 0)));

        Assert.Contains("bank-flag", error.Message);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 9)]
    public void CombatDefeatStopsScriptOnlyWhenPartyDestroyed(bool destroyed, ushort expected)
    {
        // EclRun, eclvm.pas:2005; a revive-zone loss can also write $80
        // without setting partyDefeated (postcbt.pas:174-178, 301-304).
        var session = CreateSession([0x24, 0x09, 0, 9, 2, 0, 0x4B, 0x00]);
        var handler = new EclEncounterEventHandler(
            new EclEncounterState(), false,
            next: new ResponseHandler(new(
                CombatOutcome: destroyed ? CombatOutcome.PlayerDefeat : CombatOutcome.Continuing,
                SourceCombatResult: 0x80,
                MonstersDefeated: 0,
                PartyDefeated: destroyed,
                BankFlagRaised: false)));
        var coordinator = new EclScriptCoordinator(new(new FixedRandom()), new GameClock(), handler);
        session.Memory.WriteWord(KrynnZone1Registers.ReviveFlag, 7);
        session.Memory.WriteWord(KrynnZone1Registers.PartyMovementModifier, 3);
        session.Memory.WriteWord(KrynnZone1Registers.PartySize, 2);
        session.Memory.WriteWord(0x4CF4, 12); // dungeonLevel, types.pas:500-502
        session.Memory.WriteWord(0x4CF5, 1); // mirrorDuel, types.pas:502-503

        coordinator.Run(session);

        Assert.Equal(expected, session.Memory.ReadWord(0x4B00));
        Assert.Equal(0x80, session.Memory.ReadWord(KrynnZone1Registers.CombatResult));
        Assert.Equal(0, session.Memory.ReadWord(KrynnZone1Registers.ReviveFlag));
        Assert.Equal(0, session.Memory.ReadWord(KrynnZone1Registers.PartyMovementModifier));
        Assert.Equal(12, session.Memory.ReadWord(0x4CF4));
        Assert.Equal(0, session.Memory.ReadWord(0x4CF5));
        Assert.Equal(destroyed ? 0 : 2, session.Memory.ReadWord(KrynnZone1Registers.PartySize));
    }

    [Fact]
    public void DemoCombatLeavesPostCombatFlagsIntact()
    {
        // PostCombat exits before flag clearing in demo mode, postcbt.pas:655-656, 694-699.
        var session = CreateSession([]);
        session.Memory.WriteWord(KrynnZone1Registers.ReviveFlag, 7);
        session.Memory.WriteWord(KrynnZone1Registers.PartyMovementModifier, 3);
        var handler = new EclEncounterEventHandler(new EclEncounterState(), false);
        handler.CompleteCombat(session, new(
            CombatOutcome: CombatOutcome.PlayerVictory,
            SourceCombatResult: 0,
            MonstersDefeated: 0,
            ResetPostCombatFlags: false,
            BankFlagRaised: false));

        Assert.Equal(7, session.Memory.ReadWord(KrynnZone1Registers.ReviveFlag));
        Assert.Equal(3, session.Memory.ReadWord(KrynnZone1Registers.PartyMovementModifier));
    }

    [Fact]
    public void ClearingMonstersDoesNotClearDuelBeforeCombat()
    {
        // EclClearMonsters, eclvm.pas:693-728; EclCombat:994.
        var encounter = new EclEncounterState();
        encounter.SetDuel(true);
        var handler = new EclEncounterEventHandler(encounter, false);
        var session = CreateSession([]);

        handler.Handle(new(EclEventKind.ClearMonsters), session);
        Assert.True(encounter.Duel);
        handler.CompleteCombat(session, new(
            CombatOutcome: CombatOutcome.Continuing,
            SourceCombatResult: 0,
            MonstersDefeated: 0,
            BankFlagRaised: false));
        Assert.False(encounter.Duel);
    }

    [Fact]
    public void ClearingMonstersKeepsTheLoadedCreaturesForTheNextFight()
    {
        // eclvm.pas:EclClearMonsters, lines 693-715, zeroes the counts and frees no creature.
        var encounter = new EclEncounterState();
        encounter.LoadMonster(3, 2, 4);
        var handler = new EclEncounterEventHandler(encounter, false);

        handler.Handle(new(EclEventKind.ClearMonsters), CreateSession([]));

        Assert.Equal(0, encounter.CreatureCount);
        Assert.Single(encounter.Monsters);
    }

    [Fact]
    public void ExecuteNextAdvancesClock()
    {
        var clock = new GameClock();
        var session = CreateSession([0x34, 0, 5, 0, 3]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            clock);

        coordinator.ExecuteNext(session);

        Assert.Equal(5, clock[GameClockUnit.Hour]);
    }

    [Fact]
    public void RunAdvancesClockAndRoutesEventsInOrder()
    {
        var clock = new GameClock();
        var session = CreateSession(
        [
            0x34, 0, 5, 0, 3,
            0x0E, 0, 121,
            0x00,
        ]);
        var handler = new RecordingHandler();
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            clock,
            handler);

        var result = coordinator.Run(session);

        Assert.True(result.Stopped);
        Assert.Equal(3, result.InstructionsExecuted);
        Assert.Equal(5, clock[GameClockUnit.Hour]);
        Assert.Equal([EclEventKind.Picture], handler.Events);
    }

    [Theory]
    [InlineData(0x00, true)]
    [InlineData(0x13, false)]
    public void ExitRestoresTheSavedCharacterButTopLevelReturnDoesNot(
        byte stop,
        bool restored)
    {
        // eclvm.pas:EclLoadCharacter, line 182, sets restoreChar;
        // EclExit, lines 59-62, restores savedChar. RETURN at the top
        // level (eclvm.pas, line 440) does not.
        var first = new Character(
            new CharacterIdentity(
                new(1),
                "Member 1",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        var second = new Character(
            new CharacterIdentity(
                new(2),
                "Member 2",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        var party = new Party([first, second]);
        var handler = new EclPartyEventHandler(party);
        handler.SavedCharacter.Save();
        var session = CreateSession([0x0A, 0, 1, stop]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            handler,
            scriptExited: handler.ScriptExited);

        coordinator.Run(session);

        Assert.Same(restored ? first : second, party.Current);
        Assert.Equal(!restored, handler.SavedCharacter.RestorePending);
    }

    [Fact]
    public void ExecuteNextRequiresHandlerForEvent()
    {
        var session = CreateSession([0x0E, 0, 121]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock());

        var error = Assert.Throws<InvalidOperationException>(
            () => coordinator.ExecuteNext(session));

        Assert.Contains("handler", error.Message);
    }

    [Fact]
    public void RunRejectsNonTerminatingScriptAtLimit()
    {
        var session = CreateSession([0x01, 2, 0x14, 0x80]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock());

        var error = Assert.Throws<InvalidOperationException>(
            () => coordinator.Run(session, 3));

        Assert.Contains("limit", error.Message);
    }

    [Fact]
    public void CoordinatorWritesNumericInputResponse()
    {
        var session = CreateSession(
        [
            0x0F, 0, 0, 2, 0x00, 0x4B,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            new ResponseHandler(new(Number: 42)));

        coordinator.ExecuteNext(session);

        Assert.Equal(42, session.Memory.ReadWord(0x4B00));
    }

    [Fact]
    public void CoordinatorWritesEmptyStringAsSpaceAndTerminator()
    {
        var session = CreateSession(
        [
            0x10, 0, 0, 2, 0x00, 0x4B,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            new ResponseHandler(new(Text: string.Empty)));

        coordinator.ExecuteNext(session);

        Assert.Equal(' ', session.Memory.ReadWord(0x4B00));
        Assert.Equal(0, session.Memory.ReadWord(0x4B01));
    }

    [Fact]
    public void CoordinatorRejectsStringInputOverFortyCharacters()
    {
        var session = CreateSession(
        [
            0x10, 0, 0, 2, 0x00, 0x4B,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            new ResponseHandler(new(Text: new string('A', 41))));

        var error = Assert.Throws<InvalidOperationException>(
            () => coordinator.ExecuteNext(session));

        Assert.Contains("40-character", error.Message);
    }

    [Fact]
    public void CoordinatorWritesHorizontalMenuSelection()
    {
        var session = CreateSession(
        [
            0x2B,
            2, 0x00, 0x4B,
            0, 2,
            0x80, 1, 0x02,
            0x80, 1, 0x00,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            new ResponseHandler(new(Number: 0)));

        var result = coordinator.ExecuteNext(session);

        Assert.Equal(0, session.Memory.ReadWord(0x4B00));
        Assert.Equal(2, result.Event?.Options?.Count);
    }

    [Fact]
    public void CoordinatorMovesOwnedExplorationState()
    {
        var map = new GeoMap(
            new byte[256],
            new byte[256],
            new byte[256],
            new byte[256]);
        var state = new ExplorationMapState(
            map,
            0,
            0,
            MapFacing.North);
        var session = CreateSession([0x2D, 2, 0x1E, 0xC0]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            mapState: state);

        coordinator.ExecuteNext(session);

        Assert.Equal(15, state.Y);
    }

    [Fact]
    public void CoordinatorRequiresCombatOutcomeResponse()
    {
        var session = CreateSession([0x24]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            new ResponseHandler(new()));

        var error = Assert.Throws<InvalidOperationException>(
            () => coordinator.ExecuteNext(session));

        Assert.Contains("combat outcome", error.Message);
    }

    [Fact]
    public void CoordinatorReturnsAfterNewScriptEvent()
    {
        var session = CreateSession([0x20, 0, 12, 0x01, 2, 0x14, 0x80]);
        var handler = new RecordingHandler();
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            handler);

        var result = coordinator.Run(session);

        Assert.True(result.Stopped);
        Assert.Equal(1, result.InstructionsExecuted);
        Assert.Equal([EclEventKind.NewScript], handler.Events);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public void CoordinatorAppliesSearchResultToComparisonFlags(
        bool found,
        int expectedFlag)
    {
        var machine = new EclVirtualMachine(new FixedRandom());
        var session = CreateSession([0x32, 0, 3]);
        var coordinator = new EclScriptCoordinator(
            machine,
            new GameClock(),
            new ResponseHandler(new(Found: found)));

        coordinator.ExecuteNext(session);

        Assert.True(machine.ComparisonFlags[expectedFlag]);
        Assert.False(machine.ComparisonFlags[1 - expectedFlag]);
    }

    [Fact]
    public void EncounterHandlerCapsMonsterCountAndApproaches()
    {
        var encounter = new EclEncounterState();
        var handler = new EclEncounterEventHandler(encounter, view3d: false);
        var session = CreateSession(
        [
            0x0B, 0, 7, 0, 200, 0, 3,
            0x0C, 0, 5, 0, 9, 0, 6,
            0x0D,
            0x0D,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            handler);

        coordinator.ExecuteNext(session);
        coordinator.ExecuteNext(session);
        coordinator.ExecuteNext(session);
        coordinator.ExecuteNext(session);

        var monster = Assert.Single(encounter.Monsters);
        Assert.Equal(63, encounter.CreatureCount);
        Assert.Equal(63, monster.Count);
        Assert.Equal(0, encounter.Distance);
        Assert.Equal(
            0,
            session.Memory.ReadWord(
                KrynnZone1Registers.EncounterDistance));
        Assert.Equal(
            0,
            session.Memory.ReadWord(
                KrynnZone1Registers.MonstersDefeated));
    }

    [Fact]
    public void EncounterHandlerRecordsSurpriseMask()
    {
        var encounter = new EclEncounterState();
        var handler = new EclEncounterEventHandler(
            encounter,
            view3d: false);
        var session = CreateSession([0x23, 0, 1, 0, 3, 0, 1, 0, 3]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            handler);

        coordinator.ExecuteNext(session);

        Assert.Equal(2, encounter.SurpriseMask);
        Assert.Equal(
            2,
            session.Memory.ReadWord(
                KrynnZone1Registers.SurpriseMask));
    }

    [Theory]
    [InlineData(CombatOutcome.PlayerVictory, 0)]
    [InlineData(CombatOutcome.PlayerVictory, 1)]
    [InlineData(CombatOutcome.PlayerDefeat, 0x80)]
    [InlineData(CombatOutcome.Continuing, 0x81)]
    public void EncounterCombatWritesSourceResultRegister(
        CombatOutcome outcome,
        ushort expected)
    {
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var handler = new EclEncounterEventHandler(
            encounter,
            view3d: false,
            next: new ResponseHandler(
                new(
                    CombatOutcome: outcome,
                    SourceCombatResult: expected,
                    MonstersDefeated: 2,
                    BankFlagRaised: false)));
        var session = CreateSession([]);
        session.Memory.WriteWord(KrynnZone1Registers.SearchFlags, 3);
        session.Memory.WriteWord(KrynnZone1Registers.EncounterDistance, 4);
        session.Memory.WriteWord(KrynnZone1Registers.SurpriseMask, 2);

        handler.Handle(
            new(EclEventKind.Combat),
            session);

        Assert.Equal(
            expected,
            session.Memory.ReadWord(
                KrynnZone1Registers.CombatResult));
        Assert.Equal(2, session.Memory.ReadWord(
            KrynnZone1Registers.MonstersDefeated));
        // EclCombat, eclvm.pas:997-999 retains only search bit 0.
        Assert.Equal(1, session.Memory.ReadWord(KrynnZone1Registers.SearchFlags));
        // eclvm.pas:976 and eclmenu.pas:353: a fight outside the 3D view
        // stores 2.
        Assert.Equal(2, session.Memory.ReadWord(KrynnZone1Registers.EncounterDistance));
        Assert.Equal(2, session.Memory.ReadWord(KrynnZone1Registers.SurpriseMask));
        Assert.Empty(encounter.Monsters);
    }

    [Fact]
    public void EncounterCombatRejectsMissingSourceResult()
    {
        var handler = new EclEncounterEventHandler(
            new EclEncounterState(),
            view3d: false,
            next: new ResponseHandler(new(CombatOutcome: CombatOutcome.Continuing)));

        Assert.Throws<InvalidOperationException>(() =>
            handler.Handle(new(EclEventKind.Combat), CreateSession([])));
    }

    [Fact]
    public void EncounterSetupUsesOpenMapDistance()
    {
        var walls = new byte[256];
        walls[15 * 16] = 0xF0;
        var map = new ExplorationMapState(
            new GeoMap(
                walls,
                new byte[256],
                new byte[256],
                new byte[256]),
            0,
            0,
            MapFacing.North);
        var encounter = new EclEncounterState();
        var handler = new EclEncounterEventHandler(
            encounter,
            view3d: true,
            mapState: map);
        var session = CreateSession([0x0C, 0, 5, 0, 9, 0, 6]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            handler);

        coordinator.ExecuteNext(session);

        Assert.Equal(1, map.MaximumOpenDistance());
        Assert.Equal(1, encounter.Distance);
        Assert.Equal(9, encounter.RequestedDistance);
        Assert.Equal(
            1,
            session.Memory.ReadWord(
                KrynnZone1Registers.EncounterDistance));
        Assert.Equal(
            0,
            session.Memory.ReadWord(
                KrynnZone1Registers.MonstersDefeated));
    }

    // eclvm.pas:EclCombat, lines 976-978: the zone word, shortened to the
    // open distance ahead (here 1), is the fight's distance.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    public void CombatUsesZoneDistanceCappedByWalls(
        ushort stored,
        byte expected)
    {
        var walls = new byte[256];
        walls[15 * 16] = 0xF0;
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var (handler, seen) = CombatDistanceHandler(encounter, walls);
        var session = CreateSession([]);
        session.Memory.WriteWord(
            KrynnZone1Registers.EncounterDistance, stored);

        handler.Handle(new(EclEventKind.Combat), session);

        Assert.Equal([expected], seen);
        Assert.Equal(
            expected,
            session.Memory.ReadWord(KrynnZone1Registers.EncounterDistance));
    }

    [Fact]
    public void ClearMonstersKeepsTheDistanceForTheNextFight()
    {
        // eclvm.pas:EclClearMonsters, lines 693-710, leaves monsterDist.
        var encounter = new EclEncounterState();
        var (handler, seen) = CombatDistanceHandler(encounter, new byte[256]);
        var session = CreateSession([]);
        handler.Handle(
            new(EclEventKind.SetupMonster, Values: [5, 2, 6]), session);

        handler.Handle(new(EclEventKind.ClearMonsters), session);
        Assert.Equal(2, encounter.Distance);
        encounter.LoadMonster(7, 1, 3);
        handler.Handle(new(EclEventKind.Combat), session);

        Assert.Equal([(byte)2], seen);
    }

    [Fact]
    public void CombatWithoutMonstersLeavesTheDistanceAlone()
    {
        // eclvm.pas:920: only a fight reaches lines 976-978.
        var encounter = new EclEncounterState();
        var (handler, _) = CombatDistanceHandler(encounter, new byte[256]);
        var session = CreateSession([]);
        session.Memory.WriteWord(KrynnZone1Registers.EncounterDistance, 4);

        handler.Handle(new(EclEventKind.Combat), session);

        Assert.Equal(
            4,
            session.Memory.ReadWord(KrynnZone1Registers.EncounterDistance));
    }

    private static (EclEncounterEventHandler Handler, List<byte> Seen)
        CombatDistanceHandler(EclEncounterState encounter, byte[] walls)
    {
        var map = new ExplorationMapState(
            new GeoMap(
                walls,
                new byte[256],
                new byte[256],
                new byte[256]),
            0,
            0,
            MapFacing.North);
        var seen = new List<byte>();
        var handler = new EclEncounterEventHandler(
            encounter,
            view3d: true,
            mapState: map,
            next: new CallbackHandler(() =>
            {
                seen.Add(encounter.Distance);
                return new(
                    CombatOutcome: CombatOutcome.PlayerVictory,
                    SourceCombatResult: 0,
                    MonstersDefeated: 0,
                    BankFlagRaised: false);
            }));
        return (handler, seen);
    }

    private sealed class CallbackHandler(Func<EclEventResponse> respond)
        : IEclEventHandler
    {
        public EclEventResponse? Handle(
            EclEvent eclEvent,
            EclSession session) => respond();
    }

    [Fact]
    public void ResourceHandlerLoadsMapAndPreservesSpecialPieceRules()
    {
        var resources = new EclResourceState();
        var loader = new RecordingResourceLoader();
        var handler = new EclResourceEventHandler(
            resources,
            loader,
            view3d: true,
            areaGraphics: true);
        var session = CreateSession(
        [
            0x21, 0, 12, 0, 0, 0, 0,
            0x37, 0, 7, 0, 9, 0, 127,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            handler);

        coordinator.ExecuteNext(session);
        coordinator.ExecuteNext(session);

        Assert.Equal((byte)12, resources.MapId);
        Assert.NotNull(resources.Map);
        Assert.False(resources.MovementLocked);
        Assert.Equal([7, null, null], resources.WallSetIds);
        Assert.Equal([((byte)12, -1)], loader.Maps);
        Assert.Equal([((byte)7, 1)], loader.WallSets);
    }

    [Fact]
    public void ResourceHandlerUsesWallSetZeroFor127FirstSlot()
    {
        var resources = new EclResourceState();
        var loader = new RecordingResourceLoader();
        var handler = new EclResourceEventHandler(
            resources,
            loader,
            view3d: false);
        var session = CreateSession(
        [
            0x37, 0, 127, 0, 9, 0, 10,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            handler);

        coordinator.ExecuteNext(session);

        Assert.Equal(0, resources.WallSetIds[0]);
        Assert.Equal([((byte)0, 1)], loader.WallSets);
    }

    private static EclSession CreateSession(byte[] instructions)
    {
        const int headerLength = 20;
        var code = new byte[0x30];
        Array.Copy(instructions, 0, code, headerLength, instructions.Length);
        return new EclSession(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                code,
                headerLength));
    }

    private sealed class RecordingHandler : IEclEventHandler
    {
        public List<EclEventKind> Events { get; } = [];

        public EclEventResponse? Handle(
            EclEvent eclEvent,
            EclSession session)
        {
            Events.Add(eclEvent.Kind);
            return null;
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }

    private sealed class ResponseHandler(EclEventResponse response)
        : IEclEventHandler
    {
        public EclEventResponse? Handle(
            EclEvent eclEvent,
            EclSession session) =>
            response;
    }

    private sealed class RecordingResourceLoader : IEclResourceLoader
    {
        public List<(byte Id, int Unused)> Maps { get; } = [];
        public List<(byte Id, int Slot)> WallSets { get; } = [];

        public GeoMap LoadMap(byte id)
        {
            Maps.Add((id, -1));
            return new(
                new byte[256],
                new byte[256],
                new byte[256],
                new byte[256]);
        }

        public void LoadWallSet(byte id, int slot) =>
            WallSets.Add((id, slot));
    }
}
