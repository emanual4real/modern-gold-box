using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// cbtacts.pas:816-817 RollAttacks and magic.pas:858-859 ResolveSpell run
/// CharHlp.RecalcStats on the defender, then its condition 11 handlers,
/// before its armor class is read.
/// </summary>
public sealed class CombatDefenderRecalcStatsTests
{
    [Fact]
    public void AttackRecalculatesTheDefenderBeforeTheSwings()
    {
        // charhlp.pas:731-738: with no armor acCur[0] is 60 - acBase plus
        // the Dexterity adjustment (0 here) and acCur[1] is that less 2,
        // so armor class 10 has a rear armor class of 12.
        var (session, attacker, defender) = Encounter(baseArmorClass: 10);
        defender.Character.Runtime.FrontArmorClass = -10;
        defender.RearArmorClass = -10;

        Attack(session, attacker, defender);

        Assert.Equal(10, defender.Character.Runtime.FrontArmorClass);
        Assert.Equal(12, defender.RearArmorClass);
    }

    [Fact]
    public void CoughingDefenderIsRecalculatedBeforeEachCough()
    {
        // effhndlr.pas:1026-1031 at condition 11: RecalcStats, then a
        // stored acCur[1] above 52 drops by 2 (else becomes 50) and acCur[0]
        // takes it. Armor class 4 recalculates to rear 6 (stored 54), so
        // the cough leaves both at 8 (stored 52) on every attack.
        var (session, attacker, defender) = Encounter(baseArmorClass: 4);
        defender.Character.AddEffect(new(KnownEffectIds.Coughing, 0, 0, 0));

        Attack(session, attacker, defender);

        Assert.Equal(8, defender.Character.Runtime.FrontArmorClass);
        Assert.Equal(8, defender.RearArmorClass);

        attacker.ResetAttacks(1, primaryHalfAttackRate: 2, secondaryHalfAttackRate: 0);
        Attack(session, attacker, defender);

        Assert.Equal(8, defender.Character.Runtime.FrontArmorClass);
        Assert.Equal(8, defender.RearArmorClass);
        Assert.False(defender.ItemUseAllowed);
        Assert.False(defender.CanCast);
    }

    [Fact]
    public void CoughingDefenderPrintsItsMessageOnlyOnTheFirstAttack()
    {
        // effhndlr.pas:1022-1024 prints 'is coughing' (color 10, pause)
        // only while itemUseAllowed is nonzero, and line 1025 clears it, so
        // the second attack's condition 11 prints nothing.
        var (session, attacker, defender) = Encounter(baseArmorClass: 4);
        defender.Character.AddEffect(new(KnownEffectIds.Coughing, 0, 0, 0));
        defender.ItemUseAllowed = true;

        Attack(session, attacker, defender);
        var first = session.TakeEvents().Count(IsCoughMessage);
        attacker.ResetAttacks(1, primaryHalfAttackRate: 2, secondaryHalfAttackRate: 0);
        Attack(session, attacker, defender);
        var second = session.TakeEvents().Count(IsCoughMessage);

        Assert.Equal(1, first);
        Assert.Equal(0, second);
    }

    private static bool IsCoughMessage(CombatEvent evt) =>
        evt is CombatCreatureMessageEvent
        {
            Text: "is coughing",
            Pause: true,
        };

    [Fact]
    public void TouchSpellRecalculatesTheTarget()
    {
        // magic.pas:857-859: a range-255 spell recalculates the target
        // before AttackRoll reads its acCur[0].
        var (session, attacker, defender) = Encounter(baseArmorClass: 10);
        defender.Character.Runtime.FrontArmorClass = -10;

        _ = new CombatAttackCommand(new SequenceRandom(10))
            .RollSpellHit(session, attacker, defender);

        Assert.Equal(10, defender.Character.Runtime.FrontArmorClass);
    }

    private static void Attack(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender) =>
        _ = new CombatAttackCommand(new SequenceRandom(2, 2))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 2));

    private static (CombatSession Session, CombatantState Attacker, CombatantState Defender)
        Encounter(sbyte baseArmorClass)
    {
        var attacker = Combatant(1, new(1, 1), CombatSide.Player, 10);
        attacker.InitiativeModifier = 5;
        var defender = Combatant(2, new(2, 1), CombatSide.Enemy, 100, baseArmorClass);
        var session = new CombatSession(
            [attacker, defender],
            new SequenceRandom(1, 1, 1, 1),
            readiedItemQuery: new(new BaseItemCatalog([])));
        session.Start();
        session.BeginRound();
        return (session, attacker, defender);
    }

    private static CombatantState Combatant(
        int id,
        CombatPosition position,
        CombatSide side,
        byte hitPoints,
        sbyte baseArmorClass = 10) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = hitPoints,
                MaximumHitPoints = hitPoints,
                Progression = new()
                {
                    BaseThac0 = 40,
                    BaseArmorClass = baseArmorClass,
                    MovementBase = 12,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(
                index < values.Length ? values[index++] : minimumInclusive,
                minimumInclusive,
                maximumInclusive);
    }
}
