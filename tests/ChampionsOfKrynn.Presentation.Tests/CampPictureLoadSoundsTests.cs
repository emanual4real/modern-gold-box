using ChampionsOfKrynn.Presentation.Audio;
using ChampionsOfKrynn.Presentation.Camp;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CampPictureLoadSoundsTests
{
    [Fact]
    public void EnteringCampSendsTheDiskLoadPairForPictureFiftyNine()
    {
        // camp.pas:1145 -> charhlp.pas:1540 LoadAnimation('PIC', 59);
        // daxio.pas:340 sndSilence (0), then 344/357/363 sndOutputOn (1).
        Assert.Equal(
            [KrynnSoundCommands.Silence, KrynnSoundCommands.OutputOn],
            CampPictureLoadSounds.Entry);
        Assert.Equal([(ushort)0, (ushort)1], CampPictureLoadSounds.Entry);
    }

    [Fact]
    public void LeavingCampReloadsOnlyAnEarlierPicPicture()
    {
        // camp.pas:1191-1192: only a saved PIC picture is loaded again.
        Assert.Equal(
            [KrynnSoundCommands.Silence, KrynnSoundCommands.OutputOn],
            CampPictureLoadSounds.Exit(earlierPictureWasPic: true));
        Assert.Empty(CampPictureLoadSounds.Exit(earlierPictureWasPic: false));
    }
}
