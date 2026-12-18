using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Presentation.Camp;

/// <summary>
/// The message-window lines of a noncombat spell (interfaceState not
/// IN_COMBAT), shared by camp and the post-combat Detect.
/// A cast message is magic.pas:PrintCastSpellMsg, lines 2611-2618: the
/// caster's name at (1,19) with "casts" or "miscasts" after it, and the
/// spell's name at (1,20). A target message is the creature message of
/// AddEffectWithMessage (fxengine.pas:1035-1056): the name at (1,19) and
/// its text at (1,20). Each is shown for the message pause.
/// </summary>
public static class NoncombatCastMessages
{
    public static IReadOnlyList<(
        bool Cast,
        string Character,
        string Detail,
        string Spell,
        string? Item)> Format(
            IReadOnlyList<SpellPresentationEvent> events,
            IEnumerable<Character> members)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(members);
        var roster = members.ToArray();
        return events.Select(@event =>
            {
                var character = roster.SingleOrDefault(
                    member => member.Identity.Id ==
                        (@event.Target ?? @event.Caster));
                var name = character?.Identity.Name ?? "Unknown";
                if (@event.Kind ==
                    SpellPresentationEventKind.CastMessage)
                {
                    return (
                        Cast: true,
                        Character: name,
                        Detail: @event.Text?.Contains(
                            " miscasts ",
                            StringComparison.Ordinal) == true
                            ? "miscasts"
                            : "casts",
                        Spell: KnownSpellDefinitions.All
                            .Single(definition =>
                                definition.Id == @event.Spell)
                            .Name,
                        Item: (string?)null);
                }

                var detail = @event.Text ?? "is affected";
                var prefix = $"{name} ";
                if (detail.StartsWith(
                        prefix,
                        StringComparison.Ordinal))
                {
                    detail = detail[prefix.Length..];
                }
                return (
                    Cast: false,
                    Character: name,
                    Detail: detail,
                    Spell: string.Empty,
                    Item: (string?)null);
            })
            .ToArray();
    }
}
