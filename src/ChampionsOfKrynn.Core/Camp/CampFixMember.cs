using Krynn.Core.Time;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;
using Krynn.Core.Camp;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Temple;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Camp;

/// <summary>A CoK character as <see cref="CampFixRules"/> asks about and changes it.</summary>
// DECIDED (user, 2026-12-24, compare/camp.md CA-1 to CA-4): CoK's Fix uses DKK's rules; CoK camp.pas:969-1130 heals hit points only. The cures use CoK's
// own effects and the temple's way of raising the dead (CoK temple.pas:RaiseDead), which leaves an elf dead and raises a half-elf (CA-D6).
public sealed class CampFixMember(Character character) : IFixMember
{
    /// <summary>Fix over a CoK party: the shared rules on its members, the camp's rest time and its dice.</summary>
    public static CampFixRules CreateRules(Party party, RestTime restTime, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(party);
        var dice = new DiceRoller(random);
        return new([.. party.Members.Select(member => new CampFixMember(member))], restTime,
            (count, sides) => dice.Roll(checked((byte)count), checked((byte)sides)));
    }

    public Character Character => character;

    public IPartyMember Shown => new PartyMemberView(character);

    public bool CanCast => character.Status == CreatureStatus.Okay;

    public bool WisdomAboveThree => character.Abilities[Ability.Wisdom].Current > 3;

    public int MissingHitPoints => character.MaximumHitPoints - character.CurrentHitPoints;

    // CoK has spell levels 1 to 5 only (DKK 1 to 8): a level 6 slot, which gives Heal and Stone to Flesh, does not exist here (compare/camp.md CA-2).
    public int Slots(int castClass, int level) =>
        castClass is >= 0 and < 4 && level is >= 1 and <= 5
            ? character.SpellSlots.Get((byte)castClass, (byte)level)
            : 0;

    public IReadOnlyList<FixCure> MemorizedCures
    {
        get
        {
            var cures = new List<FixCure>();
            // camp.pas:995-999 matches the plain spell ID, so a spell still waiting to be memorized does not count.
            foreach (var slot in character.Spells.Memorized.Where(slot => slot is { Pending: false }))
            {
                switch (slot!.Spell.Kind)
                {
                    case SpellKind.CureLightWounds:
                        cures.Add(FixCure.CureLightWounds);
                        break;
                    case SpellKind.CureSeriousWounds:
                        cures.Add(FixCure.CureSeriousWounds);
                        break;
                    case SpellKind.CureCriticalWounds:
                        cures.Add(FixCure.CureCriticalWounds);
                        break;
                    case SpellKind.Heal:
                        cures.Add(FixCure.Heal);
                        break;
                    case SpellKind.NeutralizePoison:
                        cures.Add(FixCure.NeutralizePoison);
                        break;
                    case SpellKind.RaiseDead:
                        cures.Add(FixCure.RaiseDead);
                        break;
                    case SpellKind.RemoveCurseCleric or SpellKind.RemoveCurse:
                        cures.Add(FixCure.RemoveCurse);
                        break;
                    case SpellKind.StoneToFlesh:
                        cures.Add(FixCure.StoneToFlesh);
                        break;
                    case SpellKind.CureBlindness:
                        cures.Add(FixCure.CureBlindness);
                        break;
                }
            }

            return cures;
        }
    }

    public bool IsRaisable => character.Status == CreatureStatus.Dead && character.Identity.Race >= Race.HalfElf;

    public bool IsStoned => character.Status == CreatureStatus.Stoned;

    public bool IsCursed => character.HasEffect(KnownEffectIds.Cursed);

    public bool IsPoisoned => character.HasEffect(KnownEffectIds.Poisoned);

    public bool IsFeebleminded => character.HasEffect(KnownEffectIds.Feebleminded);

    public bool IsBlind => character.HasEffect(KnownEffectIds.Blind);

    public bool Heal(int amount) => NoncombatHitPointRestoration.Restore(character, amount);

    public void CureFeeblemindedness()
    {
        character.RemoveEffect(KnownEffectIds.Feebleminded);
        new AbilityRecalculationService().Recalculate(character, Ability.Intelligence);
        new AbilityRecalculationService().Recalculate(character, Ability.Wisdom);
        character.RemoveEffect(KnownEffectIds.Blind);
    }

    public void StoneToFlesh()
    {
        character.Status = CreatureStatus.Okay;
        character.InPlay = true;
        character.CurrentHitPoints = 1;
    }

    public void NeutralizePoison()
    {
        if (character.CurrentHitPoints == 0)
        {
            character.CurrentHitPoints = 1;
        }

        using (character.LockEffects())
        {
            character.RemoveEffect(KnownEffectIds.Poisoned);
            character.RemoveEffect(KnownEffectIds.SlowPoison);
            character.RemoveEffect(KnownEffectIds.PoisonDamage);
        }

        character.InPlay = true;
        character.Status = CreatureStatus.Okay;
    }

    public void RaiseDead() => TempleService.RaiseDead(character);

    public IReadOnlyList<RestNotice> RemoveCurse()
    {
        new Items.RemoveCurseService().Remove(character);
        return [];
    }

    public void CureBlindness() => character.RemoveEffect(KnownEffectIds.Blind);
}
