using ModernGoldBox.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// magic.pas (DKK): the shared casting core with DKK's spell table, screens and items, and the spell families only DKK's code holds
/// so far.
/// </summary>
/// <param name="engine">The effect engine.</param>
/// <param name="attackRoll">FxEngine.AttackRoll(attacker, defender, defender's armor class): the roll Fireball-like spells (range 255) make.</param>
/// <param name="isNextToEnemy">CharHlp.CountTargets(creature, 1, False) > 0: an enemy is adjacent.</param>
public sealed partial class SpellCaster(EffectEngine engine, Func<RoundCreature, RoundCreature, bool> attackRoll, Func<RoundCreature, bool> isNextToEnemy)
    : Krynn.Core.Combat.Spells.SpellCaster<RoundCreature>(engine)
{
    /// <summary>
    /// magic.pas:1028-1036: the caster takes its second pose as the spell goes out (SetCreatureFacing(caster, direction, 1, 0)); the screen shows it.
    /// </summary>
    public Action<RoundCreature>? Posed { get; set; }

    /// <summary>The bolt of a spell going from the caster to its target (magic.pas:1033-1062, 1253-1262), for the screen to show.</summary>
    public Action<MissileFlight>? Flew { get; set; }

    // magic.pas:1033-1062: the bolt to the aimed cell, then the burst of an area spell. The caster keeps the pose of the cast.
    // PORT DEFECT: magic.pas:1033-1034 (and 1262-1264) show the bolt before the spell's rules run; it is shown after the turn.
    private void ShowBolt(byte spellId)
    {
        if (Flew is null)
        {
            return;
        }
        if (MissileFlight.PlanSpell(spellId, Caster.X, Caster.Y, State.TargetX, State.TargetY, InDungeon) is { } flight)
        {
            Flew(flight);
        }
    }

    protected override Krynn.Core.Combat.Spells.CastSpellRow Row(byte spell)
    {
        var row = SpellTable.Get(spell) ?? default;
        return new(row.Range, row.SaveEffect, row.SaveType, row.EffectId, row.CampTarget);
    }

    protected override ushort Duration(byte spell, byte casterLevel) => SpellRules.CalcSpellDuration(spell, casterLevel, engine.Roll);

    protected override bool AttackRoll(RoundCreature attacker, RoundCreature defender) => attackRoll(attacker, defender);

    protected override bool IsNextToEnemy(RoundCreature creature) => isNextToEnemy(creature);

    protected override void AnnounceCast(byte spell)
    {
        CombatMessageRules.PrintCastSpellMessage(engine.Messages, Caster, Magic.SpellNames.Get(spell));
        Posed?.Invoke(Caster);
        ShowBolt(spell);
    }

    protected override void ShowNextBolt(byte spell, RoundCreature caster, RoundCreature target)
    {
        if (Flew is not null
            && MissileFlight.PlanSpell(spell, caster.X, caster.Y, target.X, target.Y, InDungeon, withBurst: false) is { } flight)
        {
            Flew(flight);
        }
    }

    protected override bool UncurseItem(RoundCreature target)
    {
        var items = target.Character.Items.ToList();
        var at = items.FindIndex(item => item.Cursed);
        if (at < 0)
        {
            return false;
        }

        items[at] = items[at].With(_w => { _w.Equipped = false; });
        target.Character.Items = items;
        if (items[at].Special > 0x7F)
        {
            engine.CallItemHandler(target, items[at], true);
            for (var ability = 0; ability <= 5; ability++)
            {
                engine.RecalcAbility(target, ability);
            }
        }

        return true;
    }

    protected override void RegisterGameSpells()
    {
        RegisterHealing();
        RegisterDamage();
        RegisterDisabling();
        RegisterArea();
        RegisterChanging();
        RegisterMonsterAttacks();
    }
}
