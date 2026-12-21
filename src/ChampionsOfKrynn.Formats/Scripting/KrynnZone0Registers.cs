using ChampionsOfKrynn.Formats.World;

namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// The GBVM addresses of the named zone-0 words, derived from
/// <see cref="KrynnWorldLayout.Zone0"/>.
/// </summary>
public static class KrynnZone0Registers
{
    /// <summary>c_gbvm.pas:ANTI_MAGIC ($4BE5).</summary>
    /// <summary>zone0^.prevEcl ($4BF2), which area scripts test.</summary>
    public static readonly ushort PreviousEcl = Address(KrynnWorldLayout.Zone0.PreviousEcl);
    public static readonly ushort AntiMagic = Address(KrynnWorldLayout.Zone0.AntiMagic);
    /// <summary>c_gbvm.pas:VIEW_3D ($4BE6).</summary>
    public static readonly ushort View3D = Address(KrynnWorldLayout.Zone0.View3D);
    public static readonly ushort Gfx1 = Address(KrynnWorldLayout.Zone0.Gfx1);
    public static readonly ushort Gfx2 = Address(KrynnWorldLayout.Zone0.Gfx2);
    public static readonly ushort PreviousX = Address(KrynnWorldLayout.Zone0.PreviousX);
    public static readonly ushort PreviousY = Address(KrynnWorldLayout.Zone0.PreviousY);
    public static readonly ushort AreaLock = Address(KrynnWorldLayout.Zone0.AreaLock);
    public static readonly ushort GameDelay = Address(KrynnWorldLayout.Zone0.GameDelay);
    public static readonly ushort SkyIndexNormal = Address(KrynnWorldLayout.Zone0.SkyIndexNormal);
    public static readonly ushort SkyIndexHighEvent = Address(KrynnWorldLayout.Zone0.SkyIndexHighEvent);
    public static readonly ushort AreaView = Address(KrynnWorldLayout.Zone0.AreaView);
    public static readonly ushort Difficulty = Address(KrynnWorldLayout.Zone0.Difficulty);
    public static readonly ushort MirrorDuel = Address(KrynnWorldLayout.Zone0.MirrorDuel);
    public static readonly ushort WildOn = Address(KrynnWorldLayout.Zone0.WildOn);
    public static readonly ushort BankFlag = Address(KrynnWorldLayout.Zone0.BankFlag);
    public static readonly ushort FacingOffset = Address(KrynnWorldLayout.Zone0.FacingOffset);

    /// <summary>c_gbvm.pas:GEO_MAP_ID, the loaded 3D map.</summary>
    public static readonly ushort MapId = Address(KrynnWorldLayout.Zone0.MapId);

    private static ushort Address(int byteOffset) =>
        KrynnWorldLayout.Zone0Address(byteOffset);
}
