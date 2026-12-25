using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatTerrainEffectServiceTests
{
    // chargen.pas:305 gives every new character a one-cell icon.
    [Fact]
    public void CloudAffectsANewCharacter()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateCloud(new(9), CombatTerrainKind.StinkingCloud, combatant.Position, 3);

        var result = new CombatTerrainEffectService(new SequenceRandom(20, 3))
            .Resolve(session, combatant, allowCloudEffect: true);

        Assert.True(result.EncounteredCloud);
        Assert.Equal(KnownEffectIds.Coughing, result.EffectApplied);
    }

    [Fact]
    public void CloudSaveAddsCoughingAndRunsCombatHandler()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateCloud(new(9), CombatTerrainKind.StinkingCloud, combatant.Position, 3);
        combatant.Character.Appearance = new()
        {
            IconDimensions = 1,
        };
        combatant.CanCast = true;
        combatant.CanUseItem = true;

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
        Assert.False(combatant.CanUseItem);
        // EH-3 (user, 2026-12-24): 2 worse.
        Assert.Equal(2, combatant.Character.Runtime.FrontArmorClass);
    }

    // EH-2 (user, 2026-12-24), DKK's fxengine.pas:543-548: starting to cough
    // loses the spell being cast; CoK's 528-530 leaves it.
    [Fact]
    public void StartingToCoughLosesTheSpellBeingCast()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateCloud(new(9), CombatTerrainKind.StinkingCloud, combatant.Position, 3);
        var spell = new SpellId(SpellKind.BlessCleric);
        combatant.Character.Spells.SetMemorized(0, spell);
        combatant.QueuedSpell = spell;

        new CombatTerrainEffectService(new SequenceRandom(20, 3))
            .Resolve(session, combatant, allowCloudEffect: true);

        Assert.Null(combatant.QueuedSpell);
        Assert.True(combatant.Character.Spells.Memorized[0]!.Pending);
        Assert.Contains(
            session.TakeEvents(),
            recorded => recorded is CombatSpellLostEvent);
    }

    [Fact]
    public void FailedCloudSaveAddsHelplessAndEndsActions()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateCloud(new(9), CombatTerrainKind.StinkingCloud, combatant.Position, 3);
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
        session.Terrain.CreateCloud(new(9), CombatTerrainKind.StinkingCloud, combatant.Position, 3);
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
        session.Terrain.CreateCloud(new(9), CombatTerrainKind.StinkingCloud, combatant.Position, 3);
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

    // fxengine.pas:1041-1044 AddEffectWithMessage: condition 9 runs
    // first. Inside SpellStinkingCloud (magic.pas:1512) currentSpell is 34,
    // level 2, so a Minor Globe (effhndlr.pas:1402-1405) stops the effect
    // and the creature "is Unaffected" (pause). Rolls: save 20, duration
    // 1d4 3; condition 9 draws nothing.
    [Fact]
    public void MinorGlobeStopsCloudEffectDuringStinkingCloudCast()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateCloud(new(9), CombatTerrainKind.StinkingCloud, combatant.Position, 3);
        combatant.Character.AddEffect(new(KnownEffectIds.MinorGlobe, 0, 1, 0));
        combatant.CanCast = true;
        combatant.CanUseItem = true;
        session.TakeEvents();

        var result = new CombatTerrainEffectService(
            new SequenceRandom(20, 3))
            .Resolve(
                session,
                combatant,
                allowCloudEffect: true,
                currentSpell: new(SpellKind.StinkingCloud));

        Assert.True(result.SavingThrow!.Saved);
        Assert.Null(result.EffectApplied);
        Assert.Null(result.EffectRecipient);
        Assert.False(combatant.Character.HasEffect(KnownEffectIds.Coughing));
        Assert.True(combatant.CanCast);
        Assert.Equal(
            [
                new CombatCreatureMessageEvent(
                    combatant.Character.Identity.Id,
                    "is Unaffected",
                    Pause: true),
            ],
            session.TakeEvents());
    }

    // effhndlr.pas:1404: with currentSpell 0, as CastSpell leaves it
    // (magic.pas:973), a Minor Globe stops nothing, so a cloud entered by
    // moving still makes the creature cough.
    [Fact]
    public void MinorGlobeDoesNotStopCloudEffectOutsideSpell()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateCloud(new(9), CombatTerrainKind.StinkingCloud, combatant.Position, 3);
        combatant.Character.AddEffect(new(KnownEffectIds.MinorGlobe, 0, 1, 0));
        session.TakeEvents();

        var result = new CombatTerrainEffectService(
            new SequenceRandom(20, 3))
            .Resolve(session, combatant, allowCloudEffect: true);

        Assert.Equal(KnownEffectIds.Coughing, result.EffectApplied);
        Assert.Equal(combatant.Character.Identity.Id, result.EffectRecipient);
        Assert.True(combatant.Character.HasEffect(KnownEffectIds.Coughing));
        Assert.Contains(
            new CombatEffectMessageEvent(
                combatant.Character.Identity.Id,
                "starts to cough"),
            session.TakeEvents());
    }

    // fxengine.pas:529-530: the cough handler runs whenever cr holds
    // effect 30, so a cough it already had still runs when condition 9
    // stopped the new one; the old cough is not replaced.
    [Fact]
    public void ExistingCoughRunsHandlerWhenNewCoughIsStopped()
    {
        var (session, combatant) = Encounter();
        session.Terrain.CreateCloud(new(9), CombatTerrainKind.StinkingCloud, combatant.Position, 3);
        combatant.Character.AddEffect(new(KnownEffectIds.MinorGlobe, 0, 1, 0));
        combatant.Character.AddEffect(new(KnownEffectIds.Coughing, 2, 255, 0));
        combatant.CanCast = true;
        combatant.CanUseItem = true;
        session.TakeEvents();

        var result = new CombatTerrainEffectService(
            new SequenceRandom(20, 3))
            .Resolve(
                session,
                combatant,
                allowCloudEffect: true,
                currentSpell: new(SpellKind.StinkingCloud));

        var id = combatant.Character.Identity.Id;
        Assert.Null(result.EffectApplied);
        Assert.Equal(
            2,
            combatant.Character.Effects
                .Single(effect => effect.Id == KnownEffectIds.Coughing)
                .Duration);
        Assert.False(combatant.CanCast);
        Assert.False(combatant.CanUseItem);
        Assert.Equal(
            [
                new CombatCreatureMessageEvent(id, "is Unaffected", Pause: true),
                new CombatCreatureMessageEvent(id, "is coughing", Pause: true),
            ],
            session.TakeEvents());
    }

    // fxengine.pas:1042 and effhndlr.pas:1579-1595: with currentSpell 0
    // the source reads spellTbl[0] (port: a zeroed record, area 0), so a
    // d10 of 1 reflects. AddEffectWithMessage's cr becomes curChar, the
    // cloud's owner (fxengine.pas:534-536), who gets the effect and its
    // message; the creature in the cloud lacks it, so no handler runs
    // (fxengine.pas:539-540). Rolls: save 1, duration 1d4 2, reflect d10 1.
    [Fact]
    public void ReflectedCloudEffectGoesToCloudOwnerWithoutHandler()
    {
        var (session, combatant, owner) = EncounterWithOwner();
        session.Terrain.CreateCloud(owner.Character.Identity.Id, CombatTerrainKind.StinkingCloud, combatant.Position, 3);
        combatant.Character.AddEffect(new(KnownEffectIds.ReflectSpell, 0, 1, 0));
        combatant.Movement = 10;
        session.TakeEvents();

        var result = new CombatTerrainEffectService(
            new SequenceRandom(1, 2, 1))
            .Resolve(session, combatant, allowCloudEffect: true);

        Assert.Equal(KnownEffectIds.Helpless, result.EffectApplied);
        Assert.Equal(owner.Character.Identity.Id, result.EffectRecipient);
        Assert.False(combatant.Character.HasEffect(KnownEffectIds.Helpless));
        Assert.Equal(
            3,
            owner.Character.Effects
                .Single(effect => effect.Id == KnownEffectIds.Helpless)
                .Duration);
        Assert.Equal(10, combatant.Movement);
        Assert.Equal(
            [
                // effhndlr.pas:1584, 1590-1594: the message and the icon
                // flight to the caster precede AddEffectWithMessage's
                // own message (fxengine.pas:1051).
                new CombatCreatureMessageEvent(
                    combatant.Character.Identity.Id,
                    "reflects the spell"),
                new CombatReflectedSpellFlightEvent(
                    combatant.Character.Identity.Id,
                    owner.Character.Identity.Id),
                new CombatEffectMessageEvent(
                    owner.Character.Identity.Id,
                    "chokes and gags from nausea"),
            ],
            session.TakeEvents());
    }

    // effhndlr.pas:1582-1583: Stinking Cloud's area is 9 (gdconsts.pas),
    // neither below 8 nor above 14, so during the cast the d10, the leftmost
    // operand, is still drawn but never turns the effect back.
    [Fact]
    public void StinkingCloudCastIsNeverReflected()
    {
        var (session, combatant, owner) = EncounterWithOwner();
        session.Terrain.CreateCloud(owner.Character.Identity.Id, CombatTerrainKind.StinkingCloud, combatant.Position, 3);
        combatant.Character.AddEffect(new(KnownEffectIds.ReflectSpell, 0, 1, 0));

        var result = new CombatTerrainEffectService(
            new SequenceRandom(1, 1, 2))
            .Resolve(
                session,
                combatant,
                allowCloudEffect: true,
                currentSpell: new(SpellKind.StinkingCloud));

        Assert.Equal(combatant.Character.Identity.Id, result.EffectRecipient);
        Assert.True(combatant.Character.HasEffect(KnownEffectIds.Helpless));
        Assert.False(owner.Character.HasEffect(KnownEffectIds.Helpless));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(0, false)]
    public void CloudSaveReadsCurrentCharacterForProtectionFromEvil(
        sbyte currentAlignment,
        bool saved)
    {
        // fxengine.pas:521 rolls while curChar is the mover or the cloud's
        // caster; EffProtEvil (effhndlr.pas:809-815) adds 2 when that
        // creature is evil.
        var (session, combatant) = Encounter();
        session.Terrain.CreateCloud(new(9), CombatTerrainKind.StinkingCloud, combatant.Position, 3);
        combatant.Character.SavingThrows.Set(0, 12);
        combatant.Character.AddEffect(new(new(EffectKind.ProtectionFromEvil), 0, 1, 0));
        var current = new Character(
            new CharacterIdentity(new(9), "Current", Race.Human,
                CharacterClass.Fighter, 0, currentAlignment),
            new(),
            new());
        var currentCombatant = new CombatantState(current, CombatSide.Enemy, new(8, 8), false);

        var result = new CombatTerrainEffectService(
            new SequenceRandom(10, 3))
            .Resolve(
                session,
                combatant,
                allowCloudEffect: true,
                currentCharacter: currentCombatant);

        Assert.Equal(saved, result.SavingThrow!.Saved);
    }

    private static (
        CombatSession Session,
        CombatantState Combatant,
        CombatantState Owner) EncounterWithOwner()
    {
        var combatant = CreateCombatant(1, new(2, 2), CombatSide.Player, true);
        var owner = CreateCombatant(9, new(8, 8), CombatSide.Enemy, false);
        var session = new CombatSession([combatant, owner], new FixedRandom(1));
        session.Start();
        return (session, combatant, owner);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side,
        bool isPartyMember) =>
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
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Appearance = new()
                {
                    IconDimensions = 1,
                },
            },
            side,
            position,
            isPartyMember);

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
