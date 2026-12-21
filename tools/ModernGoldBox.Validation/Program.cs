using System.Security.Cryptography;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Formats;
using ModernGoldBox.Engine;

if (args.Length is < 1 or > 3)
{
    Console.Error.WriteLine(
        "Usage: dotnet run --project tools/ModernGoldBox.Validation -- <game-data-directory> [script-id] [entry-point]");
    return 2;
}

var directory = Path.GetFullPath(args[0]);
if (!Directory.Exists(directory))
{
    Console.Error.WriteLine($"Validation directory not found: {directory}");
    return 2;
}

var daxCodec = new DaxArchiveCodec();
var eclCodec = new EclScriptCodec(KrynnEclOpcodes.Layout);
var geoCodec = new GeoMapCodec();
var characterCodec = new CharacterRecordCodec();
var characterMapper = new CharacterRecordMapper();
var itemCodec = new MonsterItemCollectionCodec();
var effectCodec = new EffectCollectionCodec();
var failures = 0;
var eclTotals = new EclValidationTotals();
var traceTotals = new EclTraceTotals();
var files = Directory.EnumerateFiles(directory)
    .Where(path =>
        Path.GetExtension(path).Equals(
            ".DAX",
            StringComparison.OrdinalIgnoreCase))
    .Where(path =>
    {
        var name = Path.GetFileName(path);
        return name.StartsWith("ECL", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("GEO", StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith("MON", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("DUNGCOM.DAX", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("RANDCOM.DAX", StringComparison.OrdinalIgnoreCase);
    })
    .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
    .ToArray();
var targetScript = args.Length > 1
    ? byte.Parse(
        args[1],
        System.Globalization.CultureInfo.InvariantCulture)
    : (byte?)null;
var targetEntry = args.Length > 2
    ? Enum.Parse<EclEntryPoint>(
        args[2],
        ignoreCase: true)
    : EclEntryPoint.SearchLocation;

foreach (var path in files)
{
    try
    {
        var bytes = await File.ReadAllBytesAsync(path);
        var archive = daxCodec.Read(bytes);
        var name = Path.GetFileName(path);
        var validEntries = 0;
        var invalidEntries = 0;
        var diagnostics = new List<string>();
        foreach (var entry in archive.Entries)
        {
            try
            {
                ValidateEntry(
                    name,
                    entry,
                    eclCodec,
                    geoCodec,
                    characterCodec,
                    characterMapper,
                    itemCodec,
                    effectCodec,
                    eclTotals,
                    traceTotals,
                    targetScript,
                    targetEntry);
                validEntries++;
            }
            catch (Exception exception) when (
                exception is InvalidDataException or EndOfStreamException or FormatException)
            {
                invalidEntries++;
                if (diagnostics.Count < 6)
                {
                    diagnostics.Add(
                        $"id={entry.Id},decoded={entry.DecodedSize}," +
                        $"{exception.GetType().Name}:{exception.Message}");
                    if (name.StartsWith("ECL", StringComparison.OrdinalIgnoreCase) &&
                        entry.Data.Length >= 22)
                    {
                        diagnostics[^1] += ":" +
                            $"headerKinds={string.Join(',', Enumerable.Range(0, 5).Select(index => entry.Data[3 + index * 4]))}";
                    }

                    if (name.Contains("ITM.", StringComparison.OrdinalIgnoreCase))
                    {
                        diagnostics[^1] += ":" +
                            $"nameLengths={string.Join(',', Enumerable.Range(0, entry.Data.Length / 63).Select(index => entry.Data[index * 63]))}";
                    }
                }
            }
        }

        if (invalidEntries > 0)
        {
            failures++;
        }

        Console.WriteLine(
            $"{name}: sha256={Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()} " +
            $"entries={archive.Entries.Count} valid={validEntries} invalid={invalidEntries}");
        if (diagnostics.Count > 0)
        {
            Console.WriteLine(
                $"  diagnostics={string.Join("; ", diagnostics)}");
        }
    }
    catch (Exception exception) when (
        exception is IOException or InvalidDataException or EndOfStreamException)
    {
        failures++;
        Console.WriteLine(
            $"{Path.GetFileName(path)}: archive-error={exception.GetType().Name}");
    }
}

Console.WriteLine(
    $"validated={files.Length} failed-archives={failures}");
eclTotals.WriteSummary();
traceTotals.WriteSummary();
return failures == 0 ? 0 : 1;

static void ValidateEntry(
    string fileName,
    DaxEntry entry,
    EclScriptCodec eclCodec,
    GeoMapCodec geoCodec,
    CharacterRecordCodec characterCodec,
    CharacterRecordMapper characterMapper,
    MonsterItemCollectionCodec itemCodec,
    EffectCollectionCodec effectCodec,
    EclValidationTotals eclTotals,
    EclTraceTotals traceTotals,
    byte? targetScript,
    EclEntryPoint targetEntry)
{
    if (fileName.StartsWith("ECL", StringComparison.OrdinalIgnoreCase))
    {
        var script = eclCodec.Read(entry.Data);
        eclTotals.AddScript(eclCodec, script);
        traceTotals.AddScript(fileName, entry.Id, script);
        if (entry.Id == targetScript)
        {
            TraceTarget(
                fileName,
                entry.Id,
                script,
                targetEntry);
        }

        return;
    }

    if (fileName.StartsWith("GEO", StringComparison.OrdinalIgnoreCase))
    {
        if (entry.Data.Length != DaxGeoMapCodec.DaxPayloadLength)
        {
            throw new InvalidDataException("Invalid GEO payload length.");
        }

        _ = geoCodec.Read(entry.Data.AsSpan(2));
        return;
    }

    if (fileName.Contains("CHA.", StringComparison.OrdinalIgnoreCase))
    {
        var record = characterCodec.Read(entry.Data);
        if (entry.Data.Length != CharacterRecordCodec.SerializedLength)
        {
            throw new InvalidDataException("Invalid monster character length.");
        }

        var character = characterMapper.ToDomain(record, new(entry.Id));
        if (fileName.StartsWith("MON2", StringComparison.OrdinalIgnoreCase) &&
            entry.Id is 60 or 61 or 62 or 10 or 4 or 31)
        {
            EclProductionRoster.Validate(
                entry.Id,
                character.CurrentHitPoints);
        }
        return;
    }

    if (fileName.Contains("ITM.", StringComparison.OrdinalIgnoreCase))
    {
        _ = itemCodec.Read(entry.Data);
        return;
    }

    if (fileName.Contains("SPC.", StringComparison.OrdinalIgnoreCase))
    {
        _ = effectCodec.Read(entry.Data);
        return;
    }

    if (fileName.Equals("DUNGCOM.DAX", StringComparison.OrdinalIgnoreCase) ||
        fileName.Equals("RANDCOM.DAX", StringComparison.OrdinalIgnoreCase))
    {
        _ = entry.Data;
    }
}

static void TraceTarget(
    string fileName,
    byte scriptId,
    EclScript script,
    EclEntryPoint entryPoint)
{
    Console.WriteLine(
        $"target-script={fileName}:{scriptId} entry={entryPoint} entries={string.Join(',', script.EntryPoints.Select(value => value.ToString("X4")))}");
    var session = new EclSession(script, entryPoint);
    var machine = new EclVirtualMachine(new TargetRandom());
    for (var step = 0; step < 512 && !session.State.Stopped; step++)
    {
        var result = machine.Execute(session);
        Console.WriteLine(
            $"  step={step + 1} addr={result.Instruction.Address:X4} op={result.Instruction.Opcode:X2}" +
            FormatResult(result));
        if (result.Event?.Kind is
            EclEventKind.InputNumber or
            EclEventKind.InputString or
            EclEventKind.VerticalMenu or
            EclEventKind.HorizontalMenu or
            EclEventKind.SelectCharacter or
            EclEventKind.Combat or
            EclEventKind.EncounterMenu or
            EclEventKind.Parlay or
            EclEventKind.ProgramMenu)
        {
            Console.WriteLine(
                $"  operator-input-required event={result.Event.Kind}");
            return;
        }
    }
}

static string FormatResult(EclExecutionResult result)
{
    var parts = new List<string>();
    if (result.WroteMemory)
    {
        parts.Add(
            $"write={result.WrittenAddress?.ToString("X4")}:{result.WrittenValue}");
    }

    if (result.Event is { } eclEvent)
    {
        parts.Add($"event={eclEvent.Kind}");
        if (eclEvent.Value is { } value)
        {
            parts.Add($"value={value}");
        }

        if (eclEvent.Values is { Count: > 0 } values)
        {
            parts.Add($"values={string.Join(',', values)}");
        }

        if (eclEvent.Text is { } text)
        {
            parts.Add($"textLength={text.Length}");
        }

        if (eclEvent.Options is { } options)
        {
            parts.Add($"options={options.Count}");
        }
    }

    return parts.Count == 0
        ? string.Empty
        : " " + string.Join(' ', parts);
}

static class EclProductionRoster
{
    private static readonly IReadOnlyDictionary<byte, byte> ExpectedHp =
        new Dictionary<byte, byte>
        {
            [60] = 75,
            [61] = 40,
            [62] = 48,
            [10] = 36,
            [4] = 18,
            [31] = 9,
        };

    public static void Validate(byte id, byte hitPoints)
    {
        if (ExpectedHp.TryGetValue(id, out var expected) &&
            hitPoints != expected)
        {
            throw new InvalidDataException(
                $"MON2 creature {id} HP {hitPoints} differs from production demo baseline {expected}.");
        }
    }
}

sealed class EclTraceTotals
{
    private readonly Dictionary<byte, int> reachedEvents = [];
    private readonly Dictionary<string, int> failures = [];
    private int traces;
    private int stopped;
    private int instructions;

    public void AddScript(string fileName, byte scriptId, EclScript script)
    {
        foreach (var entry in script.EntryPoints.Select((address, index) =>
            (address, index)).DistinctBy(value => value.address))
        {
            traces++;
            var session = new EclSession(script);
            session.State.SetInstructionPointer(entry.address);
            var machine = new EclVirtualMachine(new ZeroRandom());
            try
            {
                for (var step = 0; step < 256; step++)
                {
                    var result = machine.Execute(session);
                    instructions++;
                    if (result.Event is { } eclEvent)
                    {
                        reachedEvents[(byte)eclEvent.Kind] =
                            reachedEvents.GetValueOrDefault(
                                (byte)eclEvent.Kind) + 1;
                        break;
                    }

                    if (result.Stopped)
                    {
                        stopped++;
                        break;
                    }
                }
            }
            catch (Exception exception) when (
                exception is InvalidDataException or
                NotSupportedException or
                OverflowException or
                ArgumentOutOfRangeException or
                InvalidOperationException)
            {
                var key =
                    $"{exception.GetType().Name}:{exception.Message}";
                failures[key] = failures.GetValueOrDefault(key) + 1;
            }
        }
    }

    public void WriteSummary()
    {
        Console.WriteLine(
            $"ecl-trace: paths={traces} pure-instructions={instructions} " +
            $"stopped={stopped} callback-boundaries={reachedEvents.Values.Sum()} " +
            $"failures={failures.Values.Sum()}");
        if (reachedEvents.Count > 0)
        {
            Console.WriteLine(
                "  events=" +
                string.Join(',', reachedEvents
                    .OrderBy(pair => pair.Key)
                    .Select(pair =>
                        $"{(EclEventKind)pair.Key}:{pair.Value}")));
        }

        foreach (var failure in failures
            .OrderByDescending(pair => pair.Value)
            .Take(6))
        {
            Console.WriteLine(
                $"  failure-count={failure.Value} {failure.Key}");
        }
    }

    private sealed class ZeroRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}

sealed class TargetRandom : IRandom
{
    public int Next(int minimumInclusive, int maximumInclusive) =>
        minimumInclusive;
}

sealed class EclValidationTotals
{
    private readonly HashSet<byte> opcodes = [];

    public int Scripts { get; private set; }
    public int Instructions { get; private set; }
    public int RuntimeCountBranches { get; private set; }

    public void AddScript(
        EclScriptCodec codec,
        EclScript script)
    {
        Scripts++;
        var pending = new Queue<ushort>(
            script.EntryPoints.Distinct());
        var visited = new HashSet<ushort>();
        while (pending.TryDequeue(out var address))
        {
            if (!visited.Add(address))
            {
                continue;
            }

            EclInstruction instruction;
            try
            {
                instruction = codec.Decode(script, address, ResolveRuntimeCount);
            }
            catch (InvalidDataException exception) when (
                exception.Message.Contains("resolvable count") ||
                exception.Message.Contains("option count"))
            {
                RuntimeCountBranches++;
                continue;
            }

            if (!SupportedOpcodes.Contains(instruction.Opcode))
            {
                throw new InvalidDataException(
                    $"Unsupported reachable ECL opcode 0x{instruction.Opcode:X2} at 0x{address:X4}.");
            }

            Instructions++;
            opcodes.Add(instruction.Opcode);
            var next = checked((ushort)(address + instruction.Length));
            switch (instruction.Opcode)
            {
                case 0x00:
                case 0x13:
                case 0x20:
                    break;
                case 0x01:
                    pending.Enqueue(instruction.Operands[0].Value);
                    break;
                case 0x02:
                    pending.Enqueue(next);
                    pending.Enqueue(instruction.Operands[0].Value);
                    break;
                case 0x16:
                case 0x17:
                case 0x18:
                case 0x19:
                case 0x1A:
                case 0x1B:
                    pending.Enqueue(next);
                    try
                    {
                        var skipped = codec.Decode(
                            script,
                            next,
                            ResolveRuntimeCount);
                        pending.Enqueue(checked(
                            (ushort)(next + skipped.Length)));
                    }
                    catch (InvalidDataException)
                    {
                        RuntimeCountBranches++;
                    }

                    break;
                default:
                    pending.Enqueue(next);
                    break;
            }
        }
    }

    public void WriteSummary()
    {
        var opcodeList = string.Join(
            ',',
            opcodes.Order().Select(value => value.ToString("X2")));
        Console.WriteLine(
            $"ecl-structure: scripts={Scripts} reachable-instructions={Instructions} " +
            $"opcodes={opcodes.Count} runtime-count-branches={RuntimeCountBranches} " +
            $"opcode-list={opcodeList}");
    }

    private static ushort ResolveRuntimeCount(EclOperand operand) =>
        throw new InvalidDataException(
            $"ECL opcode requires a resolvable count operand at kind 0x{(byte)operand.Kind:X2}.");

    private static readonly HashSet<byte> SupportedOpcodes =
    [
        0x00, 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09,
        0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x0F, 0x10, 0x11, 0x12, 0x13,
        0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1A, 0x1B, 0x1C, 0x1D,
        0x1E, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28,
        0x29, 0x2A, 0x2B, 0x2C, 0x2D, 0x2E, 0x2F, 0x30, 0x31, 0x32,
        0x33, 0x34, 0x35, 0x36, 0x37, 0x38, 0x39, 0x3A, 0x3B, 0x3C,
        0x3D, 0x3E, 0x3F, 0x40, 0x41,
    ];
}
