using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Exploration;

public sealed class KnockCommand
{
    public static SpellId Spell { get; } = new(31);

    public KnockResult Execute(Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var match = party.FindMemorizedSpell(Spell);
        if (match is not { } found)
        {
            return new(false, null, null);
        }

        var member = party.Members[found.PartyIndex];
        member.Spells.SetMemorized(found.Slot, null);
        return new(true, member.Identity.Id, found.Slot);
    }
}
