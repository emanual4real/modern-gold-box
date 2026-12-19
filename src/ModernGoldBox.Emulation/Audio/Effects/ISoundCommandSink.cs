namespace ModernGoldBox.Emulation.Audio.Effects;

public interface ISoundCommandSink
{
    void SendSoundCommand(ushort commandId);
}
