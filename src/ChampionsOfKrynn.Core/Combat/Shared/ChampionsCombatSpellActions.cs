using ModernGoldBox.Core.Combat.Spells;
using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>
/// The shared casting in combat (<see cref="CombatSpellActions{TCreature}"/>: target selection, a cast or a begun one, and the
/// computer's use of an item) with CoK's spell table and characters. The caster's monster attacks choose their targets here.
/// </summary>
public sealed class ChampionsCombatSpellActions : CombatSpellActions<CombatantState>
{
    private readonly ChampionsFight fight;
    private readonly ChampionsSpellCaster caster;
    private readonly ChampionsSpellRating rating;
    private readonly IRandom random;

    public ChampionsCombatSpellActions(ChampionsFight fight, ChampionsSpellCaster caster)
        : base((fight ?? throw new ArgumentNullException(nameof(fight))).Effects, caster, caster.Shapes!)
    {
        this.fight = fight;
        this.caster = caster;
        random = fight.Dice;
        rating = new(fight);
        CureTarget = rating.CureTarget;
        caster.SelectTargets = spell => SelectCombatTargets(spell, true);
    }

    /// <summary>How the computer judges targets.</summary>
    public ChampionsSpellRating Rating => rating;

    protected override IEnumerable<CombatantState> AllCreatures => fight.Creatures;

    protected override byte Targeting(byte spell) => ChampionsFight.Definition(spell)?.Area ?? 0;

    protected override bool UsableInCombat(byte spell) => ChampionsFight.Definition(spell) is { CombatOk: not 0 };

    protected override byte CastingTime(byte spell) => ChampionsFight.Definition(spell)?.CastTime ?? 0;

    protected override CombatantState? PickSpellTarget(CombatantState creature, byte spell) =>
        ComputerSpells.PickTarget(rating, creature, spell);

    protected override (int X, int Y)? AimArea(CombatantState creature, byte spell) =>
        ComputerSpells.AimArea(rating, creature, spell, caster.InDungeon, random) is { } cell ? (cell.X, cell.Y) : null;

    protected override void SpendSpell(CombatantState creature, byte spell) =>
        creature.Character.Spells.ExpendMemorized(new SpellId((SpellKind)spell));

    protected override void NoteAllyAttacked() => fight.State.AttackedAlly = true;
}
