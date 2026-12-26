using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// What flies in a CoK fight, as the shared view shows it: the pictures, the pace, the sounds and the path. The animation slots are
/// numbered as the shared view's (DKK's); <see cref="ChampionsCombatArt"/> gives CoK's picture for each.
/// </summary>
public static class ChampionsFlightPaths
{
    // The shared view's slots: the sparkles, and the burst of fire.
    private const byte Sparkles = 22;
    private const byte Fire = 24;
    private const byte LightningCell = 19;

    private static readonly CombatMissilePresentationResolver Weapons = new();

    /// <summary>The path to show for a flight, or null when nothing is seen.</summary>
    public static FlightPath? For(ChampionsFlight flight) => flight switch
    {
        WeaponFlight thrown => Weapon(thrown),
        SpellBoltFlight cast => Spell(cast),
        LightningStretch stretch => FlightPath.Between(
            FlightPath.Spinning(LightningCell), 50, [], stretch.From.X, stretch.From.Y, stretch.To.X, stretch.To.Y, null),
        // DECIDED (user, 2026-12-25, EH-12): DKK's small burst of flames; CoK's source shows nothing.
        ImmolationFlight flame => new FlightPath(
            [], 0, [], [], new ScatterBurst(Fire, 1, flame.Creature.X, flame.Creature.Y, KrynnSoundCommands.Fireball)),
        _ => null,
    };

    // cbtacts.pas:1353-1411 AnimateMissile.
    private static FlightPath? Weapon(WeaponFlight thrown)
    {
        var missile = Weapons.Resolve((ItemTypeId?)thrown.Weapon.Type, (byte)AttackFacing.Toward(thrown.Attacker, thrown.Defender));
        MissileFrame[] frames = missile.FrameCount switch
        {
            1 => [new(missile.PictureId, missile.Half, missile.MirrorHorizontally)],
            2 => [new(missile.PictureId, 0, false), new(missile.PictureId, 1, false)],
            _ => FlightPath.Spinning(missile.PictureId),
        };
        return FlightPath.Between(
            frames, missile.PaceMilliseconds, [missile.SoundCommand],
            thrown.Attacker.X, thrown.Attacker.Y, thrown.Defender.X, thrown.Defender.Y, null);
    }

    // magic.pas:956-964 and, for the bursts, magic.pas:1048-1058 (DKK, decision MG-11).
    private static FlightPath Spell(SpellBoltFlight cast)
    {
        var bolt = cast.Bolt;
        var spell = (SpellKind)bolt.Spell;
        ushort sound = spell switch
        {
            SpellKind.Fireball => KrynnSoundCommands.Fireball,
            SpellKind.LightningBolt => KrynnSoundCommands.SpellFiftyOne,
            _ => KrynnSoundCommands.DefaultSpell,
        };
        var radius = !bolt.Burst
            ? 0
            : spell switch
            {
                SpellKind.StinkingCloud or SpellKind.Cloudkill => 1,
                SpellKind.IceStorm or SpellKind.Spell64 => 2,
                SpellKind.Fireball => cast.InDungeon ? 3 : 2,
                _ => 0,
            };
        // CoK has no ice or cloud pictures: the fireballs strew its fire burst, Ice Storm and the clouds its sparkles.
        var burst = radius == 0
            ? null
            : new ScatterBurst(
                spell is SpellKind.Fireball or SpellKind.Spell64 ? Fire : Sparkles, radius, bolt.ToX, bolt.ToY, KrynnSoundCommands.Fireball);
        var frames = FlightPath.Spinning(CombatIconSlot.SpellProjectile);
        // The spell's sound goes out whether or not a bolt flies (a spell on the caster's own cell).
        return FlightPath.Between(frames, 30, [sound], bolt.FromX, bolt.FromY, bolt.ToX, bolt.ToY, burst)
            ?? new FlightPath(frames, 30, [sound], []);
    }
}
