using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatTerrainEffectServiceTests
{
    [Fact]
    public void CloudSaveAddsCoughingAndRunsCombatHandler()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateStinkingCloud(
            new(9),
            1,
            combatant.Position);
        combatant.Character.Appearance = new()
        {
            IconDimensions = 1,
        };
        combatant.CanCast = true;
        combatant.ItemUseAllowed = true;

        var result = new CombatTerrainEffectService(
            new SequenceRandom(20, 3))
            .Resolve(
                session,
                combatant,
                allowCloudEffect: true);

        Assert.True(result.EncounteredCloud);
        Assert.Equal(new CharacterId(9), result.CloudOwner);
        Assert.True(result.SavingThrow!.Saved);
        Assert.Equal(KnownEffectIds.Coughing, result.EffectApplied);
        Assert.Equal(4, Assert.Single(combatant.Character.Effects).Duration);
        Assert.False(combatant.CanCast);
        Assert.False(combatant.ItemUseAllowed);
        Assert.Equal(50, combatant.Character.Runtime.FrontArmorClass);
    }

    [Fact]
    public void FailedCloudSaveAddsHelplessAndEndsActions()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateStinkingCloud(
            new(9),
            1,
            combatant.Position);
        combatant.Character.Appearance = new()
        {
            IconDimensions = 1,
        };
        combatant.Movement = 10;
        combatant.Guarding = true;

        var result = new CombatTerrainEffectService(
            new SequenceRandom(1, 2))
            .Resolve(
                session,
                combatant,
                allowCloudEffect: true);

        Assert.False(result.SavingThrow!.Saved);
        Assert.Equal(KnownEffectIds.Helpless, result.EffectApplied);
        Assert.Equal(3, Assert.Single(combatant.Character.Effects).Duration);
        Assert.Equal(0, combatant.Movement);
        Assert.False(combatant.Guarding);
    }

    [Fact]
    public void CloudExemptsUndeadHelplessAndImmunePoisonEffects()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateStinkingCloud(
            new(9),
            1,
            combatant.Position);
        combatant.Character.Appearance = new()
        {
            IconDimensions = 1,
        };
        combatant.UndeadLevel = 1;
        var service = new CombatTerrainEffectService(
            new FixedRandom(1));

        var undead = service.Resolve(
            session,
            combatant,
            allowCloudEffect: true);
        Assert.Null(undead.SavingThrow);
        Assert.Null(undead.EffectApplied);

        combatant.UndeadLevel = 0;
        combatant.Character.AddEffect(new(
            KnownEffectIds.ImmuneParalysisPoison,
            0,
            1,
            0));
        var immune = service.Resolve(
            session,
            combatant,
            allowCloudEffect: true);
        Assert.Null(immune.SavingThrow);
        Assert.Null(immune.EffectApplied);
    }

    [Fact]
    public void AcidPoolAlwaysInflictsSourceD6()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateAcidPool(
            combatant.Character.Identity.Id,
            0,
            combatant.Position);

        var result = new CombatTerrainEffectService(
            new FixedRandom(3))
            .Resolve(
                session,
                combatant,
                allowCloudEffect: false);

        Assert.True(result.EncounteredAcidPool);
        Assert.Equal(3, result.DamageRolled);
        Assert.Equal(3, result.DamageApplied);
        Assert.Equal(7, combatant.Character.CurrentHitPoints);
        Assert.Null(result.SavingThrow);
    }

    [Fact]
    public void RoundEndUsesNoCloudFlagButStillAppliesAcid()
    {
        var (session, combatant) = Encounter(new FixedRandom(3));
        combatant.Character.Appearance = new()
        {
            IconDimensions = 2,
        };
        session.Terrain.CreateStinkingCloud(
            new(9),
            1,
            combatant.Position);
        session.Terrain.CreateAcidPool(
            combatant.Character.Identity.Id,
            0,
            combatant.Position);
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }

        var terrain = Assert.Single(
            session.EndRound().TerrainEffects!,
            result =>
                result.Character ==
                combatant.Character.Identity.Id);

        Assert.True(terrain.EncounteredCloud);
        Assert.Equal(new CharacterId(9), terrain.CloudOwner);
        Assert.Null(terrain.SavingThrow);
        Assert.Null(terrain.EffectApplied);
        Assert.True(terrain.EncounteredAcidPool);
        Assert.Equal(3, terrain.DamageRolled);
    }

    // fxengine.pas:542-543 deals the acid through InflictNonWeaponDamage:
    // the damage line (lines 991-1003, mask 0 in the port) and
    // ClearMessageWindow (line 1031).
    [Fact]
    public void AcidPoolRecordsNonWeaponDamageEvents()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateAcidPool(
            combatant.Character.Identity.Id,
            0,
            combatant.Position);
        session.TakeEvents();

        new CombatTerrainEffectService(new FixedRandom(3))
            .Resolve(session, combatant, allowCloudEffect: false);

        Assert.Equal(
            [
                new CombatNonWeaponDamageEvent(
                    combatant.Character.Identity.Id,
                    3,
                    0),
                new CombatMessageWindowClearedEvent(),
            ],
            session.TakeEvents());
    }

    // fxengine.pas:1013-1031: acid that takes the creature out of play
    // prints "Goes Down" before CreatureDowned, then clears the window.
    [Fact]
    public void AcidPoolThatDownsRecordsGoesDownBeforeCreatureDowned()
    {
        var (session, combatant) = Encounter();
        combatant.Character.CurrentHitPoints = 3;
        session.Terrain.CreateAcidPool(
            combatant.Character.Identity.Id,
            0,
            combatant.Position);
        session.TakeEvents();

        new CombatTerrainEffectService(new FixedRandom(3))
            .Resolve(session, combatant, allowCloudEffect: false);

        var id = combatant.Character.Identity.Id;
        Assert.False(combatant.IsInPlay);
        Assert.Equal(
            [
                new CombatNonWeaponDamageEvent(id, 3, 0),
                new CombatNonWeaponGoesDownEvent(
                    id,
                    combatant.Character.Status),
                new CombatCreatureDownedEvent(id),
                new CombatMessageWindowClearedEvent(),
            ],
            session.TakeEvents());
    }

    private static (CombatSession Session, CombatantState Combatant)
        Encounter(IRandom? random = null)
    {
        var combatant = new CombatantState(
            new Character(
                new CharacterIdentity(
                    new(1),
                    "Combatant",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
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
            CombatSide.Player,
            new(2, 2),
            true);
        var session = new CombatSession(
            [combatant],
            random ?? new FixedRandom(1));
        session.Start();
        return (session, combatant);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                values[index++],
                minimumInclusive,
                maximumInclusive);
    }
}
