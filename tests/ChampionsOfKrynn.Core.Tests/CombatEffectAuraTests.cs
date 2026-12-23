using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// fxengine.pas:309-342 TriggerEffect: effects 21, 45, 46 and 49 also run
/// from a carrier whose aura reaches the creature: in combat the first
/// carrier in partyHead order whose BuildTargetList (range 6 for Prayer,
/// else 1) holds the creature; outside combat any party carrier. The
/// handler gets the carrier's node.
/// </summary>
public sealed class CombatEffectAuraTests
{
    private static readonly EffectId ProtectionFromEvilAura = new(EffectKind.ProtectionFromEvilRadius);
    private static readonly EffectId SilenceAura = KnownEffectIds.Silence;

    [Theory]
    [InlineData(7, -1)]
    [InlineData(8, 0)]
    public void PrayerAuraReachesSixCellsWithTheCarriersSide(
        int enemyX,
        int expected)
    {
        // effhndlr.pas:1296-1305: the carrier's node has side bit $10 = 0;
        // the enemy is hostile 1, so it loses 1.
        var carrier = Combatant(1, CombatSide.Player, new(1, 1));
        var enemy = Combatant(2, CombatSide.Enemy, new(enemyX, 1));
        enemy.Character.Runtime.Hostile = 1;
        carrier.Character.AddEffect(new(KnownEffectIds.Prayer, 0, 0, 0));
        _ = Session(carrier, enemy);

        var modifier = CombatEffectConditionService
            .ApplyAttackerAttackRollCondition(
                enemy.Character,
                carrier.Character);

        Assert.Equal(expected, modifier);
    }

    [Fact]
    public void PrayerAuraGivesAlliesTheBonus()
    {
        var carrier = Combatant(1, CombatSide.Player, new(1, 1));
        var ally = Combatant(2, CombatSide.Player, new(3, 1));
        var enemy = Combatant(3, CombatSide.Enemy, new(4, 1));
        carrier.Character.AddEffect(new(KnownEffectIds.Prayer, 0, 0, 0));
        _ = Session(carrier, ally, enemy);

        Assert.Equal(
            1,
            CombatEffectConditionService.ApplyAttackerAttackRollCondition(
                ally.Character,
                enemy.Character));
    }

    [Fact]
    public void FirstInRangeCarrierInCombatantOrderSuppliesTheNode()
    {
        // fxengine.pas:324-338: a carrier out of range is passed over; the
        // first carrier that reaches the creature stops the search.
        var far = Combatant(1, CombatSide.Player, new(20, 10));
        var near = Combatant(2, CombatSide.Enemy, new(2, 1));
        var later = Combatant(3, CombatSide.Player, new(3, 2));
        var creature = Combatant(4, CombatSide.Player, new(1, 1));
        far.Character.AddEffect(new(KnownEffectIds.Prayer, 0, 0, 0));
        near.Character.AddEffect(new(KnownEffectIds.Prayer, 0, 0x10, 0));
        later.Character.AddEffect(new(KnownEffectIds.Prayer, 0, 0, 0));
        _ = Session(far, near, later, creature);

        Assert.Equal(
            0x10,
            creature.Character.FindTriggerNode(KnownEffectIds.Prayer)!
                .Strength);
    }

    [Fact]
    public void OwnNodeWinsOverAura()
    {
        var carrier = Combatant(1, CombatSide.Player, new(1, 1));
        var creature = Combatant(2, CombatSide.Player, new(2, 1));
        carrier.Character.AddEffect(new(KnownEffectIds.Prayer, 0, 0x10, 0));
        creature.Character.AddEffect(new(KnownEffectIds.Prayer, 0, 0, 0));
        _ = Session(carrier, creature);

        Assert.Equal(
            0,
            creature.Character.FindTriggerNode(KnownEffectIds.Prayer)!
                .Strength);
    }

    [Fact]
    public void OutOfPlayCarrierOrCreatureHasNoAura()
    {
        // combatst.pas:776, cbtmap.pas:566: icon size 0 builds no list and
        // is never listed.
        var carrier = Combatant(1, CombatSide.Player, new(1, 1));
        var creature = Combatant(2, CombatSide.Player, new(2, 1));
        carrier.Character.AddEffect(new(KnownEffectIds.Prayer, 0, 0, 0));
        _ = Session(carrier, creature);

        carrier.Character.InPlay = false;
        Assert.Null(
            creature.Character.FindTriggerNode(KnownEffectIds.Prayer));
        carrier.Character.InPlay = true;
        creature.Character.InPlay = false;
        Assert.Null(
            creature.Character.FindTriggerNode(KnownEffectIds.Prayer));
    }

    [Fact]
    public void OnlyTheFourAuraEffectsSearchCarriers()
    {
        var carrier = Combatant(1, CombatSide.Player, new(1, 1));
        var creature = Combatant(2, CombatSide.Player, new(2, 1));
        carrier.Character.AddEffect(new(KnownEffectIds.Bless, 0, 0, 0));
        _ = Session(carrier, creature);

        Assert.Null(
            creature.Character.FindTriggerNode(KnownEffectIds.Bless));
    }

    [Theory]
    [InlineData(2, 12)]
    [InlineData(3, 10)]
    public void ProtectionFromEvilAuraAddsToAdjacentSaves(
        int creatureX,
        int expected)
    {
        // effhndlr.pas:809-816 against an evil (alignment 2) opponent;
        // range 1 for effect 45 (fxengine.pas:330).
        var carrier = Combatant(1, CombatSide.Player, new(1, 1));
        var creature = Combatant(2, CombatSide.Player, new(creatureX, 1));
        var evil = Combatant(3, CombatSide.Enemy, new(10, 10), alignment: 2);
        carrier.Character.AddEffect(new(ProtectionFromEvilAura, 0, 0, 0));
        _ = Session(carrier, creature, evil);

        var adjusted = new SavingThrowConditionService().Apply(
            creature.Character,
            10,
            saveType: 4,
            opposingCharacter: evil.Character);

        Assert.Equal(expected, adjusted);
    }

    [Fact]
    public void SilenceAuraRunsOnAdjacentCreatureAtTurnStart()
    {
        var carrier = Combatant(1, CombatSide.Enemy, new(2, 1));
        var creature = Combatant(2, CombatSide.Player, new(1, 1));
        carrier.Character.AddEffect(new(SilenceAura, 0, 0, 0));
        var session = Session(carrier, creature);
        creature.ItemUseAllowed = true;
        creature.CanCast = true;

        var result = new CombatEffectConditionService(new FixedRandom(1))
            .Dispatch(session, creature, 15);

        Assert.Equal([SilenceAura], result.Applied);
        Assert.False(creature.ItemUseAllowed);
        Assert.False(creature.CanCast);
    }

    [Fact]
    public void PartyAuraReachesAnyMemberOutsideCombatAndReturnsAfterIt()
    {
        // fxengine.pas:335-336: outside combat any carrier counts.
        var carrier = Combatant(1, CombatSide.Player, new(1, 1));
        var creature = Combatant(2, CombatSide.Player, new(20, 10));
        var party = new Party([carrier.Character, creature.Character]);
        carrier.Character.AddEffect(new(KnownEffectIds.Prayer, 0, 0, 0));

        Assert.Same(party, creature.Character.AuraScope);
        Assert.NotNull(
            creature.Character.FindTriggerNode(KnownEffectIds.Prayer));

        var session = Session(carrier, creature);
        Assert.Null(
            creature.Character.FindTriggerNode(KnownEffectIds.Prayer));

        session.End();
        Assert.Same(party, creature.Character.AuraScope);
    }

    [Fact]
    public void LeavingThePartyClearsItsScope()
    {
        var first = Combatant(1, CombatSide.Player, new(1, 1)).Character;
        var second = Combatant(2, CombatSide.Player, new(2, 1)).Character;
        var party = new Party([first, second]);

        Assert.True(party.RemoveAt(1));

        Assert.Null(second.AuraScope);
        Assert.Same(party, first.AuraScope);
    }

    private static CombatSession Session(params CombatantState[] combatants)
    {
        var session = new CombatSession(combatants, new FixedRandom(1));
        session.Start();
        return session;
    }

    private static CombatantState Combatant(
        int id,
        CombatSide side,
        CombatPosition position,
        sbyte alignment = 0) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    alignment),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Appearance = new()
                {
                    IconDimensions = 1,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
