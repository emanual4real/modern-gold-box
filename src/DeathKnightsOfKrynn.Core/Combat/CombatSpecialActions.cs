using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The shared turn undead and sweep (<see cref="Krynn.Core.Combat.CombatSpecialActions{T}"/>) with DKK's characters, and knights'
/// leadership (cbtacts.pas:UseLeadership, LeadershipRoll 2188).
/// </summary>
/// <param name="finder">Finds the creatures in range.</param>
/// <param name="attacks">Makes the sweep's attacks.</param>
/// <param name="random">The random numbers.</param>
// Unimplemented: the leadership window (Border.DrawWindowFrame, TextRend.DisplayMessageWindow); the pairs are returned to the caller to show.
public sealed class CombatSpecialActions(TargetFinder finder, AttackResolver attacks, IRandom random)
    : Krynn.Core.Combat.CombatSpecialActions<RoundCreature>(finder, random)
{
    private readonly DiceRoller dice = new(random);

    /// <summary>zone0^.columnOffset: columns the zone takes off the turning table's column.</summary>
    public byte ColumnOffset { get; set; }

    protected override int TurnColumn(RoundCreature creature) =>
        TurnUndeadRules.Column(creature.Character, creature.Character.Identity.Deity, ColumnOffset);

    protected override int UndeadLevel(RoundCreature creature) => creature.Character.Combat.LevelUndead;

    protected override void TakeOutOfPlay(RoundCreature creature) => creature.Character.Enabled = false;

    protected override bool MakeAttack(RoundCreature attacker, RoundCreature target) => attacks.MakeAttack(attacker, target, false, null);

    /// <summary>cbtacts.pas:UseLeadership (<see cref="KnightLeadership"/>): the pairs, the first of which the screen announces.</summary>
    public IReadOnlyList<(RoundCreature Leader, RoundCreature Led)> UseLeadership(IReadOnlyList<RoundCreature> creatures) =>
        KnightLeadership.Use(creatures, dice);
}
