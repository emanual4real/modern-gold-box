using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Effects;
using ChampionsOfKrynn.Core.Combat.Shared;
using Krynn.Core.Combat.Effects;
using Krynn.Core.Combat.Spells;
using Krynn.Core.Moons;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// CoK's casting outside a fight, on the same core as <see cref="ChampionsSpellCaster"/>. CampCastCommand has already checked the
/// cast and spent the spell, so only the handler runs; there is no arena, bolt or attack roll.
/// </summary>
internal sealed class ChampionsCampCaster : ChampionsSpellCasterBase
{
    private readonly IRandom dice;

    public ChampionsCampCaster(ChampionsEffectEngine effects, IRandom dice, IRobeMoonSource? moon)
        : base(effects)
    {
        this.dice = dice;
        Moon = moon;
        InitSpellFns();
    }

    public void Cast(byte spell)
    {
        State.CurrentSpellIndex = spell;
        RunHandler(spell);
        State.CurrentSpellIndex = 0;
    }

    protected override IRandom DurationDice => dice;

    protected override IReadOnlyDictionary<byte, BreathAttack> Breaths { get; } = new Dictionary<byte, BreathAttack>();

    protected override IRobeMoonSource? Moon { get; }

    protected override bool InFight => false;

    protected override ICombatField<CombatantState> Field => throw new InvalidOperationException("There is no arena in camp.");

    protected override IEnumerable<CombatantState> AllCreatures => State.SpellTargets.OfType<CombatantState>();

    // magic.pas:857-864 rolls a touch attack for a spell of range 255 (Invisibility to Animals) in camp too. It does no damage and
    // allows no save, so only the die is drawn.
    // Unimplemented: the attack-roll effect conditions (fxengine.pas:562-587) in camp.
    protected override bool AttackRoll(CombatantState attacker, CombatantState defender)
    {
        dice.Next(1, 20);
        return true;
    }

    protected override bool InArena => false;

    protected override bool IsNextToEnemy(CombatantState creature) => false;

    protected override void AnnounceCast(byte spell)
    {
    }

    protected override void ShowNextBolt(byte spell, CombatantState caster, CombatantState target)
    {
    }

    protected override void RegisterGameSpells() => RegisterChampionsSpells();
}
