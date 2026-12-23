namespace DeathKnightsOfKrynn.Core.Audio;

/// <summary>gdconsts.pas:1422-1448: the sound commands the game sends, which sounddrv.pas:SoundCommand plays as sound command - 1.</summary>
public static class SoundCommands
{
    /// <summary>SoundDrv.SetVoiceByte(1): the driver may sound (gdconsts.pas:soundOff, which the source gives the value 0).</summary>
    public const ushort Enable = 0;

    /// <summary>Both banks of voices silenced (gdconsts.pas:soundOn, 1).</summary>
    public const ushort Silence = 1;

    public const ushort Spell = 2;
    public const ushort Effect = 4;
    public const ushort Downed = 5;
    public const ushort Missile2 = 6;
    public const ushort Hit = 7;
    public const ushort Lightning = 8;
    public const ushort Damage = 9;
    public const ushort Step = 10;
    public const ushort Fireball = 11;
    public const ushort Missile = 12;

    /// <summary>gdconsts.pas:soundReset: silences the voices and removes the driver.</summary>
    public const ushort Reset = 255;

    /// <summary>gdconsts.pas:soundCueTable (13-14): the sound of an ECL SOUND command, by cue 1 to 6.</summary>
    public static ushort ForCue(int cue) => cue switch
    {
        1 => 12,
        2 => 9,
        3 => 4,
        4 => 7,
        5 => 10,
        6 => 11,
        _ => 0,
    };
}
