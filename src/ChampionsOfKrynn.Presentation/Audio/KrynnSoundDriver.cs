using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Audio;

public static class KrynnSoundDriver
{
    public static SoundDriverPlayer CreatePlayer(
        SoundMode mode,
        int sampleRate = 44_100,
        bool preserveSpeakerIdleVoiceDefect = false)
    {
        if (mode != SoundMode.PcSpeaker)
        {
            throw new ArgumentOutOfRangeException(
                nameof(mode),
                mode,
                "Native Tandy playback remains pending an original-runtime voice-state comparison.");
        }
        return new(
            new(
                KrynnSoundDriverData.Image,
                KrynnSoundDriverData.SpeakerTableOffset,
                KrynnSoundDriverData.TandyTableOffset,
                KrynnSoundDriverData.SpeakerFrequencyTableOffset,
                KrynnSoundDriverData.TandyFrequencyTableOffset,
                KrynnSoundDriverData.WaveTableOffset),
            mode,
            sampleRate,
            preserveSpeakerIdleVoiceDefect);
    }
}
