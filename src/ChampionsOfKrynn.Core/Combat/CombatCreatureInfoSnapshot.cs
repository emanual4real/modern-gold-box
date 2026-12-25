using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// What charhlp.pas:606-641 CombatPrintCreatureInfo reads from a creature
/// when it prints the combat side panel, captured at that moment: the panel
/// keeps showing it until the next print.
/// </summary>
/// <param name="ArmorClass">The stored, 60-based armor class (acCur[0]);
/// PrintArmorClass shows 60 minus it.</param>
/// <param name="Casting">A spell is being cast (combatAddr^.spellCast &gt;
/// 0).</param>
public sealed record CombatCreatureInfoSnapshot(
    CharacterId Creature,
    CombatSide Side,
    byte HitPoints,
    byte MaximumHitPoints,
    int ArmorClass,
    bool InPlay,
    CreatureStatus Status,
    bool Helpless,
    bool Casting)
{
    private const int ArmorClassOffset = 60;

    /// <summary>A level can be trained; colours the name.</summary>
    public bool ReadyToTrain { get; init; }

    /// <summary>Silence is blocking casting and item use.</summary>
    /// <remarks>
    /// DECIDED: user override (2026-12-21): the panel shows "(Silenced)"
    /// (charhlp.pas:629-637 shows no silence), only while the creature is
    /// blocked, which Death Knights of Krynn applies at its turn start
    /// (effhndlr.pas:846-863) until the round ends.
    /// </remarks>
    public bool Silenced { get; init; }

    public static CombatCreatureInfoSnapshot Capture(CombatantState creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var character = creature.Character;
        return new(
            character.Identity.Id,
            creature.Side,
            character.CurrentHitPoints,
            character.MaximumHitPoints,
            // The port keeps armor class decoded (60 - acCur[0],
            // CharacterRecordMapper.DecodeArmorClass); the panel reads the
            // stored value, so encode it back.
            ArmorClassOffset - creature.FrontArmorClass,
            character.InPlay,
            character.Status,
            // charhlp.pas IsHelpless: the four helplessness effects.
            character.IsHelpless(),
            creature.QueuedSpell is not null)
        {
            ReadyToTrain = CharacterTrainingService.IsReadyToTrain(character),
            Silenced = creature.IsInPlay && creature.SilenceBlocked,
        };
    }
}
