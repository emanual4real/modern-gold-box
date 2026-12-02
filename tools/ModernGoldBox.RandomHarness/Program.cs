using System.Globalization;
using ModernGoldBox.Engine;

if (args.Length != 3 ||
    !TryParseSeed(args[0], out var seed) ||
    !int.TryParse(
        args[1],
        NumberStyles.None,
        CultureInfo.InvariantCulture,
        out var count) ||
    count < 0 ||
    !int.TryParse(
        args[2],
        NumberStyles.None,
        CultureInfo.InvariantCulture,
        out var range) ||
    range <= 0)
{
    Console.Error.WriteLine(
        "Usage: ModernGoldBox.RandomHarness <seed> <count> <range>");
    Console.Error.WriteLine(
        "seed accepts 0..4294967295 or a signed Int32 representation.");
    return 2;
}

var random = new TurboPascalRandom(seed);
for (var index = 0; index < count; index++)
{
    Console.WriteLine(
        random.NextPascal(range).ToString(
            CultureInfo.InvariantCulture));
}

return 0;

static bool TryParseSeed(string value, out uint seed)
{
    if (long.TryParse(
        value,
        NumberStyles.AllowLeadingSign,
        CultureInfo.InvariantCulture,
        out var signed))
    {
        if (signed is >= int.MinValue and <= uint.MaxValue)
        {
            seed = unchecked((uint)signed);
            return true;
        }
    }

    seed = 0;
    return false;
}
