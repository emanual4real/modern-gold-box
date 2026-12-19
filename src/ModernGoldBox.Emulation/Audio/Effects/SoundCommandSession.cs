namespace ModernGoldBox.Emulation.Audio.Effects;

public sealed class SoundCommandSession
{
    private readonly ISoundCommandSink sink;

    public SoundCommandSession(
        SoundMode mode,
        ISoundCommandSink sink)
    {
        Mode = mode;
        this.sink =
            sink ?? throw new ArgumentNullException(nameof(sink));
    }

    public SoundMode Mode { get; set; }

    public bool Active { get; private set; }

    public bool Disabled { get; set; }

    public void Start()
    {
        Active = true;
        if (Mode == SoundMode.Off)
        {
            return;
        }
        sink.SendSoundCommand(0);
    }

    public void Send(ushort commandId)
    {
        if (Disabled ||
            commandId is not
                (<= 15 or 255))
        {
            return;
        }
        if (Mode == SoundMode.Off &&
            commandId != 15)
        {
            return;
        }

        sink.SendSoundCommand(commandId);
        if (commandId == 255)
        {
            Active = false;
        }
    }
}
