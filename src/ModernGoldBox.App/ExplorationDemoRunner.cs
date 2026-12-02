using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Camp;
using ModernGoldBox.Engine;

namespace ModernGoldBox.App;

public static class ExplorationDemoRunner
{
    public static void Run()
    {
        var random = new SystemRandom();
        var mapState = CreateMapState();
        var doorService = new ExplorationDoorCommandService(
            new PickLockCommand(random),
            new BashDoorCommand(random),
            new KnockCommand(),
            mapState);
        var movementService = new ExplorationMoveCommandService(
            mapState,
            new GameClock(),
            overland: new OverlandMovementState(10, 7));
        var coordinator = new ExplorationLoopCoordinator(
            doorService,
            movementService,
            new EclScriptCoordinator(
                new EclVirtualMachine(random),
                new GameClock()));
        var gameLoop = new GameLoopSession();
        gameLoop.EnterExploration();
        movementService.Enter3DMovementMode();
        var party = CreateParty();

        Console.WriteLine("Synthetic exploration demo");
        Console.WriteLine(
            "Commands: [W] forward, [A] left, [D] right, [X] turn around, [C] camp, [Q] quit");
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
                        RunCampMenu(party);
                        gameLoop.EnterExploration();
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

    private static void RunCampMenu(Party party)
        {
            var presentation = new ConsoleCampPresentation(
                Console.In,
                Console.Out);
            var session = new CampSession(party);
            var commands = new CampCommandService();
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
                    var spell = presentation.ReadCastSpell(
                        party.Current,
                        spellDefinitions);
                    if (spell is not null)
                    {
                        var target = presentation.ReadCastTarget(party);
                        if (target is not null)
                        {
                            presentation.WriteCastResult(
                                castCommand.Execute(
                                    party.Current,
                                    target,
                                    spell.Value));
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
                    var spell = presentation.ReadScribeSpell(
                        party.Current,
                        spellDefinitions);
                    if (spell is not null)
                    {
                        var activity = scribeCommand.Execute(
                            party.Current,
                            spell.Value);
                        presentation.WriteSpellActivityResult(
                            "scribing",
                            activity.Succeeded,
                            activity.FailureReason);
                    }
                }
                else if (result.Request?.Command is CampCommand.Rest)
                {
                    var rest = restCommand.Execute(party);
                    var time = session.AdvanceTime(rest.ElapsedMinutes);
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
                    var time = session.AdvanceTime(fix.ElapsedMinutes);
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
                    Console.WriteLine(
                        "Save is unavailable in the synthetic exploration demo.");
                }
            }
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
