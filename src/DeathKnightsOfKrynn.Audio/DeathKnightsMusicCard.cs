namespace DeathKnightsOfKrynn.Audio;

/// <summary>The hardware the music driver finds and plays on (musdrv driver, MUSIC.DAX entry 0).</summary>
public enum DeathKnightsMusicCard
{
    /// <summary>No card answers, so the driver falls back to the PC speaker ("psnd").</summary>
    PcSpeaker,

    /// <summary>Tandy 1000 / PCjr sound chip ("tsnd"), found by the BIOS id byte at FC00:0000.</summary>
    Tandy,

    /// <summary>AdLib / OPL2 at 388h ("adlib").</summary>
    AdLib,

    /// <summary>Creative Music System / Game Blaster at 220h ("cms").</summary>
    Cms,
}
