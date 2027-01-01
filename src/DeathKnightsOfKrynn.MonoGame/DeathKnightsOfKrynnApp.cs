namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>What the player asked for on the command line.</summary>
/// <param name="PartyPath">A party, character file or folder to import (Champions of Krynn's JSON works).</param>
/// <param name="ForeignImporters">Readers for other games' party and character files, supplied by the host (Champions of Krynn's JSON); none reads only this game's own.</param>
/// <param name="LoadPath">A saved game to continue.</param>
/// <param name="SaveDirectory">Where F5 writes saves.</param>
/// <param name="SkipIntro">A testing aid, not source behavior: start in the game without the title pictures and credits (--skip-intro).</param>
/// <param name="SkipCopyProtection">A user override, not source behavior: the startup journal question (copyprot.pas) and the every-tenth-save rule book question are never asked. Set by developer.skipCopyProtection in appsettings.json or --skip-copy-protection.</param>
public sealed record DkkOptions(
    string? PartyPath,
    string? LoadPath,
    string SaveDirectory,
    ModernGoldBox.Emulation.Audio.Effects.SoundMode Sound = ModernGoldBox.Emulation.Audio.Effects.SoundMode.PcSpeaker,
    DeathKnightsOfKrynn.Audio.DeathKnightsMusicCard? Music = null,
    bool SkipIntro = false,
    bool SkipCopyProtection = false,
    bool DeveloperUnlocked = false,
    IReadOnlyList<DeathKnightsOfKrynn.Formats.Import.IForeignPartyImporter>? ForeignImporters = null);

/// <summary>Starts Death Knights of Krynn from its content directory.</summary>
public static class DeathKnightsOfKrynnApp
{
    public static void Run(string contentDirectory, DkkOptions options)
    {
        var magic = new QuickFightMagic();
        var host = new DkkGame(contentDirectory, options, magic);
        host.Run();
    }
}
