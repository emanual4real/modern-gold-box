namespace PoolOfRadiance.Core;

/// <summary>The sound commands the game sends (POOLVARS.PAS:1561-1577), and how long each sounds.</summary>
// SoundAttackArrives (12, OVL13.PAS:1496) is never sent: OVL13.PAS:1497 stops the sound timer at once,
// before a tick can sound it.
public static class PoolSounds
{
    public const ushort SpellDefault = 2;
    public const ushort Damage = 3;
    public const ushort Affect = 4;
    public const ushort CombatantDies = 5;
    public const ushort AttackLeaves = 6;

    /// <summary>SoundNoAction: a blow that lands, and a step or a door that fails.</summary>
    public const ushort NoAction = 7;

    public const ushort LightningBolt = 8;
    public const ushort AttackMissed = 9;
    public const ushort Step = 10;
    public const ushort Fireball = 11;

    /// <summary>SoundStopAll: silences what is sounding.</summary>
    public const ushort Quiet = 255;

    /// <summary>
    /// RES03.PAS:PlaySound (110-116): the seconds a sound has while the sound driver is idle, as it is in normal play
    /// (OVL11.PAS:140).
    /// </summary>
    public const double BriefSeconds = 0.1;

    /// <summary>OVL22.PAS:568-573: the sound of a cast, by Pool of Radiance's spell number.</summary>
    public static ushort OfSpell(byte number) => number switch
    {
        0x2F => Fireball,
        0x33 => LightningBolt,
        _ => SpellDefault,
    };

    /// <summary>
    /// True for a sound that plays on until its animation ends: the game starts the sound driver for good around a
    /// fight's missiles, casts, hit flashes and falls (OVL13.PAS:1492-1497, OVL22.PAS:567-575 and 933-938,
    /// RES12.PAS:1306-1336, OVL31.PAS:467-502). Every other sound is cut after <see cref="BriefSeconds"/>.
    /// </summary>
    public static bool Held(ushort command, bool inFight) =>
        inFight && command is SpellDefault or Damage or Affect or CombatantDies or AttackLeaves or LightningBolt or Fireball;
}
