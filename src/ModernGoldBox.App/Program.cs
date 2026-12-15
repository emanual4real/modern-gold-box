using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Console.Camp;
using ChampionsOfKrynn.Console.Combat;
using ChampionsOfKrynn.Console.MainMenu;
using ModernGoldBox.App;
using ModernGoldBox.Engine;

if (args.Length > 0 &&
    string.Equals(args[0], DeveloperCliRunner.Flag, StringComparison.OrdinalIgnoreCase))
{
    Environment.ExitCode = DeveloperCliRunner.Run(args[1..], Console.In, Console.Out);
    return;
}

if (args.Any(argument =>
        string.Equals(argument, "--combat-demo", StringComparison.OrdinalIgnoreCase)))
{
    CombatDemoRunner.Run();
    return;
}

if (args.Any(argument =>
        string.Equals(argument, "--exploration-demo", StringComparison.OrdinalIgnoreCase)))
{
    ExplorationDemoRunner.Run();
    return;
}

if (!args.Any(argument =>
        string.Equals(argument, "--camp-demo", StringComparison.OrdinalIgnoreCase)))
{
    var startupLoop = new GameLoopSession(GameLoopPhase.MainMenu);
    var startupSaveDirectory = Path.Combine(Environment.CurrentDirectory, "saves");
    var creationSaves = new CreatedCharacterSaveService(
        startupSaveDirectory);
    var partySaves = new PartySaveService(startupSaveDirectory);
    var partyReader = new PartySaveReader();
    var itemsArgument = Array.FindIndex(args, argument =>
        string.Equals(argument, "--items-file", StringComparison.OrdinalIgnoreCase));
    if (itemsArgument >= 0 && (itemsArgument + 1 >= args.Length || args[itemsArgument + 1].StartsWith("--")))
        throw new ArgumentException("--items-file requires a path to the user-supplied ITEMS file.");
    var itemsPath = itemsArgument < 0 ? null : args[itemsArgument + 1];
    var savedCharacters = new SavedCharacterAdditionService(
        new CharacterSaveReader(),
        new CharacterDerivedStatCalculator(),
        itemsPath is null ? null : () => ItemsCatalogLoader.Load(itemsPath));
    var trainingArgument = Array.FindIndex(args, argument =>
        string.Equals(argument, "--training-mask", StringComparison.OrdinalIgnoreCase));
    if (trainingArgument >= 0)
    {
        if (trainingArgument + 1 >= args.Length ||
            !ushort.TryParse(args[trainingArgument + 1], System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var trainingMask))
            throw new ArgumentException("--training-mask requires a value from 0 to 65535.");
        startupLoop.TrainingMask = trainingMask;
    }
    new ConsoleMainMenu(partySaves.Save,
        () => partyReader.DiscoverModern(startupSaveDirectory),
        slot => partyReader.ReadModern(startupSaveDirectory, slot),
        itemsPath is null ? null : () => ItemsCatalogLoader.Load(itemsPath)).Run(
        startupLoop, new Party(), new SystemRandom(), Console.In, Console.Out,
        creationSaves.Save,
        creationSaves.Delete,
        () => savedCharacters.DiscoverSavedCharacters(startupSaveDirectory),
        (party, stem) => savedCharacters.AddToParty(party, startupSaveDirectory, stem));
    return;
}

var presentation = new ConsoleCampPresentation(Console.In, Console.Out);
var saveDirectory = Path.Combine(Environment.CurrentDirectory, "saves");
var saveReader = new CharacterSaveReader();
var partySaveReader = new PartySaveReader();
CampSession session;
var selectedPartySlot = presentation.ReadPartyLoadSlot(partySaveReader.Discover(saveDirectory));
if (selectedPartySlot is not null)
{
    try
    {
        session = partySaveReader.Read(saveDirectory, selectedPartySlot.Value);
        presentation.WriteMessage($"Loaded party save {selectedPartySlot.Value}.");
    }
    catch (Exception exception) when (
        exception is IOException or InvalidDataException or EndOfStreamException)
    {
        presentation.WriteMessage($"Load failed: {exception.Message}");
        return;
    }
}
else
{
    Character character;
    var selectedSave = presentation.ReadLoadFileStem(saveReader.Discover(saveDirectory));
    ModernCharacterSaveState? modernSaveState = null;
    if (selectedSave is null)
    {
        character = new Character(
            new CharacterIdentity(new(1), "Demo character", Race.Human, CharacterClass.Fighter, 0, 0),
            new AbilityScores(),
            new SpellbookState());
    }
    else
    {
        try
        {
            character = saveReader.Read(
                saveDirectory,
                selectedSave,
                new(1),
                index => new(1 + index));
            modernSaveState = saveReader.ReadModernState(saveDirectory, selectedSave);
            presentation.WriteMessage($"Loaded {character.Identity.Name} from {selectedSave}.");
        }
        catch (Exception exception) when (
            exception is IOException or InvalidDataException or EndOfStreamException)
        {
            presentation.WriteMessage($"Load failed: {exception.Message}");
            return;
        }
    }

    session = new CampSession(new Party([character]));
    if (modernSaveState is not null)
    {
        session.RestoreModernState(
            modernSaveState.Clock,
            modernSaveState.NaturalHealingElapsedMinutes,
            modernSaveState.SaveCountSinceChallenge,
            modernSaveState.SpellPreparationElapsedMinutes);
    }
}

var copyProtectionRandom = new SystemRandom();
var copyProtection = new RuleBookCheck(
    copyProtectionRandom,
    presentation.ReadCopyProtectionAnswer);
var commands = new CampCommandService(copyProtection);
var gameLoop = new GameLoopSession();
var rest = new ConsoleCampRestService(Console.In, Console.Out);
var spellDefinitions = KnownSpellDefinitions.All.ToDictionary(definition => definition.Id);
var restCommand = new CampRestCommand(new CampSpellPreparation(KnownSpellDefinitions.All), rest);
var memorizeCommand = new CampMemorizeCommand(KnownSpellDefinitions.All);
var scribeCommand = new CampScribeCommand(KnownSpellDefinitions.All);
var fixCommand = new CampFixCommand(new SystemRandom(), rest);
var castCommand = new CampCastCommand(new SystemRandom());
var noncombatTargets = new NoncombatSpellTargetService();
var partySaveWriter = new PartySaveWriter(
[
    Path.Combine(Environment.CurrentDirectory, "origin source"),
    Path.Combine(Environment.CurrentDirectory, "original content"),
]);

session.Enter();
Console.WriteLine("The party makes camp...");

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
    if (result.Request?.Command is CampCommand.Exit)
    {
        gameLoop.Quit();
    }
    if (result.Request?.Command is CampCommand.View && session.Party.Current is not null)
    {
        presentation.WriteCharacter(session.Party.Current);
    }
    else if (result.Request?.Command is CampCommand.Cast && session.Party.Current is not null)
    {
        var selection = presentation.ReadCastSelection(
            session.Party.Current,
            spellDefinitions);
        if (selection is not null)
        {
            var targetSelection = presentation.ReadCastTargets(
                session.Party,
                spellDefinitions[selection.Spell],
                noncombatTargets);
            if (targetSelection.CastAllowed)
            {
                presentation.WriteCastResult(
                    castCommand.Execute(
                        session.Party.Current,
                        targetSelection.Targets,
                        selection.Spell,
                        selection.Source));
            }
        }

    }
    else if (result.Request?.Command is CampCommand.Rest)
    {
        var restResult = restCommand.Execute(session.Party);
        var timeAdvance = session.AdvanceRestTime(restResult.ElapsedMinutes);
        presentation.WriteRestResult(restResult);
        presentation.WriteExpiredEffects(timeAdvance.ExpiredEffects);
        presentation.WriteSpellCompletions(restResult.Completions, session.Party);
        presentation.WriteNaturalHealing(timeAdvance.NaturalHealing, session.Party);
    }
    else if (result.Request?.Command is CampCommand.Memorize && session.Party.Current is not null)
    {
        var policy = SpellActivityPolicy.Check(session.Party.Current, SpellActivity.Memorize);
        if (!policy.Allowed)
        {
            presentation.WriteMessage($"Cannot memorize: {policy.FailureReason}.");
            continue;
        }

        var spell = presentation.ReadMemorizeSpell(session.Party.Current, spellDefinitions);
        if (spell is not null)
        {
            var memorizeResult = memorizeCommand.Execute(session.Party.Current, spell.Value);
            presentation.WriteSpellActivityResult(
                "memorization",
                memorizeResult.Succeeded,
                memorizeResult.FailureReason);
        }
    }

    else if (result.Request?.Command is CampCommand.Scribe && session.Party.Current is not null)
    {
        var policy = SpellActivityPolicy.Check(session.Party.Current, SpellActivity.Scribe);
        if (!policy.Allowed)
        {
            presentation.WriteMessage($"Cannot scribe: {policy.FailureReason}.");
            continue;
        }

        var selection = presentation.ReadScribeSelection(
            session.Party.Current,
            spellDefinitions);
        if (selection is not null)
        {
            var scribeResult = scribeCommand.Execute(
                session.Party.Current,
                selection.Spell,
                selection.SourceItem,
                selection.SourceSlot);
            presentation.WriteSpellActivityResult(
                "scribing",
                scribeResult.Succeeded,
                scribeResult.FailureReason);
        }
    }

    else if (result.Request?.Command is CampCommand.Fix)
    {
        var fixResult = fixCommand.Execute(session.Party);
        var timeAdvance = session.AdvanceRestTime(fixResult.ElapsedMinutes);
        presentation.WriteFixResult(fixResult);
        presentation.WriteExpiredEffects(timeAdvance.ExpiredEffects);
        presentation.WriteNaturalHealing(timeAdvance.NaturalHealing, session.Party);
    }
    else if (result.Request?.Command is CampCommand.Alter)
    {
        presentation.EditAlterMenu(session, commands);
    }
    else if (result.Request?.Command is CampCommand.Save && session.Party.Current is not null)
    {
        var slot = presentation.ReadPartySaveSlot();
        if (slot is not null)
        {
            try
            {
                var files = partySaveWriter.Write(
                    session,
                    saveDirectory,
                    slot.Value);
                presentation.WriteMessage(
                    $"Saved party to {Path.GetFileName(files.Manifest)}.");
            }
            catch (IOException exception)
            {
                presentation.WriteMessage($"Save failed: {exception.Message}");
            }
        }
    }
}
