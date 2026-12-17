using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Console.Camp;
using ChampionsOfKrynn.Console.Combat;
using ModernGoldBox.Engine;

namespace ModernGoldBox.App;

public static class ExplorationDemoRunner
{
    public static void Run()
    {
        var random = new SystemRandom();
        var saveDirectory = Path.Combine(
            Environment.CurrentDirectory,
            "saves");
        var campSession = LoadCampSessionOrCreate(saveDirectory);
        var party = campSession.Party;
        var clock = campSession.Clock;
        var mapState = CreateMapState();
        var doorService = new ExplorationDoorCommandService(
            new PickLockCommand(random),
            new BashDoorCommand(random),
            new KnockCommand(),
            mapState);
        var movementService = new ExplorationMoveCommandService(
            mapState,
            clock,
            overland: new OverlandMovementState(10, 7),
            gameTime: campSession);
        var coordinator = new ExplorationLoopCoordinator(
            doorService,
            movementService,
            new EclScriptCoordinator(
                new EclVirtualMachine(random),
                clock,
                gameTime: campSession));
        var gameLoop = new GameLoopSession();
        gameLoop.EnterExploration();
        movementService.Enter3DMovementMode();
        Console.WriteLine("Synthetic exploration demo");
        Console.WriteLine(
            "Commands: [W] forward, [A] left, [D] right, [X] turn around, [B] battle, [C] camp, [Q] quit");
        var movementLock = (byte)0;
        while (gameLoop.Phase is not GameLoopPhase.Ended)
        {
            Console.Write(
                $"{gameLoop.Phase} at ({mapState.X},{mapState.Y}) facing {mapState.Facing}. > ");
            var line = Console.ReadLine();
            if (line is null)
            {
                break;
            }

            switch (line.Trim().ToUpperInvariant())
            {
                case "W":
                    var result = coordinator.Resolve(
                        party,
                        movementLock,
                        bashAllowed: true,
                        pickAllowed: true,
                        knockAllowed: true,
                        searching: false);
                    movementLock = result.MovementLock;
                    Console.WriteLine(
                        result.Move is { } move
                            ? $"Moved: ({move.X},{move.Y}), facing {mapState.Facing}"
                            : $"No move: {result.Movement.Disposition}");
                    break;
                case "A":
                    movementService.Move3D(
                        ExplorationInput.Left,
                        searching: false);
                    Console.WriteLine($"Facing {mapState.Facing}");
                    break;
                case "D":
                    movementService.Move3D(
                        ExplorationInput.Right,
                        searching: false);
                    Console.WriteLine($"Facing {mapState.Facing}");
                    break;
                case "X":
                    movementService.Move3D(
                        ExplorationInput.Down,
                        searching: false);
                    Console.WriteLine($"Facing {mapState.Facing}");
                    break;
                case "C":
                    if (gameLoop.Phase == GameLoopPhase.Exploration)
                    {
                        gameLoop.EnterCamp();
                        RunCampMenu(campSession);
                        gameLoop.EnterExploration();
                    }
                    break;
                case "B":
                    if (gameLoop.Phase == GameLoopPhase.Exploration)
                    {
                        gameLoop.StartCombat();
                        var combatResult = RunSyntheticEclEncounter(
                            party,
                            clock,
                            mapState);
                        gameLoop.EnterPostCombat();
                        var resolution = PostCombatResolver.Resolve(
                            party,
                            duel: false,
                            reviveZone: false);
                        gameLoop.CompletePostCombat(
                            resolution.Outcome);
                        if (resolution.PartyDestroyed)
                        {
                            Console.WriteLine("The party was defeated.");
                            return;
                        }
                        else
                        {
                            Console.WriteLine(
                                $"Post-combat result: {resolution.Outcome}");
                        }
                    }
                    break;
                case "Q":
                    gameLoop.Quit();
                    break;
                default:
                    Console.WriteLine("Unknown command.");
                    break;
            }
        }
    }

    private static void RunCampMenu(CampSession session)
        {
            var presentation = new ConsoleCampPresentation(
                Console.In,
                Console.Out);
            var party = session.Party;
            var commands = new CampCommandService(
                new RuleBookCheck(
                    new SystemRandom(),
                    presentation.ReadCopyProtectionAnswer));
            var spellDefinitions = KnownSpellDefinitions.All
                .ToDictionary(definition => definition.Id);
            var restService = new ConsoleCampRestService(
                Console.In,
                Console.Out);
            var restCommand = new CampRestCommand(
                new CampSpellPreparation(KnownSpellDefinitions.All),
                restService);
            var memorizeCommand = new CampMemorizeCommand(
                KnownSpellDefinitions.All);
            var scribeCommand = new CampScribeCommand(
                KnownSpellDefinitions.All);
            var fixCommand = new CampFixCommand(
                new SystemRandom(),
                restService);
            var castCommand = new CampCastCommand(
                new SystemRandom());
            var noncombatTargets = new NoncombatSpellTargetService();

            session.Enter();
            while (session.IsActive)
            {
                var command = presentation.ReadCommand();
                if (command is null)
                {
                    Console.WriteLine("Unknown camp command.");
                    continue;
                }

                var result = commands.Execute(session, command.Value);
                presentation.WriteResult(result);
                if (result.Request?.Command is CampCommand.View &&
                    party.Current is not null)
                {
                    presentation.WriteCharacter(party.Current);
                }
                else if (result.Request?.Command is CampCommand.Cast &&
                         party.Current is not null)
                {
                    var selection = presentation.ReadCastSelection(
                        party.Current,
                        spellDefinitions);
                    if (selection is not null)
                    {
                        var targetSelection = presentation.ReadCastTargets(
                            party,
                            spellDefinitions[selection.Spell],
                            noncombatTargets);
                        if (targetSelection.CastAllowed)
                        {
                            presentation.WriteCastResult(
                                castCommand.Execute(
                                    party.Current,
                                    targetSelection.Targets,
                                    selection.Spell,
                                    selection.Source));
                        }
                    }
                }
                else if (result.Request?.Command is CampCommand.Memorize &&
                         party.Current is not null)
                {
                    var spell = presentation.ReadMemorizeSpell(
                        party.Current,
                        spellDefinitions);
                    if (spell is not null)
                    {
                        var activity = memorizeCommand.Execute(
                            party.Current,
                            spell.Value);
                        presentation.WriteSpellActivityResult(
                            "memorization",
                            activity.Succeeded,
                            activity.FailureReason);
                    }
                }
                else if (result.Request?.Command is CampCommand.Scribe &&
                         party.Current is not null)
                {
                    var selection = presentation.ReadScribeSelection(
                        party.Current,
                        spellDefinitions);
                    if (selection is not null)
                    {
                        var activity = scribeCommand.Execute(
                            party.Current,
                            selection.Spell,
                            selection.SourceItem,
                            selection.SourceSlot);
                        presentation.WriteSpellActivityResult(
                            "scribing",
                            activity.Succeeded,
                            activity.FailureReason);
                    }
                }
                else if (result.Request?.Command is CampCommand.Rest)
                {
                    var rest = restCommand.Execute(party);
                    var time = session.AdvanceRestTime(rest.ElapsedMinutes);
                    presentation.WriteRestResult(rest);
                    presentation.WriteExpiredEffects(
                        time.ExpiredEffects);
                    presentation.WriteSpellCompletions(
                        rest.Completions,
                        party);
                    presentation.WriteNaturalHealing(
                        time.NaturalHealing,
                        party);
                }
                else if (result.Request?.Command is CampCommand.Fix)
                {
                    var fix = fixCommand.Execute(party);
                    var time = session.AdvanceRestTime(fix.ElapsedMinutes);
                    presentation.WriteFixResult(fix);
                    presentation.WriteExpiredEffects(
                        time.ExpiredEffects);
                    presentation.WriteNaturalHealing(
                        time.NaturalHealing,
                        party);
                }
                else if (result.Request?.Command is CampCommand.Alter)
                {
                    presentation.EditAlterMenu(
                        session,
                        commands);
                }
                else if (result.Request?.Command is CampCommand.Save)
                {
                    var slot = presentation.ReadPartySaveSlot();
                    if (slot is { } selectedSlot)
                    {
                        try
                        {
                            var writer = new PartySaveWriter(
                            [
                                Path.Combine(
                                    Environment.CurrentDirectory,
                                    "origin source"),
                                Path.Combine(
                                    Environment.CurrentDirectory,
                                    "original content"),
                            ]);
                            var saveDirectory = Path.Combine(
                                Environment.CurrentDirectory,
                                "saves");
                            var files = writer.Write(
                                session,
                                saveDirectory,
                                selectedSlot);
                            Console.WriteLine(
                                $"Saved party to {Path.GetFileName(files.Manifest)}.");
                        }
                        catch (IOException exception)
                        {
                            Console.WriteLine(
                                $"Save failed: {exception.Message}");
                        }
                    }
                }
            }
        }

    private static CampSession LoadCampSessionOrCreate(
        string saveDirectory)
    {
        var reader = new PartySaveReader();
        var slots = reader.Discover(saveDirectory);
        if (slots.Count == 0)
        {
            return new(CreateParty());
        }

        Console.WriteLine(
            $"Saved party slots: {string.Join(", ", slots)}");
        Console.Write(
            "Load slot A-J, or Enter to start a new party: ");
        var response = Console.ReadLine();
        if (!string.IsNullOrWhiteSpace(response))
        {
            var slot = char.ToUpperInvariant(
                response.Trim()[0]);
            if (slots.Contains(slot))
            {
                try
                {
                    var session = reader.Read(saveDirectory, slot);
                    Console.WriteLine(
                        $"Loaded party save {slot}.");
                    return session;
                }
                catch (Exception exception) when (
                    exception is IOException or
                    InvalidDataException or
                    EndOfStreamException)
                {
                    Console.WriteLine(
                        $"Load failed: {exception.Message}");
                }
            }
            else
            {
                Console.WriteLine("Unknown save slot.");
            }
        }

        return new(CreateParty());
    }

    private static CombatEncounterResult RunSyntheticEclEncounter(
        Party party,
        GameClock clock,
        ExplorationMapState mapState)
    {
        var random = new SystemRandom();
        var encounter = new EclEncounterState();
        var factory = new EclCombatEncounterFactory(
            new SyntheticCreatureCatalog());
        var resources = new EclResourceState();
        resources.LoadMap(0, mapState.Map);
        var arenaProvider = new EclCombatArenaProvider(
            resources,
            mapState,
            random,
            view3d: true);
        var combatHandler = new EclCombatEventHandler(
            party,
            encounter,
            factory,
            arenaProvider.Create,
            random,
            (_, index) => new(1, 1 + index),
            index => new(3 + index, 1),
            combatant => combatant.IsPartyMember
                ? new(2, 1, 8)
                : new(2, 1, 4),
            roundLimit: 5,
            placeCombatants: (arena, combatants) =>
            {
                var unplaced = new CombatPlacementService(
                        arena,
                        new GeoDungeonArenaSource(
                            mapState.Map),
                        mapState.X,
                        mapState.Y,
                        overland: false)
                    .PlaceAll(
                        combatants,
                        (GridDirection)mapState.Facing,
                        encounter.Distance);
                if (unplaced.Count > 0)
                {
                    throw new InvalidOperationException(
                        $"{unplaced.Count} combatants could not be placed in the generated arena.");
                }
            });
        var encounterHandler = new EclEncounterEventHandler(
            encounter,
            view3d: true,
            mapState: mapState,
            next: combatHandler);
        var script = CreateSyntheticCombatScript();
        var coordinator = new EclScriptCoordinator(
            new EclVirtualMachine(random),
            clock,
            encounterHandler);
        coordinator.Run(script);
        var result = combatHandler.LastEncounter ??
            throw new InvalidOperationException(
                "The synthetic ECL encounter did not run combat.");
        new ConsoleCombatPresentation(Console.Out)
            .WriteEncounter(result);
        return result;
    }

    private static EclSession CreateSyntheticCombatScript()
    {
        const int headerLength = 20;
        var code = new byte[64];
        var instructions = new byte[]
        {
            0x0B, 0, 7, 0, 1, 0, 3,
            0x24,
            0x00,
        };
        Array.Copy(
            instructions,
            0,
            code,
            headerLength,
            instructions.Length);
        return new(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                code,
                headerLength));
    }

    private sealed class SyntheticCreatureCatalog :
        IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex) =>
            new(
                new(
                    new(1_000 + encounterIndex),
                    "Goblin",
                    Race.Monster,
                    CharacterClass.Fighter,
                    0,
                    0)
                {
                    CreatureId = creatureId,
                },
                new(),
                new())
            {
                Status = CreatureStatus.Okay,
                CurrentHitPoints = 6,
                MaximumHitPoints = 6,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                    ExperienceAward = 100,
                    RolledHitPoints = 6,
                },
            };
    }

    private static ExplorationMapState CreateMapState()
    {
        var walls = new byte[256];
        var events = new byte[256];
        var barriers = new byte[256];
        for (var index = 0; index < barriers.Length; index++)
        {
            barriers[index] = 1;
        }

        return new(
            new GeoMap(
                walls,
                walls,
                events,
                barriers),
            8,
            8,
            MapFacing.North);
    }

    private static Party CreateParty()
    {
        var character = new Character(
            new(
                new(1),
                "Demo explorer",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = CreatureStatus.Okay,
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
        };
        character.Abilities[Ability.Strength] =
            new(18, 18);
        character.Progression.ExceptionalStrength = 100;
        return new([character]);
    }
}
