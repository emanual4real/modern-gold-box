namespace ChampionsOfKrynn.Core.Audio;

public static class KrynnSoundCommands
{
    // gdconsts.pas:456-457 sndSilence: every voice to the idle sequence,
    // which stops any sound that is playing.
    public const ushort Silence = 0;
    // gdconsts.pas:458-459 sndOutputOn: sets the driver byte that gates
    // its port writes.
    public const ushort OutputOn = 1;
    public const ushort DefaultSpell = 2;
    // gdconsts.pas:463 damageSnd, played by PrintNameStringAnim for
    // damage (charhlp.pas:1264-1265).
    public const ushort Damage = 3;
    // gdconsts.pas soundIds[0], played by PrintNameStringAnim for an
    // effect (charhlp.pas:1262-1263).
    public const ushort EffectMessage = 4;
    public const ushort CreatureDowned = 5;
    public const ushort ThrownMissile = 6;
    public const ushort Hit = 7;
    public const ushort SpellFiftyOne = 8;
    public const ushort Miss = 9;
    public const ushort Step = 10;
    // gdconsts.pas soundIds[7]: the bash step (eclvm.pas:1744) and the
    // Fireball spell (magic.pas:958).
    public const ushort AlternateStep = 11;
    public const ushort Fireball = AlternateStep;
    public const ushort Missile = 12;
}
