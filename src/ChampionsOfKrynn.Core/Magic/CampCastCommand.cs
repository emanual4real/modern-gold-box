using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class CampCastCommand
{
    private readonly IRandom random;

    public CampCastCommand(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public CampCastResult Execute(Character caster, Character target, SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        var policy = SpellActivityPolicy.Check(caster, SpellActivity.Cast);
        if (!policy.Allowed)
        {
            return CampCastResult.Failure(spell, policy.FailureReason!);
        }

        var memorized = caster.Spells.Memorized.Any(slot =>
            slot is { Pending: false } && slot.Spell == spell);
        if (!memorized)
        {
            return CampCastResult.Failure(spell, "That spell is not currently memorized.");
        }

        var healing = spell.Value switch
        {
            3 => Roll(caster.Identity.Deity == 4 ? 2 : 1, 8),
            58 => Roll(2, 8) + 1,
            71 => Roll(3, 8) + 3,
            _ => -1,
        };
        if (healing < 0)
        {
            return CampCastResult.Failure(spell, "That spell's noncombat handler is not implemented.");
        }

        var missing = Math.Max(0, target.MaximumHitPoints - target.CurrentHitPoints);
        var applied = Math.Min(missing, healing);
        target.CurrentHitPoints = checked((byte)(target.CurrentHitPoints + applied));
        if (!caster.Spells.RemoveMemorized(spell))
        {
            throw new InvalidOperationException("The selected memorized spell could not be consumed.");
        }

        return CampCastResult.Success(spell, healing, applied);
    }

    private int Roll(int count, int sides)
    {
        var result = 0;
        for (var index = 0; index < count; index++)
        {
            result += random.Next(1, sides);
        }

        return result;
    }
}
