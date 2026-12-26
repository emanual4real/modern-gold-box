using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat;

/// <summary>
/// The Krynn games' part of the player's turn: the combat menu's commands, casting, turning undead and the Kender's yell
/// (combat.pas and cbtacts.pas, DKK line numbers), over the shared <see cref="ModernGoldBox.Core.Combat.ManualActions{T}"/>.
/// </summary>
public abstract class ManualActions<TCreature>(CombatLoop<TCreature> loop, IReadOnlyList<TCreature> creatures, ICombatPolicy policy)
    : ModernGoldBox.Core.Combat.ManualActions<TCreature>(loop, creatures, policy)
    where TCreature : CombatCreature, IKrynnEffectSubject
{
    private readonly IReadOnlyList<TCreature> creatures = creatures;

    // What the game answers.

    protected abstract KrynnEffectEngine<TCreature> Engine { get; }

    protected abstract SpellCaster<TCreature> Caster { get; }

    protected abstract CombatSpellActions<TCreature> Spells { get; }

    protected abstract bool AntiMagic { get; }

    protected abstract int UndeadCount { get; }

    protected abstract bool CarriesItems(TCreature creature);

    protected abstract bool HasMemorizedSpell(TCreature creature);

    protected abstract bool UsableInCombat(byte spell);

    /// <summary>A casting time under 3: the spell goes out as it is picked.</summary>
    protected abstract bool CastsAtOnce(byte spell);

    protected abstract void SpendSpell(TCreature creature, byte spell);

    protected abstract bool HasTurnUndead(TCreature creature);

    /// <summary>cbtacts.pas:CombatTurnUndead with the caller showing its messages; true when the turn is over.</summary>
    protected abstract bool TurnUndeadNow(TCreature creature);

    /// <summary>fxengine.pas:YellTaunt.</summary>
    protected abstract void YellTaunt(TCreature yeller);

    /// <summary>
    /// combat.pas:CombatMenu (330-372): the indices of the commands the creature can use now, of "Move Aim Use Cast Turn Guard Quick Delay
    /// Bandage Yell View Speed End" (0 to 12).
    /// </summary>
    // Unimplemented: the anti-magic flag (zone0^.antiMagic) the Cast command also checks (FightAiServices.AntiMagic).
    public IReadOnlyList<int> CommandChoices(TCreature creature)
    {
        var choices = new List<int>();
        var engine = Engine;
        if (creature.Movement > 0)
        {
            choices.Add(0);
        }
        choices.Add(1);
        if (CarriesItems(creature))
        {
            choices.Add(2);
        }
        if (HasMemorizedSpell(creature) && creature.CanCast && !AntiMagic)
        {
            choices.Add(3);
        }
        if (creature.ClassLevel(CharacterClass.Cleric) > 0 || creature.ClassLevel(CharacterClass.Paladin) > 2)
        {
            if (creature.TurnAttempts < UndeadCount)
            {
                choices.Add(4);
            }
        }
        if (!HasRangedWeapon(creature) || HasThrowableWeapon(creature))
        {
            choices.Add(5);
        }
        choices.Add(6);
        choices.Add(7);
        if (BandageDying(false))
        {
            choices.Add(8);
        }
        if (creature.Race == Race.Kender && engine.State.YellTarget is null)
        {
            choices.Add(9);
        }
        choices.AddRange([10, 11, 12]);
        return choices;
    }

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

    /// <summary>What a cast still needs from the player (see <see cref="Cast"/>).</summary>
    public enum CastStatus
    {
        /// <summary>The cast ran (or was begun): <see cref="TurnOver"/> says whether the turn ended.</summary>
        Done,

        /// <summary>The next target is needed: an aim (<see cref="CastStep.GroundOk"/> when an empty cell may be chosen), or null to give up.</summary>
        NeedAim,

        /// <summary>The aim was given up: "abort the spell?" (a yes spends the spell, a no aims again).</summary>
        NeedAbort,

        /// <summary>Fire Shield's menu (magic.pas:SpellFireShield): 0 for hot flames, 1 for cold, anything else leaves the menu.</summary>
        NeedFlame,
    }

    /// <summary>The outcome of one try of a cast.</summary>
    public readonly record struct CastStep(CastStatus Status, bool GroundOk);

    /// <summary>One answer to a cast's questions: an aim (null when given up) or a yes/no.</summary>
    public readonly record struct CastAnswer(AimResult<TCreature>? Aim, bool Yes, int Flame = -1);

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
            return need.Step;
        }
        finally
        {
            spells.ManualAim = null;
            spells.ConfirmAbort = null;
        }
        return new CastStep(CastStatus.Done, false);
    }

    /// <summary>One creature a turn affected: it ran away, or was destroyed.</summary>
    public readonly record struct TurnedCreature(TCreature Creature, bool Destroyed);

    /// <summary>
    /// combat.pas:ManualControl, Turn (#4, 312-319): the Turn command is for a cleric or a paladin above level 2, while the party has
    /// turned fewer times than there are undead.
    /// </summary>
    public bool CanTurnUndead(TCreature creature) =>
        HasTurnUndead(creature) && creature.TurnAttempts < UndeadCount;

    /// <summary>cbtacts.pas:CombatTurnUndead (681-745) and the EndActions after it: the creatures it turned or destroyed.</summary>
    // PORT DEFECT: cbtacts.pas:727-736 show each creature's own message ("is turned", "is destroyed") as it is affected; here the caller
    // shows them all afterwards, in the arena's order.
    public IReadOnlyList<TurnedCreature> TurnUndead(TCreature creature)
    {
        Engine.State.CurrentCreature = creature;
        var before = creatures.Select(c => c.Character.Status).ToList();
        TurnOver = TurnUndeadNow(creature);
        var affected = new List<TurnedCreature>();
        for (var index = 0; index < creatures.Count; index++)
        {
            var status = creatures[index].Character.Status;
            if (status != before[index] && status is CreatureStatus.Running or CreatureStatus.Gone)
            {
                affected.Add(new TurnedCreature(creatures[index], status == CreatureStatus.Gone));
            }
        }
        return affected;
    }

    /// <summary>
    /// combat.pas:ManualControl, Yell (#9, 330): FxEngine.YellTaunt and the end of the creature's actions. The creatures that now want to kill
    /// the yeller are returned.
    /// </summary>
    // PORT DEFECT: fxengine.pas:201-202 print each "wants to kill" message as the effect is added; here the caller shows them afterwards.
    public IReadOnlyList<TCreature> Yell(TCreature creature)
    {
        Engine.State.CurrentCreature = creature;
        var before = creatures.Where(c => c.Effects.Any(effect => effect.Id == 91)).ToHashSet();
        YellTaunt(creature);
        TurnOver = CombatAi<TCreature>.EndActions(creature);
        return [.. creatures.Where(c => !before.Contains(c) && c.Effects.Any(effect => effect.Id == 91))];
    }
}
