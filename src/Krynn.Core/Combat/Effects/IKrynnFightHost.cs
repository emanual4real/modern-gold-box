using Krynn.Core.Moons;
using Krynn.Core.SavingThrows;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat.Effects;

/// <summary>
/// The questions of an effect host that a fight on the shared arena answers the same way in both games: the target
/// lists and ranges (pathing.pas over the target finder) and the saving throw (fxengine.pas:RollSavingThrow). A game's
/// fight services implement it next to <see cref="IKrynnEffectHost{TCreature}"/> and say where those things are kept.
/// The caster level is the shared <see cref="Krynn.Core.Magic.CasterLevelRules"/>; each game adds its own exceptions.
/// </summary>
public interface IKrynnFightHost<TCreature> : IKrynnEffectHost<TCreature>
    where TCreature : CombatCreature, IKrynnEffectSubject
{
    /// <summary>The fight's target lists.</summary>
    TargetFinder<TCreature> EffectTargets { get; }

    /// <summary>The fight's effect engine.</summary>
    EffectEngine<TCreature> EffectRules { get; }

    /// <summary>The moon phases a saving throw of a robed mage reads; null when the game has none to give.</summary>
    IRobeMoonSource? SaveMoons { get; }

    /// <summary>The creature's character, as a saving throw reads it.</summary>
    ISavingThrower SaveSubject(TCreature creature);

    bool IEffectHost<TCreature>.InRange(TCreature carrier, byte range, TCreature creature) =>
        EffectTargets.BuildTargetList(carrier, range).Any(entry => ReferenceEquals(entry.Target, creature));

    IReadOnlyList<TCreature> IKrynnEffectHost<TCreature>.BuildTargetList(TCreature seeker, byte range) =>
        [.. EffectTargets.BuildTargetList(seeker, range).Select(entry => entry.Target)];

    byte IKrynnEffectHost<TCreature>.Distance(TCreature creature, TCreature? target) => EffectTargets.Distance(creature, target);

    bool IKrynnEffectHost<TCreature>.RollSavingThrow(TCreature creature, byte saveType, byte modifier) =>
        EffectSavingThrows.Roll(EffectRules, creature, SaveSubject(creature), saveType, modifier, SaveMoons);
}
