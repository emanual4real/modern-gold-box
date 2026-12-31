using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Combat.Spells;

namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The player's turn of a game whose creatures cast spells: the Cast command (cbtacts.pas, DKK line numbers) on the
/// shared <see cref="CombatSpellActions{TCreature}"/>.
/// </summary>
public abstract class CastingManualActions<TCreature>(
    CombatLoop<TCreature> loop, IReadOnlyList<TCreature> creatures, ICombatPolicy policy, ICombatAiServices<TCreature> turns)
    : ManualActions<TCreature>(loop, creatures, policy, turns)
    where TCreature : CombatCreature, IGoldBoxEffectSubject
{
    protected abstract GoldBoxEffectEngine<TCreature> Engine { get; }

    protected abstract SpellCaster<TCreature> Caster { get; }

    protected abstract CombatSpellActions<TCreature> Spells { get; }

    protected abstract bool UsableInCombat(byte spell);

    /// <summary>A casting time under 3: the spell goes out as it is picked.</summary>
    protected abstract bool CastsAtOnce(byte spell);

    protected abstract void SpendSpell(TCreature creature, byte spell);

    private const byte FireShieldSpell = 85;

    /// <summary>
    /// Whether Fire Shield's hot or cold menu must be answered before the cast starts (magic.pas:SpellFireShield asks it when the character is not
    /// quick-fighting). Asked first and as one answer, because the cast runs again from its start for each answer and would otherwise lose the spell and
    /// repeat its messages each time.
    /// </summary>
    // PORT DEFECT: the menu is asked before the cast message (magic.pas:1023, then 2415-2418 in SpellFireShield); the player sees the menu first.
    // An item casts at once, so UseItem passes true. A spell with a casting time of 3 or more is only begun when it is picked (cbtacts.pas:1223-1235 CastSpellCombat) and resolves later, from the
    // pending spell, so the menu is asked then and not at the pick.
    protected bool NeedsFlame(TCreature creature, byte spell, bool pending, IReadOnlyList<CastAnswer> answers) =>
        spell == FireShieldSpell && !creature.QuickFight && answers.Count == 0
        && (pending || CastsAtOnce(spell));

    protected sealed class NeedAnswer(CastStep step) : Exception
    {
        public CastStep Step { get; } = step;
    }

    /// <summary>
    /// cbtacts.pas:CastSpellCombat (1187-1245) for a spell the player picked (the pending one, combat.pas:283-287, when
    /// <paramref name="spell"/> is 0 and the creature has begun one). The aims and the abort question the cast asks are answered from
    /// <paramref name="answers"/>, in order; when one is missing the cast stops before it changes anything and says what it needs, so the
    /// caller asks the player and tries again with the answer added.
    /// </summary>
    // PORT DEFECT: the cast runs again from its start with the answers so far, since a cast cannot wait inside the player's menus here (the
    // random numbers a selection draws are drawn again; the outcome of the spell itself is drawn once, when every answer is known).
    public CastStep Cast(TCreature creature, byte spell, IReadOnlyList<CastAnswer> answers)
    {
        var next = 0;
        var spells = Spells;
        Engine.State.CurrentCreature = creature;
        spells.ManualAim = (_, ground) => next < answers.Count
            ? answers[next++].Aim
            : throw new NeedAnswer(new CastStep(CastStatus.NeedAim, ground));
        spells.ConfirmAbort = () => next < answers.Count
            ? answers[next++].Yes
            : throw new NeedAnswer(new CastStep(CastStatus.NeedAbort, false));
        // Fire Shield's menu is asked whole before the cast begins (see FlameAsked): the player's answer is the flame (0 hot, 1 cold) or -1 for
        // an abort already confirmed, which the spell takes as one answer to its menu and to its abort question.
        Caster.FlameChoice = () => answers.Count > 0 ? answers[0].Flame : -1;
        Caster.ConfirmFlameAbort = () => true;
        var pending = spell == 0 ? creature.SpellCast : (byte)0;
        // An answer other than Fire Shield's flame means the player has been aiming, and the screen announced the cast first.
        Caster.CastAnnounced = answers.Count > 0 && (spell == 0 ? creature.SpellCast : spell) != FireShieldSpell;
        if (NeedsFlame(creature, spell == 0 ? creature.SpellCast : spell, pending > 0, answers))
        {
            return new CastStep(CastStatus.NeedFlame, false);
        }
        try
        {
            if (pending > 0)
            {
                creature.SpellCast = 0;
                Caster.CastSpell(
                    pending, true, false, () => spells.SelectCombatTargets(pending, false), () => spells.ConfirmAbort(),
                    () => SpendSpell(creature, pending), () => false);
                TurnOver = CombatAi<TCreature>.EndActions(creature);
            }
            else
            {
                TurnOver = spells.CastSpellCombat(spell, false);
            }
        }
        catch (NeedAnswer need)
        {
            creature.SpellCast = pending;
            return need.Step with { Refusal = spells.Refusal };
        }
        finally
        {
            spells.ManualAim = null;
            spells.ConfirmAbort = null;
            Caster.CastAnnounced = false;
        }
        return new CastStep(CastStatus.Done, false);
    }

    /// <summary>
    /// viewchar.pas:UseItem once the spell is picked and the creature may cast, for a game's UseItem: the spell is cast
    /// through the item (not spent while the cast is only asking), and a used item is spent. Answers as in <see cref="Cast"/>.
    /// </summary>
    /// <param name="quick">The creature is under the computer, so no abort is asked.</param>
    /// <param name="endsTurn">A combat spell: the use ends the creature's actions whether or not the cast went.</param>
    protected CastStep CastFromItem(
        TCreature creature, byte spell, IReadOnlyList<CastAnswer> answers, bool quick, bool endsTurn, Action spend)
    {
        var next = 0;
        var spells = Spells;
        var state = Engine.State;
        state.CurrentCreature = creature;
        spells.ManualAim = (_, ground) => next < answers.Count
            ? answers[next++].Aim
            : throw new NeedAnswer(new CastStep(CastStatus.NeedAim, ground));
        spells.ConfirmAbort = () => next < answers.Count
            ? answers[next++].Yes
            : throw new NeedAnswer(new CastStep(CastStatus.NeedAbort, false));
        state.UsingItem = true;
        try
        {
            var done = Caster.CastSpell(
                spell, true, quick, () => spells.SelectCombatTargets(spell, quick), () => spells.ConfirmAbort(), () => { }, () => false);
            if (endsTurn)
            {
                done = CombatAi<TCreature>.EndActions(creature);
            }

            TurnOver = done;
            if (done)
            {
                spend();
            }
        }
        catch (NeedAnswer need)
        {
            return need.Step with { Refusal = spells.Refusal };
        }
        finally
        {
            state.UsingItem = false;
            spells.ManualAim = null;
            spells.ConfirmAbort = null;
        }

        return new CastStep(CastStatus.Done, false);
    }

    /// <summary>cbtacts.pas:1203-1206: a spell that cannot be cast in combat is refused ("Camp Only Spell").</summary>
    public bool CanCastInCombat(byte spell) => UsableInCombat(spell);
}
