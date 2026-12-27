using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Camp;

/// <summary>Something a rest or Fix shows, in the order it happened.</summary>
public abstract record RestNotice
{
    private RestNotice()
    {
    }

    /// <summary>gametime.pas:DisplayRestTime(0): the rest time, drawn again with no field highlighted.</summary>
    public sealed record Time : RestNotice;

    /// <summary>A spell finished being memorized or scribed (magic.pas:PrintCastSpellMsg).</summary>
    public sealed record SpellPrepared(IPartyMember Member, bool Scribed, string Spell) : RestNotice;

    /// <summary>A day of rest healed the party (gametime.pas:CheckRestingHeal).</summary>
    public sealed record PartyHealed(bool AnyHealed) : RestNotice;

    /// <summary>A wandering encounter interrupted the rest.</summary>
    public sealed record Interrupted : RestNotice;

    /// <summary>
    /// charhlp.pas:PrintCreatureMessage with its pause. <paramref name="Resting"/> is true for a message made while the clock runs, when the
    /// window starts a row lower (charhlp.pas:982-985, gametime.pas:514).
    /// </summary>
    public sealed record Creature(IPartyMember? Member, string Text, bool Resting) : RestNotice;

    /// <summary>charhlp.pas:PrintBottomLine.</summary>
    public sealed record BottomLine(string Text) : RestNotice;

    /// <summary>A sound played with the message before it still shown (cbtmap.pas:529-531).</summary>
    public sealed record Sound(ushort Command) : RestNotice;

    /// <summary>The party and the time and position line are drawn again (charhlp.pas:DisplayParty, PrintMiscInfo).</summary>
    public sealed record Redraw : RestNotice;
}
