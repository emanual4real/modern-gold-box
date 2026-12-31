namespace ModernGoldBox.Core.Combat;

/// <summary>What a screen is to show of a message, in order: a creature's message, its flash, or the pause after them.</summary>
/// <param name="Creature">The creature named, or null for a pause.</param>
/// <param name="Text">The message.</param>
/// <param name="Flash">Whether the creature's icon flashes (charhlp.pas:PrintNameStringAnim) as the message shows.</param>
/// <param name="Effect">For a flash: the spell-effect flash (animation slot 22, repeated) or the damage flash (24, once).</param>
/// <param name="Pause">The screen waits the text delay after it.</param>
/// <param name="Sound">The sound command sent as it shows (Music.SendSoundCommand), or 0 for none.</param>
/// <param name="Row">The panel row the creature's name is on (10 for charhlp.pas:PrintCreatureMessage's usual row).</param>
/// <param name="LastRow">The last row of the message's window; a message that is not cleared first shares the panel with the one above it.</param>
/// <param name="Down">The creature has just gone down: its cell shows the falling animation (cbtmap.pas:CreatureDowned 551-561), nothing is written.</param>
/// <param name="DownSize">The icon size the creature had when it went down: its footprint for the falling picture, which the arena no longer holds (cbtmap.pas:562-569 reads it before arenaLoc.size is zeroed at 584).</param>
/// <param name="Clear">The message window is cleared and the poses end (charhlp.pas:ClearMessageWindow); nothing else is shown.</param>
/// <param name="BottomLine">The text goes on the bottom line, which is cleared after the pause (charhlp.pas:PrintBottomLine 1001-1007).</param>
/// <param name="Focus">The view moves toward this cell (cbtmap.pas:ScrollView); nothing else is shown.</param>
/// <param name="Panel">The statistics panel of <paramref name="Creature"/> is drawn (charhlp.pas:CombatPrintCreatureInfo); nothing else is shown.</param>
/// <param name="ClearFirst">Whether the panel from <paramref name="Row"/> down is cleared before the name (Border.ClearBox, charhlp.pas:1011).</param>
public sealed record CombatCue<TCreature>(
    TCreature? Creature,
    string Text,
    bool Flash,
    bool Effect,
    bool Pause,
    ushort Sound = 0,
    byte Row = 10,
    byte LastRow = 21,
    bool ClearFirst = true,
    bool Down = false,
    byte DownSize = 0,
    bool Clear = false,
    bool Plain = false,
    bool BottomLine = false,
    (int X, int Y, byte Within, byte Delta)? Focus = null,
    bool Panel = false)
    where TCreature : CombatCreature;

/// <summary>The messages of a fight kept as <see cref="CombatCue{TCreature}"/>s for the screen.</summary>
public sealed class CombatCueLog<TCreature> : ICombatMessages<TCreature>
    where TCreature : CombatCreature
{
    public List<CombatCue<TCreature>> Cues { get; } = [];

    /// <summary>Told of each cue as it is made, for a screen that shows it at once.</summary>
    public Action? Added { get; set; }

    public void Add(CombatCue<TCreature> cue)
    {
        Cues.Add(cue);
        Added?.Invoke();
    }

    /// <summary>charhlp.pas:ClearMessageWindow (1029-1035). Kept only for a screen: with none there is no window to clear.</summary>
    public void ClearWindow()
    {
        if (Added is not null)
        {
            Add(new CombatCue<TCreature>(null, string.Empty, false, false, false, Clear: true));
        }
    }

    /// <summary>Kept only for a screen: with none there is no view to move.</summary>
    public void Focus(int x, int y, byte within = 3, byte delta = 3)
    {
        if (Added is not null)
        {
            Add(new CombatCue<TCreature>(null, string.Empty, false, false, false, Focus: (x, y, within, delta)));
        }
    }

    /// <summary>charhlp.pas:CombatPrintCreatureInfo. Kept only for a screen: with none there is no panel.</summary>
    public void Panel(TCreature creature)
    {
        if (Added is not null)
        {
            Add(new CombatCue<TCreature>(creature, string.Empty, false, false, false, Panel: true));
        }
    }

    public void BottomLine(string text) => Add(new CombatCue<TCreature>(default, text, false, false, true, BottomLine: true));

    public void CreatureMessage(TCreature creature, string text, bool pause) => Add(new CombatCue<TCreature>(creature, text, false, false, pause));

    public void NameAnimation(TCreature creature, bool effect, string text) => Add(new CombatCue<TCreature>(creature, text, true, effect, false));

    public void SpellLine(string text) => Add(new CombatCue<TCreature>(null, text, false, false, false));

    public void Pause() => Add(new CombatCue<TCreature>(null, string.Empty, false, false, true));
}
