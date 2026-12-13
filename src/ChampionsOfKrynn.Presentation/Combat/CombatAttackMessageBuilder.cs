using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Presentation.Audio;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// Turns an action's combat events into timed side-panel steps laid out
/// as cbtacts.pas:299-362 ProcessAttackResult, fxengine.pas:245-262
/// KillCreature and charhlp.pas:973-994 PrintCreatureMessage print them.
/// </summary>
public static class CombatAttackMessageBuilder
{
    /// <param name="events">The action's events in source order.</param>
    /// <param name="nameOf">A creature's name.</param>
    /// <param name="isEnemy">Whether a creature is on the enemy side,
    /// for its name colour.</param>
    /// <param name="gameDelay">The combat speed, 0-9, for PauseOnly.</param>
    public static IReadOnlyList<CombatMessageStep> Build(
        IReadOnlyList<CombatEvent> events,
        Func<CharacterId, string?> nameOf,
        Func<CharacterId, bool> isEnemy,
        byte gameDelay)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(nameOf);
        ArgumentNullException.ThrowIfNull(isEnemy);
        var pause = CombatActionMessageBuilder.PauseSeconds(gameDelay);
        var panel = new CombatMessagePanel();
        var steps = new List<CombatMessageStep>();
        ushort? sound = null;
        // ProcessAttackResult's row after the attack text (line 336).
        var row = 14;

        string Name(CharacterId id) => nameOf(id) ?? string.Empty;
        byte Color(CharacterId id, bool inPlay) =>
            CombatMessagePanel.NameColor(inPlay, isEnemy(id));
        void Step(CharacterId creature, double seconds, CharacterId? downed = null)
        {
            steps.Add(new(
                creature,
                string.Empty,
                seconds,
                Lines: panel.Snapshot(),
                SoundCommand: sound,
                DownedCreature: downed));
            sound = null;
        }
        bool DownedNext(int index, CharacterId creature) =>
            index + 1 < events.Count &&
            events[index + 1] is CombatCreatureDownedEvent next &&
            next.Creature == creature;
        bool GoesDownLater(int index, CharacterId creature)
        {
            for (var later = index + 1; later < events.Count; later++)
            {
                switch (events[later])
                {
                    case CombatGoesDownEvent down when down.Creature == creature:
                        return true;
                    case CombatAttackEvent:
                        return false;
                }
            }
            return false;
        }

        for (var index = 0; index < events.Count; index++)
        {
            switch (events[index])
            {
                case CombatSoundEvent cue:
                    // RollAttacks starts the sound before the line it
                    // belongs to.
                    sound = cue.Cue == CombatSoundCue.Hit
                        ? KrynnSoundCommands.Hit
                        : KrynnSoundCommands.Miss;
                    break;

                case CombatAttackEvent attack:
                    // Lines 307-314: the attacker's line from row 10 and
                    // the defender's name on row 12, drawn before the
                    // damage while both are in play.
                    panel.PrintCreatureMessage(
                        CombatMessagePanel.Top,
                        Name(attack.Attacker),
                        Color(attack.Attacker, inPlay: true),
                        MannerText(attack.Manner));
                    panel.WriteName(
                        12,
                        Name(attack.Defender),
                        Color(attack.Defender, inPlay: true));
                    // Lines 315-336: the result in rows 13-16; the next
                    // row follows the text.
                    row = panel.WriteWindow(13, 16, ResultText(attack)) + 1;
                    Step(attack.Attacker, pause);
                    if (index + 1 >= events.Count ||
                        events[index + 1] is not (
                            CombatSpellLostEvent or CombatGoesDownEvent))
                    {
                        // Line 362: ClearMessageWindow.
                        panel.Clear();
                    }
                    break;

                case CombatSpellLostEvent lost:
                    // Lines 340-342: PrintCreatureMessage(defender,
                    // 'lost a spell', 12, True) pauses and clears.
                    panel.PrintCreatureMessage(
                        12,
                        Name(lost.Creature),
                        Color(lost.Creature, !GoesDownLater(index, lost.Creature)),
                        "lost a spell");
                    Step(lost.Creature, pause);
                    panel.Clear();
                    break;

                case CombatGoesDownEvent down:
                    // Lines 348-355.
                    panel.PrintCreatureMessage(
                        row,
                        Name(down.Creature),
                        CombatMessagePanel.LightRed,
                        "goes down");
                    row += 2;
                    if (down.Status == CreatureStatus.Dying)
                    {
                        panel.WriteString(row, "and is Dying");
                    }
                    if (down.Status is
                        CreatureStatus.Dead or
                        CreatureStatus.Stoned or
                        CreatureStatus.Gone)
                    {
                        panel.PrintCreatureMessage(
                            row,
                            Name(down.Creature),
                            CombatMessagePanel.LightRed,
                            "is killed");
                    }
                    row += 2;
                    if (DownedNext(index, down.Creature))
                    {
                        // Lines 358-359: CreatureDowned's sound, skull
                        // flash and PauseOnly.
                        sound = KrynnSoundCommands.CreatureDowned;
                        Step(
                            down.Creature,
                            CombatDownedAnimation.Seconds(gameDelay),
                            down.Creature);
                        index++;
                    }
                    else
                    {
                        // Line 361: PauseOnly.
                        Step(down.Creature, pause);
                    }
                    panel.Clear();
                    break;

                case CombatCreatureMessageEvent message when message.Pause:
                    // charhlp.pas:990-993: the effect flag pauses and
                    // clears at once.
                    panel.PrintCreatureMessage(
                        CombatMessagePanel.Top,
                        Name(message.Creature),
                        Color(message.Creature, inPlay: true),
                        message.Text);
                    Step(message.Creature, pause);
                    panel.Clear();
                    break;

                case CombatCreatureMessageEvent message:
                    // fxengine.pas:245-262 KillCreature: the message while
                    // the creature is still in play, CreatureDowned, then
                    // PauseOnly and ClearMessageWindow.
                    panel.PrintCreatureMessage(
                        CombatMessagePanel.Top,
                        Name(message.Creature),
                        Color(message.Creature, inPlay: true),
                        message.Text);
                    if (DownedNext(index, message.Creature))
                    {
                        if (sound is { } before)
                        {
                            steps.Add(new(
                                message.Creature,
                                string.Empty,
                                0,
                                Lines: panel.Snapshot(),
                                SoundCommand: before));
                        }
                        sound = KrynnSoundCommands.CreatureDowned;
                        Step(
                            message.Creature,
                            CombatDownedAnimation.Seconds(gameDelay),
                            message.Creature);
                        index++;
                    }
                    Step(message.Creature, pause);
                    panel.Clear();
                    break;

                case CombatCreatureDownedEvent downed:
                    sound = KrynnSoundCommands.CreatureDowned;
                    Step(
                        downed.Creature,
                        CombatDownedAnimation.Seconds(gameDelay),
                        downed.Creature);
                    break;
            }
        }
        return steps;
    }

    /// <summary>cbtacts.pas:306-311.</summary>
    public static string MannerText(CombatAttackManner manner) =>
        manner switch
        {
            CombatAttackManner.Backstab => "-Backstabs-",
            CombatAttackManner.SlayHelpless => "slays helpless",
            _ => "Attacks",
        };

    /// <summary>
    /// cbtacts.pas:315-333: "(from behind) " for manner 1, then "with one
    /// cruel blow" for a helpless slay, "Hitting for n point(s) of
    /// damage", or "and Misses".
    /// </summary>
    public static string ResultText(CombatAttackEvent attack)
    {
        ArgumentNullException.ThrowIfNull(attack);
        var text = attack.Manner == CombatAttackManner.FromBehind
            ? "(from behind) "
            : string.Empty;
        if (!attack.Hit)
        {
            return text + "and Misses";
        }
        if (attack.Manner == CombatAttackManner.SlayHelpless)
        {
            return "with one cruel blow";
        }
        return text +
            $"Hitting for {attack.ShownDamage}" +
            (attack.ShownDamage == 1 ? " point " : " points ") +
            "of damage";
    }
}
