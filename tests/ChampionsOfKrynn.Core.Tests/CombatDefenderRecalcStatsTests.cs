using ModernGoldBox.Core.Magic;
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
        // EH-3 (user, 2026-12-24), DKK effhndlr.pas:952-964: the cough
        // worsens front and rear by 2 each, with no floor.
        // Armor class 4 recalculates to front 4 and rear 6, so every attack
        // leaves front 6 and rear 8.
        var (session, attacker, defender) = Encounter(baseArmorClass: 4);
        defender.Character.AddEffect(new(KnownEffectIds.Coughing, 0, 0, 0));

        Attack(session, attacker, defender);

        Assert.Equal(6, defender.Character.Runtime.FrontArmorClass);
        Assert.Equal(8, defender.RearArmorClass);

        attacker.AttacksLeft1 = 1;
        attacker.AttacksLeft2 = 0;
        Attack(session, attacker, defender);

        Assert.Equal(6, defender.Character.Runtime.FrontArmorClass);
        Assert.Equal(8, defender.RearArmorClass);
        Assert.False(defender.CanUseItem);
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
        defender.CanUseItem = true;

        var first = Attack(session, attacker, defender).Events.Count(IsCoughMessage);
        attacker.AttacksLeft1 = 1;
        attacker.AttacksLeft2 = 0;
        var second = Attack(session, attacker, defender).Events.Count(IsCoughMessage);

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

    // DECIDED (user, 2026-12-25): Invisibility to Animals takes 4 off an attacker with one of the type bits $45; DQK
    // effects.c:667-673 tested the protected creature's.
    [Theory]
    [InlineData(0x00, 0x04, 1)]
    [InlineData(0x04, 0x00, 0)]
    public void InvisibilityToAnimalsTestsTheAttackersType(int attackerType, int defenderType, int hitsAsOften)
    {
        var (session, attacker, defender) = Encounter(baseArmorClass: 10);
        var plain = Hits(session, attacker, defender);
        attacker.Character.Identity.SetCharacterType((byte)attackerType);
        defender.Character.Identity.SetCharacterType((byte)defenderType);
        defender.Character.AddEffect(new(new EffectId(EffectKind.InvisibleToAnimals), 10, 1, 0));

        var warded = Hits(session, attacker, defender);

        Assert.Equal(hitsAsOften == 1 ? plain : plain - 4, warded);
    }

    // How many of the twenty rolls hit.
    private static int Hits(CombatSession session, CombatantState attacker, CombatantState defender) =>
        Enumerable.Range(2, 18).Count(roll =>
            new CombatAttackCommand(new SequenceRandom(roll)).RollSpellHit(session, attacker, defender));

    private static CombatAttackResult Attack(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender) =>
        new CombatAttackCommand(new SequenceRandom(2, 2))
            .Execute(
                session,
                attacker,
                defender,
                new CombatAttackProfile(1, 1, 2));

    private static (CombatSession Session, CombatantState Attacker, CombatantState Defender)
        Encounter(sbyte baseArmorClass)
    {
        var attacker = Combatant(1, new(1, 1), CombatSide.Player, 10);
        attacker.Character.Abilities[Ability.Dexterity] = new(25, 25);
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
