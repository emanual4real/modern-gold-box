using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;

namespace Krynn.Core.Combat.Spells;

/// <summary>
/// What the Krynn games add to the shared casting: the gods' gift spells (101 to 107, each the handler of an ordinary spell) and the
/// answers that turn on their classes. A Krynn game derives from it.
/// </summary>
public abstract class KrynnSpellCaster<TCreature>(GoldBoxEffectEngine<TCreature> engine)
    : ModernGoldBox.Core.Combat.Spells.SpellCaster<TCreature>(engine)
    where TCreature : CombatCreature, IKrynnEffectSubject
{
    /// <summary>The class the creature's character is.</summary>
    protected abstract CharacterClass ClassOf(TCreature creature);

    // magic.pas:SpellFeeblemind: a cleric's save is 1 better for the cast, a mage's 4 worse, anyone else's 2 worse.
    protected override int FeeblemindSaveShift(TCreature creature) => ClassOf(creature) switch
    {
        CharacterClass.Cleric => -1,
        CharacterClass.Mage => 4,
        _ => 2,
    };

    protected override (bool Mage, bool ClericOrThief, bool Fighter) StrengthClasses(TCreature creature)
    {
        bool Has(CharacterClass characterClass) => creature.ClassLevel(characterClass) > 0;
        return (
            Has(CharacterClass.Mage),
            Has(CharacterClass.Cleric) || Has(CharacterClass.Thief),
            Has(CharacterClass.Fighter) || Has(CharacterClass.Ranger) || Has(CharacterClass.Knight) || Has(CharacterClass.Paladin));
    }

    protected override void RegisterSettingSpells()
    {
        Register(101, SpellProtection);
        Register(102, SpellSilence);
        Register(103, SpellDetection);
        Register(104, () => SpellRemoveCurse());
        Register(105, SpellBless);
        Register(107, SpellBurningHands);
    }
}
