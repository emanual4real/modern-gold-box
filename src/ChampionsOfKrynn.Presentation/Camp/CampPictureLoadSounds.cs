using ChampionsOfKrynn.Presentation.Audio;

namespace ChampionsOfKrynn.Presentation.Camp;

/// <summary>
/// The sound commands camp sends while it loads pictures. Camp plays no
/// sound of its own; daxio.pas:LoadDax (lines 340-363) sends sndSilence
/// before, and sndOutputOn after, every archive load, whether or not the
/// entry is found. That silence stops a sound still playing.
/// </summary>
public static class CampPictureLoadSounds
{
    private static readonly IReadOnlyList<ushort> DiskLoad =
        [KrynnSoundCommands.Silence, KrynnSoundCommands.OutputOn];

    /// <summary>
    /// camp.pas:1145 DisplayNoncombatInterface in the CAMPING state loads
    /// PIC 59 (charhlp.pas:1538-1543).
    /// </summary>
    // PORT DEFECT: portrait.pas:122 skips the load, and its sounds, when
    // PIC 59 is already the loaded animation (GDVars.picArcName/picArcId,
    // for example a second camp straight after one whose earlier picture
    // was not a PIC). The port does not track the loaded animation, so the
    // pair is always sent.
    public static IReadOnlyList<ushort> Entry => DiskLoad;

    /// <summary>
    /// camp.pas:1191-1192: on leaving, the picture loaded before camp is
    /// loaded again when its archive is PIC.
    /// </summary>
    /// <param name="earlierPictureWasPic">
    /// Whether a PIC picture was loaded when camp began.
    /// </param>
    // PORT DEFECT: camp.pas:1143-1144 saves GDVars.picArcName, the last
    // animation loaded, which stays set after the picture leaves the
    // screen; the caller can only report whether exploration still shows
    // a PICTURE (eclvm.pas:361, eclmenu.pas:416, charhlp.pas:1556), so a
    // PIC loaded and then cleared before camp sends nothing here.
    public static IReadOnlyList<ushort> Exit(bool earlierPictureWasPic) =>
        earlierPictureWasPic ? DiskLoad : [];
}
