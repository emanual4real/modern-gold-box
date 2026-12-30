using ModernGoldBox.Core.Combat.Spells;
using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat;

/// <summary>
/// The Krynn games' part of the player's turn: the combat menu's commands, casting, turning undead and the Kender's yell
/// (combat.pas and cbtacts.pas, DKK line numbers), over the shared <see cref="ModernGoldBox.Core.Combat.ManualActions{T}"/>.
/// </summary>
public abstract class ManualActions<TCreature>(
    CombatLoop<TCreature> loop, IReadOnlyList<TCreature> creatures, ICombatPolicy policy, ICombatAiServices<TCreature> turns)
    : CastingManualActions<TCreature>(loop, creatures, policy, turns)
    where TCreature : CombatCreature, IKrynnEffectSubject
{
    private readonly IReadOnlyList<TCreature> creatures = creatures;

    // What the game answers.

    protected abstract bool AntiMagic { get; }

    protected abstract int UndeadCount { get; }

    protected abstract bool CarriesItems(TCreature creature);

    protected abstract bool HasMemorizedSpell(TCreature creature);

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
