using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;

namespace PoolOfRadiance.Core.Characters;

/// <summary>A Pool of Radiance character as the shared <see cref="CampFixRules"/> see it.</summary>
// DECIDED (user, 2026-12-27): Fix is the Krynn games'; OVL15.PAS:857-900 has no such command.
// Unimplemented: the states Fix cures (dead, petrified, poisoned, blind, cursed), which characters cannot be in yet.
public sealed class PoolFixMember(PoolCharacter character) : IFixMember
{
    // SpellNames' numbers.
    private const byte CureLightWounds = 3;
    private const byte CureBlindnessSpell = 37;
    private const byte RemoveCurseSpell = 43;

    public IPartyMember Shown => character;

    public bool CanCast => true;

    public bool WisdomAboveThree => character.Score(Ability.Wisdom) > 3;

    public int MissingHitPoints => character.MaximumHitPoints - character.CurrentHitPoints;

    // Classes 0 (cleric) and 3 (magic-user) of the shared rules; there are no druid spells.
    public int Slots(int castClass, int level) =>
        level is >= 1 and <= PoolCharacter.SpellLevels && castClass is 0 or 3
            ? character.SpellSlots[castClass == 0 ? 0 : 1][level - 1]
            : 0;

    public IReadOnlyList<FixCure> MemorizedCures
    {
        get
        {
            List<FixCure> cures = [];
            foreach (var held in character.MemorizedSpells.Where(held => !held.Pending))
            {
                switch (held.Spell)
                {
                    case CureLightWounds:
                        cures.Add(FixCure.CureLightWounds);
                        break;
                    case CureBlindnessSpell:
                        cures.Add(FixCure.CureBlindness);
                        break;
                    case RemoveCurseSpell:
                        cures.Add(FixCure.RemoveCurse);
                        break;
                }
            }
            return cures;
        }
    }

    public bool IsRaisable => false;

    public bool IsStoned => false;

    public bool IsCursed => false;

    public bool IsPoisoned => false;

    public bool IsFeebleminded => false;

    public bool IsBlind => false;

    public bool Heal(int amount)
    {
        if (MissingHitPoints <= 0)
        {
            return false;
        }
        character.CurrentHitPoints =
            (byte)Math.Min(character.MaximumHitPoints, character.CurrentHitPoints + amount);
        return true;
    }

    // None of these is reached: no member is in the state it cures.
    public void CureFeeblemindedness()
    {
    }

    public void StoneToFlesh()
    {
    }

    public void NeutralizePoison()
    {
    }

    public void RaiseDead()
    {
    }

    public IReadOnlyList<RestNotice> RemoveCurse() => [];

    public void CureBlindness()
    {
    }
}
