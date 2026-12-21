// Optional check that needs locally owned game data, read only. It starts the
// real exploration session at every reachable instruction of every script, so
// both sides of each branch run, and reports what fails or does not fit the
// screen. It does not check what is drawn.
using System.Runtime.ExceptionServices;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Engine;
using ModernGoldBox.Formats;

if (args.Length != 1 || !Directory.Exists(args[0]))
{
    Console.Error.WriteLine(
        "Usage: dotnet run --project tools/ModernGoldBox.EclSweep -- <game-data-directory>");
    return 2;
}

var directory = args[0];
byte[] Read(string name) => File.ReadAllBytes(Path.Combine(directory, name));
var dax = new DaxArchiveCodec();
var codec = new EclScriptCodec(KrynnEclOpcodes.Layout);
// Starting mid-script skips the setup before it, so a finding reached from a
// script's own entry point is far more likely to happen in play.
var findings = new SortedDictionary<string, (int Count, string Example, bool FromEntry)>();
var fromEntry = false;
var thrown = new List<Exception>();
AppDomain.CurrentDomain.FirstChanceException += (_, e) => thrown.Add(e.Exception);

void Report(string finding, string where)
{
    var (count, example, entry) = findings.GetValueOrDefault(finding);
    findings[finding] = (
        count + 1,
        count == 0 || (fromEntry && !entry) ? where : example,
        entry || fromEntry);
}

var runs = 0;
var cache = new Dictionary<string, byte[]>();
byte[] Cached(string path) =>
    cache.TryGetValue(path, out var bytes) ? bytes : cache[path] = File.ReadAllBytes(path);
for (var disk = 1; disk <= 3; disk++)
{
    var geo = Read($"GEO{disk}.DAX");
    var ecl = Read($"ECL{disk}.DAX");
    // A run that starts mid-script can skip the write that picks the disk, so
    // fall back to the other disks.
    T Any<T>(string prefix, Func<byte[], T> load)
    {
        KeyNotFoundException? missing = null;
        foreach (var other in new[] { disk, 1, 2, 3 })
        {
            var path = Path.Combine(directory, $"{prefix}{other}.DAX");
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                return load(Cached(path));
            }
            catch (KeyNotFoundException exception)
            {
                missing = exception;
            }
        }

        throw new KeyNotFoundException($"{prefix} has no such entry: {missing?.Message}");
    }
    var maps = new DaxGeoMapCodec();
    var scripts = new DaxEclScriptCodec(KrynnEclOpcodes.Layout);
    var animations = new DaxPictureAnimationCodec();
    var stills = new DaxPictureCodec();

    foreach (var entry in dax.Read(ecl).Entries)
    {
        var script = codec.Read(entry.Data);
        GeoMap map;
        try
        {
            map = maps.Read(geo, entry.Id);
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidDataException)
        {
            map = new GeoMap(new byte[256], new byte[256], new byte[256], new byte[256]);
        }
        foreach (var address in Reachable(script))
        {
            fromEntry = script.EntryPoints.Contains(address);
            // The answer picked at every menu of one run.
            for (var answer = 0; answer < 4; answer++)
            {
                runs++;
                var where = $"ECL{disk} script {entry.Id} from 0x{address:X4}, answer {answer}";
                if (!Run(where, answer, new EclScript(Enumerable.Repeat(address, 5).ToArray(), script.Code, script.HeaderLength)))
                {
                    break;
                }
            }
        }

        // False when no menu appeared, so other answers change nothing.
        bool Run(string where, int answer, EclScript scene)
        {
            thrown.Clear();
            var asked = false;
            try
            {
                var session = new ExplorationSession(
                    new Party([Member(1), Member(2)]), new GameClock(), map, 7, 7,
                    MapFacing.North, new SystemRandom(), scene,
                    id => Any("GEO", archive => maps.Read(archive, id)),
                    id => id >= 112
                        ? Any("BIGPIC", archive => stills.Read(archive, id))
                        : Any("PIC", archive => animations.Read(archive, id)),
                    id => Any("ECL", archive => scripts.Read(archive, id)),
                    id => Any("WALLDEF", archive => new DaxWallSetCodec().Read(archive, id)),
                    id => Any("8X8D", archive => stills.Read(archive, id)),
                    new AnyDisk(disk, other => new DaxEclCreatureCatalog(
                        Cached(Path.Combine(directory, $"MON{other}CHA.DAX")),
                        Cached(Path.Combine(directory, $"MON{other}SPC.DAX")),
                        Cached(Path.Combine(directory, $"MON{other}ITM.DAX")))),
                    fixedTreasureLoader: id => Any("ITEM", archive => new DaxItemBlockCodec().Read(archive, id, 1_000_000)),
                    spriteLoader: id => Any("SPRIT", archive => new DaxSpriteAnimationCodec().Read(archive, id)),
                    headLoader: id => Any("HEAD", archive => stills.Read(archive, id)),
                    bodyLoader: id => Any("BODY", archive => stills.Read(archive, id)));
                session.InitializeScene();
                for (var step = 0; step < 40 && !session.PartyDefeated; step++)
                {
                    while (session.HasTimeMessage)
                    {
                        session.AdvanceTimeMessage();
                    }

                    if (session.InteractionKind is not { } kind)
                    {
                        break;
                    }

                    CheckFit(session, kind, where);
                    bool advanced;
                    if (kind == EclEventKind.Combat)
                    {
                        advanced = session.SubmitCombat(CombatOutcome.PlayerVictory, 0, 1, false);
                    }
                    else if (kind is EclEventKind.Print or EclEventKind.Delay
                             or EclEventKind.AdvancePictureFrame or EclEventKind.Damage)
                    {
                        advanced = session.SubmitAutomaticInteraction();
                    }
                    else
                    {
                        if (session.EncounterWindowPending)
                        {
                            session.ShowEncounterWindow();
                        }

                        if (session.InteractionOptions.Count > 0)
                        {
                            asked = true;
                            session.MoveInteractionSelection(answer % session.InteractionOptions.Count);
                        }
                        else if (kind == EclEventKind.InputNumber)
                        {
                            session.TypeInteraction('1');
                        }

                        advanced = session.SubmitInteraction();
                    }

                    if (!advanced && session.InteractionKind == kind)
                    {
                        Report($"stuck on {kind}: {session.Status}", where);
                        break;
                    }
                }
            }
            catch (Exception exception)
            {
                var frames = exception.StackTrace?.Split('\n').Take(3).Select(line => line.Trim());
                Report($"crash {exception.GetType().Name}: {exception.Message} | {string.Join(" | ", frames ?? [])}", where);
                return asked;
            }

            // The session turns script failures into a status line.
            foreach (var exception in thrown.Where(e => e is not EclInteractionRequiredException &&
                         // A miss on one disk that the fallback then handles.
                         !(e is KeyNotFoundException && e.Message.StartsWith("DAX entry", StringComparison.Ordinal))).Distinct())
            {
                Report($"{exception.GetType().Name}: {exception.Message}", where);
            }

            return asked;
        }
    }
}

Console.WriteLine($"runs={runs} findings={findings.Count}");
foreach (var group in findings.GroupBy(f => f.Value.FromEntry).OrderByDescending(g => g.Key))
{
    Console.WriteLine(group.Key
        ? "\nReached from a script entry point:"
        : "\nOnly reached by starting mid-script (check before believing):");
    foreach (var (finding, (count, example, _)) in group)
    {
        Console.WriteLine($"{count,6}x {finding}\n        first: {example}");
    }
}

return findings.Count == 0 ? 0 : 1;

void CheckFit(ExplorationSession session, EclEventKind kind, string where)
{
    if (session.HorizontalMenu is { } menu && menu.Query.Length + menu.Text.Length > 40)
    {
        Report($"menu wider than the screen: {menu.Query}{menu.Text}", where);
    }

    if (kind == EclEventKind.VerticalMenu)
    {
        foreach (var option in session.InteractionOptions.Where(o => o.Length > 38))
        {
            Report($"list choice wider than the window: {option}", where);
        }
    }
}

static Character Member(int id)
{
    var member = new Character(
        new(new(id), $"Sweep{id}", Race.Human, CharacterClass.Thief, 0, 0), new(), new());
    member.Progression.SetClassLevel(6, 5);
    return member;
}

// Every instruction some path from an entry point can reach, following both
// sides of each IF and every ON GOTO/GOSUB target.
IEnumerable<ushort> Reachable(EclScript script)
{
    var seen = new SortedSet<ushort>();
    var pending = new Stack<ushort>(script.EntryPoints);
    while (pending.TryPop(out var address))
    {
        var offset = address - EclScriptCodec.ZoneBase;
        if (offset < 0 || offset >= script.Code.Length || !seen.Add(address))
        {
            continue;
        }

        EclInstruction instruction;
        try
        {
            instruction = codec.Decode(script, address, _ => 1);
        }
        catch (Exception exception) when (exception is InvalidDataException or EndOfStreamException)
        {
            seen.Remove(address);
            continue;
        }

        var next = (ushort)(address + instruction.Length);
        switch (instruction.Opcode)
        {
            case 0x00 or 0x13 or 0x20:
                break;
            case 0x01:
                pending.Push(instruction.Operands[0].Value);
                break;
            case 0x02:
                pending.Push(instruction.Operands[0].Value);
                pending.Push(next);
                break;
            case 0x25 or 0x26:
                foreach (var target in instruction.Operands.Skip(2))
                {
                    pending.Push(target.Value);
                }

                pending.Push(next);
                break;
            case >= 0x16 and <= 0x1B:
                pending.Push(next);
                // Past the command a false IF skips.
                if (next - EclScriptCodec.ZoneBase < script.Code.Length)
                {
                    try
                    {
                        pending.Push((ushort)(next + codec.Decode(script, next, _ => 1).Length));
                    }
                    catch (Exception exception) when (exception is InvalidDataException or EndOfStreamException)
                    {
                    }
                }

                break;
            default:
                pending.Push(next);
                break;
        }
    }

    return seen;
}

sealed class AnyDisk(int first, Func<int, IEclCreatureCatalog> open) : IEclCreatureCatalog
{
    public Character Create(byte creatureId, int encounterIndex)
    {
        foreach (var disk in new[] { first, 1, 2, 3 }.Distinct())
        {
            try
            {
                return open(disk).Create(creatureId, encounterIndex);
            }
            catch (KeyNotFoundException)
            {
            }
        }

        throw new KeyNotFoundException($"MON has no creature {creatureId}.");
    }
}
