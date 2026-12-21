using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAiSpellSelectionService
{
    private readonly IRandom random;

    public CombatAiSpellSelectionService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public SpellId? Select(
        Character caster,
        bool magicEnabled,
        bool hasEnemies,
        Func<SpellId, int, bool> canUse)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(canUse);
        var candidates = caster.Spells.Memorized
            .Skip(1)
            .Take(57)
            // A spent spell stays in its slot until rested for (DKK
            // combatai.pas:166 skips it the same way).
            .Where(candidate => candidate is { Pending: false })
            .Select(candidate => candidate!.Spell)
            .ToArray();
        var priorityBands = random.Next(1, 7);
        if (candidates.Length == 0 ||
            !hasEnemies ||
            caster.Identity.Npc <= 0x7f &&
                !magicEnabled)
        {
            return null;
        }

        var minimumPriority = 7;
        for (var priorityBand = 1;
             priorityBand <= priorityBands;
             priorityBand++)
        {
            for (var pickAttempt = 1;
                 pickAttempt <= 3;
                 pickAttempt++)
            {
                var index = random.Next(
                    1,
                    candidates.Length) - 1;
                var spell = candidates[index];
                if (canUse(spell, minimumPriority))
                {
                    return spell;
                }
            }

            if (minimumPriority > 0)
            {
                minimumPriority--;
            }
        }

        return null;
    }
}
