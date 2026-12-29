using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core.Town;

namespace PoolOfRadiance.Core.Characters;

/// <summary>A Pool of Radiance character as the shared <see cref="CampFixRules"/> see it.</summary>
// DECIDED (user, 2026-12-27): Fix is the Krynn games'; OVL15.PAS:857-900 has no such command.
// Of the states Fix cures, only blindness and curses have a cure spell a PoR cleric can memorize: the game's spells stop at
// level 3, short of Neutralize Poison, Raise Dead and Stone to Flesh. A temple does those.
public sealed class PoolFixMember(PoolCharacter character) : IFixMember
{
    // SpellNames' numbers.
    private const byte CureLightWounds = 3;
    private const byte CureBlindnessSpell = 37;
    private const byte RemoveCurseSpell = 43;

    public IPartyMember Shown => character;

    public bool CanCast => character.Status == CreatureStatus.Okay;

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

    public bool IsCursed => PoolTempleRules.NotNeeded(character, PoolCure.Curse) is null;

    public bool IsPoisoned => false;

    public bool IsFeebleminded => false;

    public bool IsBlind => PoolTempleRules.NotNeeded(character, PoolCure.Blindness) is null;

    public bool Heal(int amount)
    {
        return PoolDamageRules.Heal(character, amount);
    }

    // None of these is reached: the answers above are false.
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

    public IReadOnlyList<RestNotice> RemoveCurse()
    {
        PoolTempleRules.RemoveCurse(character);
        return [];
    }

    public void CureBlindness() => PoolTempleRules.CureBlindness(character);
}
