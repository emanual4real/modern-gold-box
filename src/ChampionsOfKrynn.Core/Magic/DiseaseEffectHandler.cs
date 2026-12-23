using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

internal static class DiseaseEffectHandler
{
    public static bool Remove(Character character, EffectId id, bool effectLocked)
    {
        var effect = character.Effects.FirstOrDefault(effect => effect.Id == id);
        if (effect is null)
            return false;

        if (effect.OnRemove != 0 && IsDiseaseEffect(id))
            Apply(character, id, effect.Strength, effectLocked);
        return character.RemoveEffect(id);
    }

    /// <summary>
    /// effhndlr.pas:1064-1068 EffDiseased runs the effect 43 and 44
    /// handlers; effhndlr.pas:1245-1268 are those handlers. Their outside-combat
    /// messages are added to <paramref name="messages"/> when given.
    /// <paramref name="inflictDamage"/> replaces the outside-combat
    /// one-point damage (and its messages) with the caller's own
    /// InflictNonWeaponDamage (effhndlr.pas:1263-1264), as combat's does.
    /// </summary>
    public static int Apply(
        Character character,
        EffectId id,
        byte strength,
        bool effectLocked,
        List<CreatureMessage>? messages = null,
        Func<Character, int>? inflictDamage = null)
    {
        if (!IsDiseaseEffect(id))
            throw new ArgumentOutOfRangeException(nameof(id), id, "Not a disease effect.");
        if (effectLocked)
            return 0;

        if (id == KnownEffectIds.Diseased || id == KnownEffectIds.DiseaseStrength)
        {
            character.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, strength, 1));
            var ability = character.Abilities[Ability.Strength];
            if (ability.Current > 3)
            {
                // effhndlr.pas:1251: 'is weakened' before the point is lost.
                messages?.Add(new(
                    character.Identity.Id,
                    "is weakened",
                    character.InPlay));
                character.Abilities[Ability.Strength] = ability.With(_w => {
                    _w.Current = (byte)(ability.Current - 1);
                 });
            }
            else
                AddHelpless(character);
        }

        if (id == KnownEffectIds.Diseased || id == KnownEffectIds.DiseaseHitPoints)
        {
            character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, strength, 1));
            if (character.CurrentHitPoints <= 1)
                AddHelpless(character);
            else
            {
                if (inflictDamage is not null)
                    return inflictDamage(character);
                var damage = RecurringNoncombatDamage.Apply(character);
                NoncombatDamageMessages.Add(messages, character, damage);
                return damage;
            }
        }

        return 0;
    }

    private static bool IsDiseaseEffect(EffectId id) =>
        id == KnownEffectIds.Diseased ||
        id == KnownEffectIds.DiseaseStrength ||
        id == KnownEffectIds.DiseaseHitPoints;

    private static void AddHelpless(Character character)
    {
        if (!character.HasEffect(KnownEffectIds.Helpless))
            character.AddEffectIfNoLock(
                new(KnownEffectIds.Helpless, 0, 255, 0));
    }
}
