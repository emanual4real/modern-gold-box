using DeathKnightsOfKrynn.Formats.Scripting;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Engine;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>Starts Death Knights of Krynn from its content directory.</summary>
public static class DeathKnightsOfKrynnApp
{
    private const long MaximumArchiveBytes = 4 * 1024 * 1024;
    private const int MaximumScriptLength = 0x1E00;

    // Unimplemented: the disk the party is on. The new game starts on disk 1
    // (eclvm.pas new game script 16), and nothing moves it yet.
    private const int Disk = 1;

    public static void Run(string contentDirectory)
    {
        var host = new DkkGame(contentDirectory, Start(contentDirectory));
        host.Run();
    }

    /// <summary>Plays the new game script and builds the view it ends in.</summary>
    public static DkkSession Start(string contentDirectory)
    {
        var archives = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        byte[] Read(string name)
        {
            if (!archives.TryGetValue(name, out var bytes))
            {
                var path = Path.Combine(contentDirectory, name);
                if (new FileInfo(path).Length > MaximumArchiveBytes)
                {
                    throw new InvalidDataException($"{name} is too large.");
                }
                bytes = File.ReadAllBytes(path);
                archives.Add(name, bytes);
            }
            return bytes;
        }

        var graphics = new DkkGraphics(Read);
        graphics.LoadStartupPictures();
        var dax = new DaxArchiveCodec();
        var machine = new ScriptMachine(
            id => dax.ReadEntry(Read($"ECL{Disk}.DAX"), id, MaximumScriptLength).Data,
            LoadMap,
            new SystemRandom());

        GeoMap LoadMap(byte id)
        {
            for (var disk = 1; disk <= 3; disk++)
            {
                try
                {
                    return new DaxGeoMapCodec().Read(Read($"GEO{disk}.DAX"), id);
                }
                catch (KeyNotFoundException)
                {
                }
            }
            throw new InvalidDataException($"No GEO archive has map {id}.");
        }

        // Unimplemented: the story's text, pictures, questions and the fight
        // (eclvm.pas EclPrint, EclPicture, EclMenu, EclCombat); the new game's
        // rest question is answered no, the first choice is taken.
        foreach (var item in machine.StartNewGame())
        {
            switch (item)
            {
                case YesNoEvent question:
                    question.Yes = false;
                    break;
                case WallSetsEvent wallSets:
                    graphics.Apply(wallSets);
                    break;
            }
        }
        return new DkkSession(graphics, machine);
    }
}
