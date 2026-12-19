using ModernGoldBox.Emulation.Audio.Effects;
using ChampionsOfKrynn.Audio;

namespace ChampionsOfKrynn.Audio.Tests;

public sealed class SoundCardTests
{
    [Theory]
    // gameboot.pas:23-25 and includes/c_sound.pas: CMS 0, Roland 1, AdLib 2, Tandy 3, speaker 4, OFF 5.
    [InlineData(SoundCard.Cms, 0)]
    [InlineData(SoundCard.Roland, 1)]
    [InlineData(SoundCard.AdLib, 2)]
    [InlineData(SoundCard.Tandy, 3)]
    [InlineData(SoundCard.PcSpeaker, 4)]
    [InlineData(SoundCard.Off, 5)]
    public void CardsHaveTheSourceSoundModeValues(SoundCard card, byte soundMode)
    {
        Assert.Equal(soundMode, (byte)card);
    }

    [Theory]
    // sndload.pas:62 loads MIDI.DAX block driverId + 1; intro.pas:100-101 passes soundMode unless it is OFF.
    [InlineData(SoundCard.AdLib, (byte)3)]
    [InlineData(SoundCard.PcSpeaker, (byte)5)]
    [InlineData(SoundCard.Cms, (byte)1)]
    [InlineData(SoundCard.Off, null)]
    public void MusicDriverIsBlockSoundModePlusOne(SoundCard card, byte? block)
    {
        Assert.Equal(block, card.MusicDriverBlock());
    }

    [Theory]
    // sounddrv.pas:66-70: commands 2-12 go to the Tandy voices in Tandy mode and to the speaker otherwise;
    // sounddrv.pas:52-74: nothing plays when the mode is OFF.
    [InlineData(SoundCard.AdLib, SoundMode.PcSpeaker)]
    [InlineData(SoundCard.PcSpeaker, SoundMode.PcSpeaker)]
    [InlineData(SoundCard.Roland, SoundMode.PcSpeaker)]
    [InlineData(SoundCard.Tandy, SoundMode.Tandy)]
    [InlineData(SoundCard.Off, SoundMode.Off)]
    public void EffectsUseTheSpeakerExceptInTandyMode(SoundCard card, SoundMode mode)
    {
        Assert.Equal(mode, card.EffectsMode());
    }

    [Theory]
    [InlineData("AdLib", SoundCard.AdLib)]
    [InlineData("pcspeaker", SoundCard.PcSpeaker)]
    [InlineData("OFF", SoundCard.Off)]
    [InlineData("tandy", SoundCard.Tandy)]
    [InlineData("CMS", SoundCard.Cms)]
    public void ParseAcceptsSupportedCardsInAnyCase(string value, SoundCard card)
    {
        Assert.Equal(card, SoundCardExtensions.Parse(value));
    }

    [Theory]
    [InlineData("Roland")]
    [InlineData("SoundBlaster")]
    [InlineData("2")]
    public void ParseRefusesUnknownAndUnimplementedCards(string value)
    {
        Assert.Throws<ArgumentException>(() => SoundCardExtensions.Parse(value));
    }
}
