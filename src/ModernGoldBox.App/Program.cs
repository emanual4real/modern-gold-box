using ModernGoldBox.App;

if (args.Length > 0 &&
    string.Equals(args[0], DeveloperCliRunner.Flag, StringComparison.OrdinalIgnoreCase))
{
    Environment.ExitCode = DeveloperCliRunner.Run(args[1..], Console.In, Console.Out);
    return;
}

// The interactive console game, camp, combat, and exploration shells were
// removed with ChampionsOfKrynn.Console; the game runs in
// ChampionsOfKrynn.MonoGame. This host now only runs the developer CLI.
Console.Error.WriteLine(DeveloperCliRunner.Usage);
Environment.ExitCode = 2;
