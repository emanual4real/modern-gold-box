using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// fxengine.pas:309-342 TriggerEffect: effects 21, 45, 46 and 49 also run from a carrier whose aura reaches the creature: in
/// combat the first carrier in partyHead order whose BuildTargetList (range 6 for Prayer, else 1) holds the creature; outside
/// combat any party carrier.
/// </summary>
public sealed class CombatEffectAuraTests
{
    // partyHead holds the monsters too, so a monster's Silence reaches the party member beside it.
    [Theory]
    [InlineData(CombatSide.Enemy, 2, false)]
    [InlineData(CombatSide.Player, 2, false)]
    [InlineData(CombatSide.Enemy, 3, true)]
    public void ASilenceCarrierOnEitherSideReachesTheCreatureBesideIt(CombatSide side, int carrierX, bool canCast)
    {
        var creature = Combatant(1, CombatSide.Player, new(1, 1));
        var carrier = Combatant(2, side, new(carrierX, 1));
        carrier.Character.AddEffect(new(KnownEffectIds.Silence, 0, 0, 0));
        var fight = Fight(creature, carrier);
        creature.CanCast = true;

        fight.Effects.TriggerEffect(creature, (byte)EffectKind.Silence);

        Assert.Equal(canCast, creature.CanCast);
    }

    [Fact]
    public void APartyAuraReachesAnyMemberOutsideCombat()
    {
        // fxengine.pas:335-336: outside combat any carrier counts.
        var carrier = Combatant(1, CombatSide.Player, new(1, 1));
        var creature = Combatant(2, CombatSide.Player, new(20, 10));
        var party = new Party([carrier.Character, creature.Character]);
        carrier.Character.AddEffect(new(KnownEffectIds.Prayer, 0, 0, 0));

        Assert.Same(party, creature.Character.AuraScope);
        Assert.NotNull(creature.Character.FindTriggerNode(KnownEffectIds.Prayer));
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

    private static ChampionsFight Fight(params CombatantState[] combatants) =>
        new(
            combatants, new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(new BaseItemCatalog([])), new FixedRandom(1), new AttackSounds(1, 2, 3));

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
            side == CombatSide.Player)
        {
            IconSize = 1,
        };

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
