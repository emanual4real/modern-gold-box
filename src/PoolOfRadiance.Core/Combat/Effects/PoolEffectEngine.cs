using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Combat;

/// <summary>
/// Pool of Radiance's effects (OVL12.PAS): the shared engine and the handlers that are the same here, with the game's own
/// for the rest. Affects are numbered as the game numbers them in <see cref="Affect"/>.
/// </summary>
public sealed partial class PoolEffectEngine : GoldBoxEffectEngine<PoolCreature>
{
    private readonly IPoolEffectHost host;

    public PoolEffectEngine(IPoolEffectHost host, IRandom random, EffectState<PoolCreature>? state = null)
        : base(host, PoolEffectTables.Tables, PoolEffectTables.HandlerTexts, random, state)
    {
        this.host = host;
        RegisterRolls();
        RegisterResistances();
        RegisterAbilities();
    }

    public override bool InCombat => host.InCombat;

    public override int CurrentAttackRoll { get; set; }

    public override int RoundNumber => host.RoundNumber;

    // Pool of Radiance keeps no ability that is worked out again from its effects.
    public override void RecalcAbility(PoolCreature creature, int ability)
    {
    }

    // OVL12.PAS, HalveDamageForFirstSlotItem: the bits $81 of the item row's Pad7[7].
    public override bool IsHalvedByWeaponClass(DamagingWeaponInfo weapon) => (weapon.WeaponClass & 0x81) != 0;

    /// <summary>Puts a handler on one of the game's affects, in the place of any shared one.</summary>
    private void On(byte number, Action<PoolCreature, Effect?, bool> handler) =>
        Register(PoolEffectTables.Id(number), (GoldBoxEffectHandler<PoolCreature>)((_, call) =>
            handler(call.Creature, call.Node, call.Removed)));

    /// <summary>The creature's first node of one of the game's affects.</summary>
    public static Effect? Affect(PoolCreature creature, byte number) => Find(creature, PoolEffectTables.Id(number));

    private void Add(PoolCreature creature, byte number, ushort minutes, byte data, bool onRemove) =>
        AddEffect(creature, PoolEffectTables.Id(number), minutes, data, onRemove);

    private bool AddUnlessRemoving(PoolCreature creature, byte number, byte data, ushort minutes) =>
        AddEffectIfNoLock(creature, PoolEffectTables.Id(number), data, minutes);

    /// <summary>
    /// OVL24.PAS:710-733, ApplyAffect: the effects may refuse the affect, as does a save that negates it. A copy with less
    /// time left, or any when the new one does not run out, goes; the new one is added.
    /// </summary>
    public bool ApplyAffect(
        PoolCreature creature, byte number, ushort minutes, byte data, bool onRemove, bool saveNegates, bool saved,
        string message = "")
    {
        ArgumentNullException.ThrowIfNull(creature);
        var id = PoolEffectTables.Id(number);
        (creature, var accepted) = OfferEffect(creature, id);
        if (!accepted || (saved && saveNegates))
        {
            Messages.CreatureMessage(creature, "is Unaffected", true);
            return false;
        }

        if (Find(creature, id) is { } existing &&
            (minutes == 0 || (existing.Duration > 0 && minutes > existing.Duration)))
        {
            RemoveEffect(creature, id, existing);
        }

        AddEffect(creature, id, minutes, data, onRemove);
        if (message.Length > 0)
        {
            Messages.NameAnimation(creature, true, message);
            Messages.ClearWindow();
        }

        return true;
    }

    private PoolCreature? Foe(PoolCreature creature) => TargetOf(creature);

    private void Say(PoolCreature creature, string text) => Messages.CreatureMessage(creature, text, true);
}
