using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Spells;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;

namespace PoolOfRadiance.Core.Magic;

/// <summary>What the casting asks of the fight, or of the camp.</summary>
public interface IPoolSpellHost
{
    /// <summary>The party list: in a fight, every combatant.</summary>
    IReadOnlyList<PoolCreature> Creatures { get; }

    /// <summary>The fight's arena, bodies and clouds.</summary>
    ICombatField<PoolCreature> Field { get; }

    /// <summary>RollToHit against the defender's armor class.</summary>
    bool AttackRoll(PoolCreature attacker, PoolCreature defender);

    bool IsNextToEnemy(PoolCreature creature);

    /// <summary>PlaceCombatant: stands a corpse back on the arena; false when its place is taken.</summary>
    bool Place(PoolCreature creature);

    /// <summary>Keeps a new cloud, and gives the data of the caster's effect that will end it.</summary>
    byte TrackCloud(PoolCreature owner, SpellCloud<PoolCreature> cloud, byte level);
}

/// <summary>
/// OVL22.PAS: the spells, on the shared casting core. Spells are known here by their shared numbers, as the effects know
/// them; <see cref="PoolSpellTable"/> keeps Pool of Radiance's.
/// </summary>
public sealed partial class PoolSpellCaster : SpellCaster<PoolCreature>
{
    // POOLVARS.PAS:759-769, TCharacter.CreatureType.
    private const byte Person = 1;
    private const byte Undead = 4;
    private const byte Snake = 0x0E;

    private readonly PoolEffectEngine effects;
    private readonly IPoolSpellHost host;

    public PoolSpellCaster(PoolEffectEngine effects, IPoolSpellHost host)
        : base(effects)
    {
        this.effects = effects;
        this.host = host;
        RegisterGameSpells();
    }

    /// <summary>Shows a spell's flight; unset in camp, where nothing flies.</summary>
    public Action<FlightPath?>? Flew { get; set; }

    /// <summary>Pool of Radiance's number of a shared spell number, 0 when it has none.</summary>
    public static byte Number(byte spell) => PoolMagicIds.SpellNumber((SpellKind)spell) ?? 0;

    /// <summary>The shared number of Pool of Radiance's spell.</summary>
    public static byte Spell(byte number) => (byte)PoolMagicIds.ToSpellKind(number);

    private static byte Effect(byte number) => (byte)PoolMagicIds.ToEffectKind(number);

    protected override CastSpellRow Row(byte spell)
    {
        var row = PoolSpellTable.Row(Number(spell));
        return new(row.Range, row.SaveEffect, row.SaveKind, Effect(row.Effect), row.CampTarget);
    }

    // OVL22.PAS:364-405, SpellAffectDuration.
    protected override ushort Duration(byte spell, byte casterLevel)
    {
        var number = Number(spell);
        var row = PoolSpellTable.Row(number);
        return number switch
        {
            40 => (ushort)(effects.Roll(1, 6) * 10),
            57 or 61 => effects.Roll(5, 4),
            59 => (ushort)(effects.Roll(1, 4) * 10 + 40),
            63 => (ushort)(effects.InCombat ? effects.Roll(2, 10) * 10 : (effects.Roll(1, 10) + 10) * 10),
            67 => 1440,
            _ => (ushort)(row.Duration + row.DurationPerLevel * casterLevel),
        };
    }

    protected override bool AttackRoll(PoolCreature attacker, PoolCreature defender) => host.AttackRoll(attacker, defender);

    protected override bool IsNextToEnemy(PoolCreature creature) => host.IsNextToEnemy(creature);

    // OVL22.PAS:2064-2084, ShowSpellMessage.
    protected override void AnnounceCast(byte spell)
    {
        // OVL22.PAS:545: nothing is said of an item's spell.
        if (!effects.State.UsingItem)
        {
            if (!CastAnnounced)
            {
                effects.Messages.CreatureMessage(Caster, "Casts a Spell", true);
            }

            effects.Messages.SpellLine($"Spell:{SpellNames.All.ElementAtOrDefault(Number(spell))}");
        }

        // OVL22.PAS:558-575: the cast flies to the point aimed at.
        FlyCast(State.TargetX, State.TargetY, PoolSounds.OfSpell(Number(spell)));
    }

    // Unimplemented: OVL22.PAS:567-573 starts the sound even when the cast goes too short a way to show a flight.
    private void FlyCast(int toX, int toY, ushort sound) =>
        Flew?.Invoke(PoolMissile.Ray(18, 4, 30, Caster.X, Caster.Y, toX, toY, sound));

    // OVL22.PAS:928-938: each target after the first gets a bolt of its own.
    protected override void ShowNextBolt(byte spell, PoolCreature caster, PoolCreature target) =>
        FlyCast(target.X, target.Y, PoolSounds.SpellDefault);

    // OVL22.PAS, CastHoldPerson: larger than a man, or neither a character nor a humanoid.
    protected override bool ResistsHold(PoolCreature creature) =>
        creature.Member.CreatureType > Person || creature.Member.CombatSize > 1;

    protected override bool UncurseItem(PoolCreature target)
    {
        if (target.Member.Items.FirstOrDefault(item => item.Cursed) is not { } item)
        {
            return false;
        }

        item.Cursed = false;
        return true;
    }

    protected override ICombatField<PoolCreature> Field => host.Field;

    protected override IEnumerable<PoolCreature> AllCreatures => host.Creatures;

    // What only the shared spells Pool of Radiance does not register would ask.
    private static NotSupportedException NotInPool() => new("Pool of Radiance has no such spell.");

    protected override void ReturnFromStone(PoolCreature target) => throw NotInPool();

    protected override byte? NewStrength(PoolCreature creature, byte strength, byte exceptional) => throw NotInPool();

    protected override byte Strength(PoolCreature creature) => throw NotInPool();

    protected override (bool Mage, bool ClericOrThief, bool Fighter) StrengthClasses(PoolCreature creature) => throw NotInPool();

    protected override byte ExceptionalStrength(PoolCreature creature) => throw NotInPool();

    protected override byte SaveAgainstSpells(PoolCreature creature) => throw NotInPool();

    protected override void SetSaveAgainstSpells(PoolCreature creature, byte value) => throw NotInPool();

    protected override bool HealsBonus(PoolCreature caster) => throw NotInPool();

    protected override int BaseConstitution(PoolCreature target) => throw NotInPool();

    protected override void BringBackAtFullHitPoints(PoolCreature target) => throw NotInPool();

    protected override void RaiseWithOneHitPoint(PoolCreature target) => throw NotInPool();

    protected override void GiveAHitPointIfNone(PoolCreature target) => throw NotInPool();

    protected override void PutBackInPlay(PoolCreature target) => throw NotInPool();

    protected override IReadOnlyDictionary<byte, BreathAttack> Breaths { get; } = new Dictionary<byte, BreathAttack>();
}
