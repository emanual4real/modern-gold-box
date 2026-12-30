// Reads every Pool of Radiance archive with the codecs the repository has and disassembles every script.
// Read-only. Usage: dotnet run --project tools/PoolOfRadiance.DataProbe -- "original content/POOLRAD/GAME/POOLRAD" [--commands]
using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Formats;
using PoolOfRadiance.Formats.Items;
using PoolOfRadiance.Formats.Scripting;

var root = args.Length > 0 ? args[0] : "original content/POOLRAD/GAME/POOLRAD";
var dax = new DaxArchiveCodec();
var results = new SortedDictionary<(string Family, string Codec), (int Read, List<string> Failed)>();

void Try(string family, string codec, string block, Action read)
{
    if (!results.TryGetValue((family, codec), out var result))
    {
        result = (0, []);
    }
    try
    {
        read();
        result.Read++;
    }
    catch (Exception error)
    {
        result.Failed.Add($"{block}: {error.GetType().Name}: {error.Message}");
    }
    results[(family, codec)] = result;
}

var files = Directory.GetFiles(root, "*.DAX").Order(StringComparer.Ordinal).ToArray();
var blocks = 0;
foreach (var path in files)
{
    var name = Path.GetFileNameWithoutExtension(path);
    var family = name.StartsWith("MON", StringComparison.Ordinal) ? "MON*" + name[^3..] : name.TrimEnd("12345678".ToCharArray());
    var bytes = File.ReadAllBytes(path);
    DaxArchive archive = new([]);
    Try(family, "DaxArchiveCodec", name, () => archive = dax.Read(bytes));
    foreach (var entry in archive.Entries)
    {
        blocks++;
        var block = $"{name} block {entry.Id}";
        var id = entry.Id;
        switch (family)
        {
            case "GEO":
                Try(family, "DaxGeoMapCodec", block, () => new DaxGeoMapCodec().Read(bytes, id));
                break;
            case "ECL":
                Try(family, "DaxEclScriptCodec", block, () => PoolOfRadianceEcl.DaxCodec().Read(bytes, id));
                break;
            case "WALLDEF":
                Try(family, "DaxWallSetCodec (CoK)", block, () => new DaxWallSetCodec().Read(bytes, id));
                Try(family, "WallDefCodec", block, () => new WallDefCodec().Read(bytes, id));
                break;
            case "ITEM":
                Try(family, "PoolItemBlock", block, () => PoolItemBlock.Read(entry.Data,
                    new BaseItemFileReader().Read(File.ReadAllBytes(Path.Combine(root, "ITEMS")))));
                break;
            case "MON*CHA":
                Try(family, "PoolMonsterRecord", block, () =>
                {
                    byte[] Other(string kind)
                    {
                        var file = Path.Combine(root, $"{name[..^3]}{kind}.DAX");
                        return File.Exists(file) && dax.TryGetEntry(dax.Read(File.ReadAllBytes(file)), id) is { } found
                            ? found.Data.ToArray()
                            : [];
                    }
                    PoolOfRadiance.Formats.Characters.PoolMonsterRecord.Read(entry.Data.ToArray(), Other("ITM"),
                        Other("SPC"), new BaseItemFileReader().Read(File.ReadAllBytes(Path.Combine(root, "ITEMS"))));
                });
                break;
            case "MON*ITM" or "MON*SPC":
                Try(family, "none (container only)", block, () => { });
                break;
            default:
                if (family == "8X8D" && id == GameFontCodec.EntryId)
                {
                    Try(family, "GameFontCodec (font block 201)", block, () => new GameFontCodec().Read(bytes));
                    break;
                }
                Try(family, "DaxPictureCodec", block, () => new DaxPictureCodec().Read(bytes, id));
                Try(family, "DaxPictureAnimationCodec (CoK)", block, () => new DaxPictureAnimationCodec().Read(bytes, id));
                Try(family, "DaxSpriteAnimationCodec (CoK)", block, () => new DaxSpriteAnimationCodec().Read(bytes, id));
                Try(family, "PicAnimationCodec", block, () => PicAnimationCodec.Read(entry.Data));
                Try(family, "SpriteAnimationCodec", block, () => SpriteAnimationCodec.Read(entry.Data));
                Try(family, "SymbolSetCodec", block, () => new SymbolSetCodec().Read(bytes, id));
                break;
        }
    }
}

Try("ITEMS", "BaseItemFileReader", "ITEMS", () => new BaseItemFileReader().Read(File.ReadAllBytes(Path.Combine(root, "ITEMS"))));

Console.WriteLine($"{files.Length} DAX files, {blocks} blocks\n");
foreach (var ((family, codec), (read, failed)) in results)
{
    Console.WriteLine($"{family,-9} {codec,-34} read {read,4}  failed {failed.Count,4}");
    foreach (var failure in failed.Take(2))
    {
        Console.WriteLine($"            {failure}");
    }
}

// Follow every path from the five entry points of each script.
var scripts = 0;
var commands = 0;
var clean = 0;
long codeBytes = 0, covered = 0;
var problems = new List<string>();
var scriptCodec = new EclScriptCodec(PoolOfRadianceEcl.Layout, PoolOfRadianceEcl.CodeBase);
foreach (var path in files.Where(file => Path.GetFileName(file).StartsWith("ECL", StringComparison.Ordinal)))
{
    foreach (var entry in dax.Read(File.ReadAllBytes(path)).Entries)
    {
        scripts++;
        var label = $"{Path.GetFileNameWithoutExtension(path)} block {entry.Id}";
        var before = problems.Count;
        try
        {
            var script = scriptCodec.Read(entry.Data);
            var seen = new Dictionary<ushort, int>();
            var pending = new Stack<ushort>(script.EntryPoints);
            var parents = new Dictionary<ushort, ushort>();
            while (pending.TryPop(out var address))
            {
                if (seen.ContainsKey(address))
                {
                    continue;
                }
                try
                {
                    var command = scriptCodec.Decode(script, address);
                    seen[address] = command.Length;
                    if (command.Opcode is > 61 or 31)
                    {
                        problems.Add($"{label} ${address:X4}: command {command.Opcode} has no handler");
                        continue;
                    }
                    var next = (ushort)(address + command.Length);
                    var mark = pending.Count;
                    switch (command.Opcode)
                    {
                        case 0 or 19 or 32:
                            break;
                        case 1:
                            pending.Push(command.Operands[0].Value);
                            break;
                        case 2:
                            pending.Push(command.Operands[0].Value);
                            pending.Push(next);
                            break;
                        case >= 22 and <= 27:
                            pending.Push(next);
                            pending.Push((ushort)(next + scriptCodec.Decode(script, next).Length));
                            break;
                        case 37 or 38:
                            foreach (var target in command.Operands.Skip(2))
                            {
                                pending.Push(target.Value);
                            }
                            pending.Push(next);
                            break;
                        default:
                            pending.Push(next);
                            break;
                    }
                    foreach (var target in pending.Take(pending.Count - mark))
                    {
                        parents.TryAdd(target, address);
                    }
                }
                catch (Exception error)
                {
                    var trail = new List<string>();
                    for (var step = address; trail.Count < 6 && parents.TryGetValue(step, out var parent); step = parent)
                    {
                        var from = scriptCodec.Decode(script, parent);
                        trail.Add($"${parent:X4} op{from.Opcode}({string.Join(',', from.Operands.Select(o => $"{(byte)o.Kind}:{o.Value:X}"))})");
                    }
                    problems.Add($"{label} ${address:X4}: {error.Message}  <- {string.Join(" <- ", trail)}");
                }
            }
            commands += seen.Count;
            if (args.Contains("--commands"))
            {
                foreach (var (address, length) in seen.OrderBy(pair => pair.Key))
                {
                    Console.WriteLine($"@ {Path.GetFileNameWithoutExtension(path)} {entry.Id} {address:X4} {length}");
                }
            }
            codeBytes += script.Code.Length - 20;
            covered += seen.SelectMany(pair => Enumerable.Range(pair.Key, pair.Value)).Distinct().Count();
        }
        catch (Exception error)
        {
            problems.Add($"{label}: {error.Message}");
        }
        if (problems.Count == before)
        {
            clean++;
        }
    }
}

Console.WriteLine($"\nScripts: {clean} of {scripts} disassemble without a problem; {commands} commands reached; " +
    $"{covered} of {codeBytes} code bytes ({100.0 * covered / codeBytes:F1}%).");
foreach (var problem in problems)
{
    Console.WriteLine("  " + problem);
}
