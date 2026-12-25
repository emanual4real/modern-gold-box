using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;
using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Core.Audio;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// Turns an action's combat events into timed side-panel steps laid out
/// as cbtacts.pas:299-362 ProcessAttackResult, fxengine.pas:245-262
/// KillCreature, fxengine.pas:658-677 PutOutOfPlayWithStatus,
/// cbtmap.pas:516-574 CreatureDowned, fxengine.pas:974-1033
/// InflictNonWeaponDamage, fxengine.pas:1035-1053 AddEffectWithMessage,
/// viewchar.pas:782-790 UseItem and charhlp.pas:973-994
/// PrintCreatureMessage print them.
/// </summary>
public static class CombatAttackMessageBuilder
{
    private static readonly CombatMissilePresentationResolver Missiles =
        new();

    /// <param name="events">The action's events in source order.</param>
    /// <param name="nameOf">A creature's name.</param>
    /// <param name="isEnemy">Whether a creature is on the enemy side,
    /// for its name colour.</param>
    /// <param name="gameDelay">The combat speed, 0-9, for PauseOnly.</param>
    /// <param name="positionOf">A creature's arena cell, for missile
    /// flights.</param>
    public static IReadOnlyList<CombatMessageStep> Build(
        IReadOnlyList<CombatEvent> events,
        Func<CharacterId, string?> nameOf,
        Func<CharacterId, bool> isEnemy,
        byte gameDelay,
        Func<CharacterId, CombatPosition?>? positionOf = null,
        Func<CharacterId, bool>? isReadyToTrain = null)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(nameOf);
        ArgumentNullException.ThrowIfNull(isEnemy);
        // The rules have already stepped a mover; until its step event, the
        // steps before it see it on the cell it leaves.
        var unmoved = new Dictionary<CharacterId, CombatPosition>();
        foreach (var moveStep in events.OfType<CombatMoveStepEvent>())
        {
            unmoved.TryAdd(moveStep.Creature, moveStep.From);
        }
        if (positionOf is { } livePosition && unmoved.Count > 0)
        {
            positionOf = id => unmoved.TryGetValue(id, out var from)
                ? from
                : livePosition(id);
        }
        var pause = CombatActionMessageBuilder.PauseSeconds(gameDelay);
        var panel = new CombatMessagePanel();
        var steps = new List<CombatMessageStep>();
        ushort? sound = null;
        // The creature MakeAttack shows in its attack frame.
        CharacterId? attackFrame = null;
        // ProcessAttackResult's row after the attack text (line 336).
        var row = 14;
        // GDVars.curRow: the last row a message window wrote.
        var curRow = CombatMessagePanel.Top;
        // The creature a PauseOnly step names.
        CharacterId? lastCreature = null;
        // The item name after "Item:" on row 23, from "uses an item" until
        // CastSpell clears the row (magic.pas:984).
        string? itemLine = null;
        // The spell name after "Spell:" on row 23, from PrintCastSpellMsg
        // until CastSpell clears the row (magic.pas:984).
        string? spellLine = null;

        string Name(CharacterId id) => nameOf(id) ?? string.Empty;
        byte Color(CharacterId id, bool inPlay) =>
            CombatMessagePanel.NameColor(
                inPlay,
                isEnemy(id),
                isReadyToTrain?.Invoke(id) == true);
        void Step(
            CharacterId creature,
            double seconds,
            CharacterId? downed = null,
            CharacterId? removed = null,
            bool effectAnimation = false,
            bool damageAnimation = false,
            CombatMoveStepEvent? moveStep = null)
        {
            steps.Add(new(
                creature,
                string.Empty,
                seconds,
                ItemLine: itemLine,
                EffectAnimation: effectAnimation,
                Lines: panel.Snapshot(),
                SoundCommand: sound,
                DownedCreature: downed,
                AttackFrameActor: attackFrame,
                RemovedCreature: removed,
                DamageAnimation: damageAnimation,
                MoveStep: moveStep,
                SpellLine: spellLine));
            sound = null;
            lastCreature = creature;
        }
        void Downed(CharacterId creature)
        {
            if (sound is not null)
            {
                // A sound started before CreatureDowned keeps its own
                // start; CreatureDowned's sound follows at once.
                Step(creature, 0);
            }
            // cbtmap.pas:542-564: soundIds[1], the skull flash, PauseOnly.
            sound = KrynnSoundCommands.CreatureDowned;
            Step(
                creature,
                CombatDownedAnimation.Seconds(gameDelay),
                creature);
        }
        byte FlightDirection(CombatAttackFrameEvent frame) =>
            positionOf?.Invoke(frame.Attacker) is { } from &&
            positionOf(frame.Defender) is { } to
                ? (byte)CombatPositionGeometry.DirectionToward(from, to)
                : (byte)0;
        void Fly(CombatAttackFrameEvent frame, CombatMissilePresentation flight)
        {
            if (positionOf?.Invoke(frame.Attacker) is not { } from ||
                positionOf(frame.Defender) is not { } to)
            {
                return;
            }
            // The flight starts with a forced ScrollView (charhlp.pas:1131),
            // which redraws every icon in frame 0 (cbtmap.pas:395-401), so
            // the attack frame ends.
            attackFrame = null;
            steps.Add(new(
                frame.Attacker,
                string.Empty,
                0,
                ItemLine: itemLine,
                Lines: panel.Snapshot(),
                SoundCommand: flight.SoundCommand,
                Missile: new(
                    from,
                    to,
                    flight.PictureId,
                    flight.FrameCount,
                    flight.PaceMilliseconds,
                    flight.MirrorHorizontally,
                    flight.Half),
                SpellLine: spellLine));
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
                    case CombatNonWeaponGoesDownEvent down when down.Creature == creature:
                        return true;
                    case CombatAttackEvent or CombatNonWeaponDamageEvent:
                        return false;
                }
            }
            return false;
        }

        void SpellStep(SpellPresentationEvent presentation)
        {
            if (presentation.Kind == SpellPresentationEventKind.CastMessage)
            {
                // magic.pas:2608-2610 PrintCastSpellMsg in combat, for
                // "casts" (line 944) and "miscasts" (line 938) alike: the
                // text argument is not printed.
                // PrintCreatureMessage(cr, 'Casts a Spell', 10, True)
                // pauses and clears while row 23 still holds what it had;
                // then row 23 is cleared and shows "Spell:" and the name.
                var caster = presentation.Caster;
                curRow = panel.PrintCreatureMessage(
                    CombatMessagePanel.Top,
                    Name(caster),
                    Color(caster, inPlay: true),
                    "Casts a Spell");
                Step(caster, pause);
                panel.Clear();
                itemLine = null;
                spellLine = KnownSpellNames.Get(presentation.Spell) ??
                    string.Empty;
                return;
            }
            if (presentation.Kind ==
                    SpellPresentationEventKind.CasterFacesTarget)
            {
                // magic.pas:954-961: after SetCreatureFacing, CastSpell
                // starts soundIds[7] for spell 47, soundIds[4] for spell 51
                // and defaultSpellSound otherwise, then flies the bolt
                // (line 964). A spell on the caster's own cell flies
                // nothing, so the sound goes with the step that follows.
                sound = presentation.Spell.ChampionsNumber switch
                {
                    47 => KrynnSoundCommands.Fireball,
                    51 => KrynnSoundCommands.SpellFiftyOne,
                    _ => KrynnSoundCommands.DefaultSpell,
                };
                return;
            }
            if (presentation.Kind ==
                    SpellPresentationEventKind.ProjectileAnimation)
            {
                // magic.pas:964 (and 1147-1153 for each further target):
                // CombatAnimateMovingIcon(..., 4, 30) with picture 18.
                if (presentation.Origin is { } from &&
                    presentation.Destination is { } to)
                {
                    steps.Add(new(
                        presentation.Caster,
                        string.Empty,
                        0,
                        ItemLine: itemLine,
                        Lines: panel.Snapshot(),
                        // The cast's sound from the facing above; a bolt to
                        // a further target starts defaultSpellSound
                        // (magic.pas:1148).
                        SoundCommand: sound ?? KrynnSoundCommands.DefaultSpell,
                        AttackFrameActor: attackFrame,
                        Missile: new(
                            from,
                            to,
                            CombatPresentationCueService.SpellMissilePicture,
                            CombatPresentationCueService.SpellMissileFrameCount,
                            CombatPresentationCueService.SpellMissilePace),
                        SpellLine: spellLine));
                    sound = null;
                }
                return;
            }
            if (presentation.Kind == SpellPresentationEventKind.Burst &&
                presentation.Destination is { } center)
            {
                // magic.pas:1048-1058 (DKK, decision MG-11). CoK has no ice or cloud pictures: the fireballs strew its
                // fire burst (slot 23, as EH-12), Ice Storm and the clouds its sparkles (slot 22).
                var slot = presentation.Spell.Kind is SpellKind.Fireball or SpellKind.Spell64
                    ? CombatIconSlot.DamageFlash
                    : CombatIconSlot.EffectFlash;
                steps.Add(new(
                    presentation.Caster,
                    string.Empty,
                    CombatFireBurst.SecondsFor(presentation.BurstRadius),
                    ItemLine: itemLine,
                    Lines: panel.Snapshot(),
                    SoundCommand: KrynnSoundCommands.Fireball,
                    AttackFrameActor: attackFrame,
                    SpellLine: spellLine,
                    SpellBurst: new(center, presentation.BurstRadius, slot)));
                return;
            }
            if (presentation.Kind !=
                    SpellPresentationEventKind.TargetMessage ||
                presentation.Target is not { } target ||
                presentation.Text is not { } text)
            {
                return;
            }
            var name = Name(target);
            var message = name.Length > 0 &&
                text.StartsWith(name + " ", StringComparison.Ordinal)
                    ? text[(name.Length + 1)..]
                    : text;
            // A taken effect's message goes through PrintNameStringAnim
            // with the effect flash, then ClearMessageWindow
            // (fxengine.pas:1051-1053); the handlers' other messages
            // through PrintCreatureMessage's pause and clear.
            curRow = panel.PrintCreatureMessage(
                CombatMessagePanel.Top,
                name,
                Color(target, inPlay: true),
                message);
            if (presentation.EffectAnimation)
            {
                Step(
                    target,
                    CombatActionMessageBuilder.EffectSeconds(gameDelay),
                    effectAnimation: true);
            }
            else
            {
                Step(target, pause);
            }
            panel.Clear();
        }

        // Side-panel prints, each attached to the step that follows it.
        var prints = new List<(int Step, CombatCreatureInfoEvent Print)>();

        for (var index = 0; index < events.Count; index++)
        {
            switch (events[index])
            {
                case CombatCreatureInfoEvent print:
                    prints.Add((steps.Count, print));
                    break;

                case CombatAttackFrameEvent frame:
                    // cbtacts.pas:910-914: the attack frame, Delay(100).
                    attackFrame = frame.Attacker;
                    Step(frame.Attacker, CombatTiming.AttackFrameSeconds);
                    if (frame.Missile)
                    {
                        // Lines 915-916: AnimateMissile for the fired or
                        // thrown item.
                        Fly(
                            frame,
                            Missiles.Resolve(
                                frame.MissileType,
                                FlightDirection(frame)));
                    }
                    if (frame.PrimaryMissileType is { } primaryType)
                    {
                        // Lines 917-919: AnimateMissile again for a
                        // primary weapon of item type 28 or 29.
                        Fly(
                            frame,
                            Missiles.Resolve(
                                primaryType,
                                FlightDirection(frame)));
                    }
                    break;

                case CombatAttackFrameEndedEvent:
                    // Lines 955-958: back to the normal frame.
                    attackFrame = null;
                    break;

                case CombatMoveStepEvent moveStep:
                    unmoved.Remove(moveStep.Creature);
                    if (steps.Count > 0)
                    {
                        // cbtacts.pas:420-431 CombatMoveCreature after
                        // AttacksOfOpportunity's lines: the icon moves to
                        // the cell it enters, with soundIds[6], and stays
                        // for one frame (no Delay).
                        sound = KrynnSoundCommands.Step;
                        Step(moveStep.Creature, 0, moveStep: moveStep);
                    }
                    // Otherwise nothing was shown before it, and the move's
                    // cue steps the icon and plays the sound as the action
                    // starts (MonoGameCombat PresentAction).
                    break;

                case CombatSoundEvent { Cue: CombatSoundCue.Step }:
                    // Played with the step above, or by the move's cue.
                    break;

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
                    var attackRow = panel.PrintCreatureMessage(
                        CombatMessagePanel.Top,
                        Name(attack.Attacker),
                        Color(attack.Attacker, inPlay: true),
                        MannerText(attack.Manner));
                    panel.WriteName(
                        12,
                        Name(attack.Defender),
                        Color(attack.Defender, inPlay: true));
                    // Lines 315-336: the result in rows 13-16 unless the
                    // defender is Gone (line 334); the next row follows
                    // the cursor, which a skipped result leaves after the
                    // attacker's line (DisplayCreatureName does not move
                    // it).
                    row = (attack.DefenderGone
                        ? attackRow
                        : panel.WriteWindow(13, 16, ResultText(attack))) + 1;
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
                    // Lines 340-342 (and fxengine.pas:1008):
                    // PrintCreatureMessage(defender, 'lost a spell', 12,
                    // True) pauses and clears.
                    curRow = panel.PrintCreatureMessage(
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
                        Downed(down.Creature);
                        index++;
                    }
                    else
                    {
                        // Line 361: PauseOnly.
                        Step(down.Creature, pause);
                    }
                    panel.Clear();
                    break;

                case CombatNonWeaponDamageEvent damage:
                    if (sound is not null)
                    {
                        // A sound started before keeps its own start
                        // (a self-cast spell's, magic.pas:957-961).
                        Step(lastCreature ?? damage.Creature, 0);
                    }
                    // fxengine.pas:1003 PrintNameStringAnim(cr, 0, s)
                    // (charhlp.pas:1257-1287): damageSnd, the message from
                    // row 10 while the creature is in play, the damage
                    // flash once, then PauseOnly. The text stays until
                    // ClearMessageWindow.
                    curRow = panel.PrintCreatureMessage(
                        CombatMessagePanel.Top,
                        Name(damage.Creature),
                        Color(damage.Creature, inPlay: true),
                        CombatNonWeaponDamageService.DamageText(
                            damage.Damage,
                            damage.ElementMask));
                    sound = KrynnSoundCommands.Damage;
                    Step(
                        damage.Creature,
                        CombatActionMessageBuilder.DamageSeconds(gameDelay),
                        damageAnimation: true);
                    break;

                case CombatNonWeaponGoesDownEvent down:
                    // fxengine.pas:1019: at curRow + 1 without a pause; the
                    // CreatureDowned or PauseOnly event after it shows it.
                    curRow = panel.PrintCreatureMessage(
                        curRow + 1,
                        Name(down.Creature),
                        CombatMessagePanel.LightRed,
                        CombatNonWeaponDamageService.GoesDownText(
                            down.Status));
                    lastCreature = down.Creature;
                    break;

                case CombatSpellPresentationEvent spell:
                    SpellStep(spell.Presentation);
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
                    // A message without the effect flag stays on the panel
                    // until a later pause shows it: KillCreature's message
                    // with CreatureDowned and PauseOnly after it
                    // (fxengine.pas:247-258), or "turns undead..."
                    // (cbtacts.pas:690-692).
                    panel.PrintCreatureMessage(
                        CombatMessagePanel.Top,
                        Name(message.Creature),
                        Color(message.Creature, inPlay: true),
                        message.Text);
                    lastCreature = message.Creature;
                    break;

                case CombatFireBurstEvent burst:
                    if (sound is not null)
                    {
                        // A sound already started keeps its own start.
                        Step(burst.Creature, 0);
                    }
                    steps.Add(new(
                        burst.Creature,
                        string.Empty,
                        CombatFireBurst.Seconds,
                        ItemLine: itemLine,
                        Lines: panel.Snapshot(),
                        SoundCommand: KrynnSoundCommands.Fireball,
                        AttackFrameActor: attackFrame,
                        SpellLine: spellLine,
                        FireBurst: burst.Creature));
                    break;

                case CombatCreatureDownedEvent downed:
                    Downed(downed.Creature);
                    break;

                case CombatEffectMessageEvent effectMessage:
                    // fxengine.pas:1051-1053: PrintNameStringAnim with the
                    // effect flash (charhlp.pas:1270-1287), then
                    // ClearMessageWindow.
                    panel.PrintCreatureMessage(
                        CombatMessagePanel.Top,
                        Name(effectMessage.Creature),
                        Color(effectMessage.Creature, inPlay: true),
                        effectMessage.Text);
                    Step(
                        effectMessage.Creature,
                        CombatActionMessageBuilder.EffectSeconds(gameDelay),
                        effectAnimation: true);
                    panel.Clear();
                    break;

                case CombatItemUsedEvent used:
                    // viewchar.pas:783-789: "uses an item" without the
                    // effect flag, "Item:" and PrintItemString's name on
                    // row 23, PauseOnly, then ClearMessageWindow. Row 23
                    // stays through the spell's steps.
                    // SOURCE DEFECT: line 783 passes LightGreen (10) as the
                    // panel row; it lands on row 10, where the messages
                    // start anyway.
                    itemLine = ItemDisplayNameService.Format(used.Item);
                    panel.PrintCreatureMessage(
                        CombatMessagePanel.Top,
                        Name(used.Creature),
                        Color(used.Creature, inPlay: true),
                        "uses an item");
                    Step(used.Creature, pause);
                    panel.Clear();
                    break;

                case CombatItemLineClearedEvent:
                    // magic.pas:984: Border.ClearBox(0, 23, 39, 23).
                    itemLine = null;
                    spellLine = null;
                    break;

                case CombatCreatureRemovedEvent removed:
                    // fxengine.pas:664-665: the message, drawn while the
                    // creature is still in play, with PrintCreatureMessage's
                    // pause and clear; the icon goes after it (670-673).
                    panel.PrintCreatureMessage(
                        CombatMessagePanel.Top,
                        Name(removed.Creature),
                        Color(removed.Creature, inPlay: true),
                        removed.Text);
                    Step(removed.Creature, pause, removed: removed.Creature);
                    panel.Clear();
                    break;

                case CombatPauseEvent:
                    // textrend.pas:514-517 PauseOnly.
                    Step(lastCreature ?? default, pause);
                    break;

                case CombatMessageWindowClearedEvent:
                    panel.Clear();
                    break;

                case CombatBottomLineEvent bottomLine:
                    // charhlp.pas:965-971 PrintBottomLine: row 24 for
                    // PauseOnly, the side panel left as it is.
                    steps.Add(new(
                        lastCreature ?? default,
                        string.Empty,
                        pause,
                        ItemLine: itemLine,
                        Lines: panel.Snapshot(),
                        SoundCommand: sound,
                        AttackFrameActor: attackFrame,
                        BottomLine: bottomLine.Text,
                        SpellLine: spellLine));
                    sound = null;
                    break;
            }
        }
        if (prints.Count > 0 && prints[^1].Step >= steps.Count)
        {
            // A print with nothing after it still shows, for one frame.
            steps.Add(new(
                prints[^1].Print.Info.Creature,
                string.Empty,
                0,
                ItemLine: itemLine,
                Lines: panel.Snapshot(),
                SpellLine: spellLine));
        }
        foreach (var group in prints.GroupBy(print => print.Step))
        {
            steps[group.Key] = steps[group.Key] with
            {
                CreatureInfo = group.Select(print => print.Print).ToArray(),
            };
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
