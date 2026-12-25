using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// One timed combat presentation step, held for
/// <paramref name="Seconds"/>.
/// </summary>
/// <param name="Creature">The creature named on panel row 10 when
/// <paramref name="Lines"/> is null (charhlp.pas:973-994
/// PrintCreatureMessage).</param>
/// <param name="Message">The message below the name when
/// <paramref name="Lines"/> is null.</param>
/// <param name="ItemLine">The item name printed after "Item:" on row 23
/// while an item is used.</param>
/// <param name="EffectAnimation">Plays the icon-slot 22 flash over the
/// creature (PrintNameStringAnim, lines 1245-1288).</param>
/// <param name="DamageAnimation">Plays the icon-slot 23 damage flash over
/// the creature once (PrintNameStringAnim with effect 0, charhlp.pas:
/// 1260-1287), then holds for PauseOnly.</param>
/// <param name="Lines">The whole message panel to draw instead of the
/// name and message.</param>
/// <param name="SoundCommand">A sound command started with the
/// step.</param>
/// <param name="DownedCreature">A creature whose CreatureDowned skull
/// flash plays during the step.</param>
/// <param name="BottomLine">Row 24 text shown during the step
/// (charhlp.pas PrintBottomLine).</param>
/// <param name="AttackFrameActor">A creature drawn in its attack frame
/// during the step (MakeAttack, cbtacts.pas:912-957).</param>
/// <param name="Missile">A moving icon flown during the step; the step
/// lasts as long as its flight.</param>
/// <param name="CreatureInfo">Side-panel prints made as the step starts
/// (CombatPrintCreatureInfo), in order.</param>
/// <param name="MoveStep">A step that comes after earlier steps of the
/// same move (cbtacts.pas:391-431 CombatMoveCreature after
/// AttacksOfOpportunity): until this step starts, the mover is drawn on
/// the cell it leaves.</param>
/// <param name="RemovedCreature">A creature put out of play
/// (PutOutOfPlayWithStatus): the view centres on it as the step starts,
/// its icon stays drawn through the step and is erased after it.</param>
/// <param name="SpellLine">The spell name printed after "Spell:" on row
/// 23 (magic.pas:2609-2610 PrintCastSpellMsg), from the cast line until
/// CastSpell clears the row.</param>
public sealed record CombatMessageStep(
    CharacterId Creature,
    string Message,
    double Seconds,
    string? ItemLine = null,
    bool EffectAnimation = false,
    IReadOnlyList<CombatPanelLine>? Lines = null,
    ushort? SoundCommand = null,
    CharacterId? DownedCreature = null,
    string? BottomLine = null,
    CharacterId? AttackFrameActor = null,
    CombatMissileFlight? Missile = null,
    IReadOnlyList<CombatCreatureInfoEvent>? CreatureInfo = null,
    CharacterId? RemovedCreature = null,
    bool DamageAnimation = false,
    CombatMoveStepEvent? MoveStep = null,
    string? SpellLine = null,
    CharacterId? FireBurst = null,
    CombatSpellBurstCue? SpellBurst = null);
