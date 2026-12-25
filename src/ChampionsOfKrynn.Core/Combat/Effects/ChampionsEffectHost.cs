using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Effects;

/// <summary>What the effect engine asks of a CoK fight, answered by its <see cref="CombatSession"/>.</summary>
internal sealed class ChampionsEffectHost(CombatSession session, IRandom random, EffectState<CombatantState> state)
    : IKrynnEffectHost<CombatantState>
{
    private readonly SavingThrowService savingThrows = new(random, session.RobeMoon);

    public IEnumerable<CombatantState> Party => session.Combatants;

    public byte CasterLevel(byte spell) => state.CurrentCreature is { } caster
        ? (byte)CasterLevelRules.Calculate(
            caster.Character,
            Definition(spell) ?? new SpellDefinition(new(0), 0),
            session.RobeMoon,
            state.UsingItem)
        : (byte)0;

    // A creature out of play has no icon in the arena: it builds an empty list and is in no other's (cbtmap.pas:156, pathing.pas:273).
    public bool InRange(CombatantState carrier, byte range, CombatantState creature) =>
        carrier.IsInPlay && creature.IsInPlay && BuildTargetList(carrier, range).Contains(creature);

    public void RemoveSpell(CombatantState creature, byte spell) =>
        creature.Character.Spells.ExpendMemorized(new SpellId((SpellKind)spell));

    public void EndActions(CombatantState creature) => creature.EndActions();

    public void InflictDamage(CombatantState creature, byte damage) => CombatDamageService.TakeHitPoints(creature, damage);

    public void CreatureDowned(CombatantState creature) => session.CreatureDowned(creature);

    // PORT DEFECT (charhlp.pas RecalcStats): nothing is recalculated in a session without an item catalog.
    public void RecalcStats(CombatantState creature) => creature.RecalculateStats();

    public byte WeaponPlus(CombatantState creature) => creature.Character.Runtime.Equipped[0] is { } weapon ? (byte)weapon.Plus : (byte)0;

    public DamagingWeaponInfo? FindDamagingWeapon(CombatantState creature) =>
        session.ReadiedItems is { } items && items.FindDamagingWeapon(creature.Character) is { } weapon
            ? new(weapon.Plus, items.BaseItems.Require(weapon.Type).DefenseFlags)
            : null;

    public IReadOnlyList<CombatantState> BuildTargetList(CombatantState seeker, byte range) =>
    [
        seeker,
        .. session.CollectSpellTargets(seeker.Position, CombatSession.GetIconSize(seeker), range)
            .Select(entry => entry.Target)
            .Where(target => !ReferenceEquals(target, seeker)),
    ];

    public bool RollSavingThrow(CombatantState creature, byte saveType, byte modifier) =>
        savingThrows.Roll(
            creature.Character,
            saveType,
            unchecked((sbyte)modifier),
            state.CurrentCreature?.Character,
            (state.ElementMask & 0x02) != 0 ? DamageElement.Cold
                : (state.ElementMask & 0x01) != 0 ? DamageElement.Fire
                : DamageElement.None).Saved;

    public byte Distance(CombatantState creature, CombatantState? target) =>
        target is null ? byte.MaxValue : (byte)Math.Min(session.Distance(creature, target), byte.MaxValue);

    public void ShowImmolation(CombatantState creature) =>
        session.RecordEvent(new CombatFireBurstEvent(creature.Character.Identity.Id));

    public EffectSpellInfo? Spell(byte spell) =>
        Definition(spell) is { } row ? new(row.Level, checked((byte)row.Area)) : null;

    public bool HasSpiritualHammer(CombatantState creature) => SpiritualHammerService.FindItem(creature.Character) is not null;

    public void RemoveSpiritualHammer(CombatantState creature) => SpiritualHammerService.RemoveItem(creature.Character);

    // The caller works the statistics out again.
    public bool GiveSpiritualHammer(CombatantState creature) => SpiritualHammerService.Grant(creature.Character, recalculate: null);

    private static SpellDefinition? Definition(byte spell) =>
        spell == 0 ? null : KnownSpellDefinitions.All.FirstOrDefault(row => row.Id.Kind == (SpellKind)spell);
}
