using DeathKnightsOfKrynn.Formats.Characters;
using DeathKnightsOfKrynn.Formats.Import;
using DeathKnightsOfKrynn.Formats.Items;
using DeathKnightsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Formats.Scripting;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>What the player asked for on the command line.</summary>
/// <param name="PartyPath">A party, character file or folder to import (Champions of Krynn's JSON works).</param>
/// <param name="ForeignImporters">Readers for other games' party and character files, supplied by the host (Champions of Krynn's JSON); none reads only this game's own.</param>
/// <param name="LoadPath">A saved game to continue.</param>
/// <param name="SaveDirectory">Where F5 writes saves.</param>
/// <param name="SkipIntro">A testing aid, not source behavior: start in the game without the title pictures and credits (--skip-intro).</param>
/// <param name="SkipCopyProtection">A user override, not source behavior: the startup journal question (copyprot.pas) is never asked. Set by developer.skipCopyProtection in appsettings.json or --skip-copy-protection.</param>
/// <param name="SkipSaveRuleBookCheck">A testing aid, not source behavior, as in Champions of Krynn: camp saves never ask the every-tenth-save rule book question. The host sets it only in developer mode.</param>
public sealed record DkkOptions(
    string? PartyPath,
    string? LoadPath,
    string SaveDirectory,
    bool SkipSaveRuleBookCheck = false,
    ModernGoldBox.Emulation.Audio.Effects.SoundMode Sound = ModernGoldBox.Emulation.Audio.Effects.SoundMode.PcSpeaker,
    DeathKnightsOfKrynn.Audio.DeathKnightsMusicCard? Music = null,
    bool SkipIntro = false,
    bool SkipCopyProtection = false,
    bool DeveloperUnlocked = false,
    IReadOnlyList<DeathKnightsOfKrynn.Formats.Import.IForeignPartyImporter>? ForeignImporters = null);

/// <summary>Starts Death Knights of Krynn from its content directory.</summary>
public static class DeathKnightsOfKrynnApp
{
    public const string QuickSaveName = DeathKnightsOfKrynn.Formats.Saves.DkkSaveSlots.QuickName;

    private const long MaximumArchiveBytes = 4 * 1024 * 1024;
    private const int MaximumScriptLength = 0x1E00;

    // Unimplemented: the disk the party is on. The new game starts on disk 1
    // (eclvm.pas new game script 16), and nothing moves it yet.
    private const int NewGameDisk = 1;

    public static void Run(string contentDirectory, DkkOptions options)
    {
        var magic = new QuickFightMagic();
        var host = new DkkGame(contentDirectory, options, Start(contentDirectory, options, magic), magic);
        host.Run();
    }

    /// <summary>
    /// Continues a saved game when asked to, or readies the new game script,
    /// which the window plays.
    /// </summary>
    /// <param name="quickFightMagic">The setting every session of this run shares (CS-6).</param>
    /// <param name="demo">The attract demo (fixmain.pas:69-72): a session of its own, with no party, that plays disk 5's script 2 at text delay 9.</param>
    public static DkkSession Start(string contentDirectory, DkkOptions options, QuickFightMagic quickFightMagic, bool demo = false)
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
        var saved = options.LoadPath is { } loadPath
            ? new DkkGameSaveCodec().Read(File.ReadAllBytes(loadPath))
            : null;
        var disk = saved?.Disk ?? NewGameDisk;
        graphics.Disk = disk;
        var dax = new DaxArchiveCodec();
        var currentDisk = disk;
        var machine = new ScriptMachine(
            id => dax.ReadEntry(Read($"ECL{currentDisk}.DAX"), id, MaximumScriptLength).Data,
            id => LoadMap(Read, id),
            new SystemRandom())
        {
            QuickFightMagic = quickFightMagic,
        };
        machine.SetDisk(disk);
        machine.DiskChanged += swapped =>
        {
            currentDisk = swapped;
            graphics.Disk = swapped;
        };
        machine.MonsterSource = new MonsterLibrary(Read).Load;
        machine.BaseItems = new BaseItemFileReader().Read(Read("ITEMS"));
        machine.ItemTemplates = ItemTemplateReader.Read(dax.ReadEntry(Read("ITEM0.DAX"), 1, 0x1000).Data);

        if (demo)
        {
            // The demo script comes from ECL1.DAX, as disk 5's files do (eclmenu.pas:274), so the first disk's session plays it.
            machine.DemoMode = true;
            return new DkkSession(graphics, machine, NewGameDisk, 0)
            {
                TextDelay = 9,
                Opening = machine.StartDemo(),
                IsDemo = true,
            };
        }

        if (saved is { AtPartyMenu: true })
        {
            // Saved from the party menu: back to the party menu with the saved party.
            machine.Party = saved.Party;
            return new DkkSession(graphics, machine, disk, saved.VaultFunds)
            {
                TextDelay = saved.TextDelay,
                VaultStore = new DkkVaultStore(options.SaveDirectory) { Key = DeathKnightsOfKrynn.Formats.Saves.DkkSaveSlots.KeyOf(options.LoadPath!) },
                Roster = new DkkPartyRoster(options.SaveDirectory, options.ForeignImporters),
                PartyMenu = true,
                AtPartyMenu = true,
            };
        }

        if (saved is not null)
        {
            machine.Party = saved.Party;
            machine.Memory.LoadZones(saved.Zone0, saved.Zone1, saved.Zone2);
            machine.Resume(saved.X, saved.Y, saved.Facing, saved.Event, saved.WallAhead);
            graphics.Apply(new WallSetsEvent(saved.WallSets));
            machine.SelectCharacter(saved.CurrentIndex);
            // saveload.pas:LoadGame (833) ends at the party menu; Begin Adventuring runs the saved script again (eclvm.pas:GameLoop).
            return new DkkSession(graphics, machine, disk, saved.VaultFunds)
            {
                TextDelay = saved.TextDelay,
                VaultStore = new DkkVaultStore(options.SaveDirectory) { Key = DeathKnightsOfKrynn.Formats.Saves.DkkSaveSlots.KeyOf(options.LoadPath!) },
                Roster = new DkkPartyRoster(options.SaveDirectory, options.ForeignImporters),
                PartyMenu = true,
                ContinueOnBegin = true,
            };
        }

        var party = options.PartyPath is { } partyPath
            ? new PartyFileLoader(options.ForeignImporters).Load(partyPath)
            : null;
        var members = party?.Members.Select(member => member.Character).ToArray() ?? [];
        machine.Party = members;
        var session = new DkkSession(
            graphics,
            machine,
            disk,
            party?.VaultFunds ?? 0);
        session.VaultStore = new DkkVaultStore(options.SaveDirectory);
        session.Roster = new DkkPartyRoster(options.SaveDirectory, options.ForeignImporters);
        if (options.PartyPath is null)
        {
            // chargen.pas:MainMenu: with no party given the game starts at the party menu.
            session.PartyMenu = true;
            session.AtPartyMenu = true;
        }
        else
        {
            session.Opening = machine.StartNewGame();
        }
        return session;
    }

    private static GeoMap LoadMap(Func<string, byte[]> read, byte id)
    {
        for (var disk = 1; disk <= 3; disk++)
        {
            try
            {
                return new DaxGeoMapCodec().Read(read($"GEO{disk}.DAX"), id);
            }
            catch (KeyNotFoundException)
            {
            }
        }
        throw new InvalidDataException($"No GEO archive has map {id}.");
    }
}
