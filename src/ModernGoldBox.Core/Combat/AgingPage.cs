namespace ModernGoldBox.Core.Combat;

/// <summary>How a page of the aging deaths is shown (DKK combat.pas:148-178).</summary>
public enum AgingPageKind
{
    /// <summary>charhlp.pas:PrintCreatureMessage: the member's name, then the text, from row 10.</summary>
    Creature,

    /// <summary>
    /// KillCreature's "dies from age" message (combat.pas:164). A screen that shows the kill's own message and fall leaves this page out.
    /// </summary>
    Death,

    /// <summary>A white message window in columns 23-38, rows 14-21.</summary>
    Window,

    /// <summary>The same window in yellow: the witness line.</summary>
    Witness,
}

/// <summary>One message of the aging deaths, shown until a key.</summary>
public sealed record AgingPage<T>(AgingPageKind Kind, T Creature, string Text);
