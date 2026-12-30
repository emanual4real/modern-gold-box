using Krynn.Core.Moons;
using Krynn.Core.SavingThrows;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;

namespace Krynn.Core.Combat.Effects;

/// <summary>
/// What a Krynn fight adds to the shared arena answers: the saving throw (fxengine.pas:RollSavingThrow), which reads the moons. A
/// game's fight services implement it and say where those things are kept.
/// The caster level is the shared <see cref="Krynn.Core.Magic.CasterLevelRules"/>; each game adds its own exceptions.
/// </summary>
public interface IKrynnFightHost<TCreature> : IGoldBoxFightHost<TCreature>
    where TCreature : CombatCreature, IKrynnEffectSubject
{
    /// <summary>The fight's effect engine.</summary>
    EffectEngine<TCreature> EffectRules { get; }

    /// <summary>The moon phases a saving throw of a robed mage reads; null when the game has none to give.</summary>
    IRobeMoonSource? SaveMoons { get; }

    /// <summary>The creature's character, as a saving throw reads it.</summary>
    ISavingThrower SaveSubject(TCreature creature);

    bool IGoldBoxEffectHost<TCreature>.RollSavingThrow(TCreature creature, byte saveType, byte modifier) =>
        EffectSavingThrows.Roll(EffectRules, creature, SaveSubject(creature), saveType, modifier, SaveMoons);
}
