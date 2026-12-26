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
    byte DownSize = 0)
    where TCreature : CombatCreature;

/// <summary>The messages of a fight kept as <see cref="CombatCue{TCreature}"/>s for the screen, which shows them after the turn that made them.</summary>
public sealed class CombatCueLog<TCreature> : ICombatMessages<TCreature>
    where TCreature : CombatCreature
{
    public List<CombatCue<TCreature>> Cues { get; } = [];

    public void CreatureMessage(TCreature creature, string text, bool pause) => Cues.Add(new CombatCue<TCreature>(creature, text, false, false, pause));

    public void NameAnimation(TCreature creature, bool effect, string text) => Cues.Add(new CombatCue<TCreature>(creature, text, true, effect, false));

    public void SpellLine(string text) => Cues.Add(new CombatCue<TCreature>(null, text, false, false, false));

    public void Pause() => Cues.Add(new CombatCue<TCreature>(null, string.Empty, false, false, true));
}
