using ModernGoldBox.Engine.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Exploration;

public sealed class KnockCommand
{
    public static SpellId Spell { get; } = new(SpellKind.Knock);

    public KnockResult Execute(Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var match = party.FindMemorizedSpell(Spell);
        if (match is not { } found)
        {
            return new(false, null, null);
        }

        var member = party.Members[found.PartyIndex];
        // PORT DEFECT: user override (CoK). Knock is queued to be memorized
        // again like any cast spell; explore.pas:221 empties the slot.
        member.Spells.SetMemorized(found.Slot, Spell, pending: true);
        return new(true, member.Identity.Id, found.Slot);
    }
}
