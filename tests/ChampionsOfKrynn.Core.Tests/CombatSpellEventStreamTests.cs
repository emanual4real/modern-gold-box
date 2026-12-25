using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// Spell steps in the ordered combat event stream: fxengine.pas:974-1033
/// InflictNonWeaponDamage (damage, "lost a spell", "Goes Down",
/// CreatureDowned or PauseOnly, ClearMessageWindow), fxengine.pas:1042-1045
/// AddEffectWithMessage's "is Unaffected" and fxengine.pas:706-716
/// RemoveEffectWithMessage's "is Cured".
/// </summary>
public sealed class CombatSpellEventStreamTests
{
    private static readonly CharacterId CasterId = new(1);
    private static readonly CharacterId EnemyId = new(2);

    /// <summary>
    /// fxengine.pas:991-1002 over every elementMask byte: the case on
    /// <c>mask and $F7</c> names Fire (1), Cold (2), Electricity (4) or
    /// Acid ($10); "from Magic" follows when <c>(mask and $08) = mask</c>,
    /// which only masks 0 and 8 satisfy.
    /// </summary>
    [Fact]
    public void DamageTextCoversEveryElementMask()
    {
        for (var mask = 0; mask <= 255; mask++)
        {
            var element = (mask & 0xF7) switch
            {
                0x01 => "from Fire",
                0x02 => "from Cold",
                0x04 => "from Electricity",
                0x10 => "from Acid",
                _ => "",
            };
            var magic = mask is 0 or 8 ? "from Magic" : "";

            Assert.Equal(
                "takes 7 points of damage " + element + magic,
                CombatNonWeaponDamageService.DamageText(7, (byte)mask));
            Assert.Equal(
                "takes 1 point of damage " + element + magic,
                CombatNonWeaponDamageService.DamageText(1, (byte)mask));
        }
    }

    /// <summary>
    /// Lines 991-994 for every Byte damage: "1 point" only for 1, and
    /// Uint8Str's plain decimal otherwise.
    /// </summary>
    [Fact]
    public void DamageTextCoversEveryDamageByte()
    {
        for (var damage = 0; damage <= 255; damage++)
        {
            Assert.Equal(
                damage == 1
                    ? "takes 1 point of damage from Fire"
                    : $"takes {damage} points of damage from Fire",
                CombatNonWeaponDamageService.DamageText((byte)damage, 1));
        }
    }

    /// <summary>Lines 1014-1018 for every status.</summary>
    [Fact]
    public void GoesDownTextCoversEveryStatus()
    {
        foreach (var status in Enum.GetValues<CreatureStatus>())
        {
            Assert.Equal(
                status switch
                {
                    CreatureStatus.Dying => "Goes Down, and is Dying",
                    CreatureStatus.Dead or
                    CreatureStatus.Stoned or
                    CreatureStatus.Gone => "is killed",
                    _ => "Goes Down",
                },
                CombatNonWeaponDamageService.GoesDownText(status));
        }
    }

    /// <summary>
    /// Lines 989-1006 and 1031: a surviving target prints the damage, has
    /// castOk cleared and the window cleared.
    /// </summary>
    [Fact]
    public void SurvivingTargetRecordsDamageThenClear()
    {
        var (session, _, enemy) = Arena();
        enemy.CanCast = true;

        var result = CombatNonWeaponDamageService.Inflict(
            session,
            enemy,
            4,
            0x01);

        Assert.Equal(4, result!.Applied);
        Assert.Equal(6, enemy.Character.CurrentHitPoints);
        Assert.False(enemy.CanCast);
        Assert.Equal(
            [
                new CombatNonWeaponDamageEvent(EnemyId, 4, 0x01),
                new CombatMessageWindowClearedEvent(),
            ],
            session.TakeEvents());
    }

    /// <summary>
    /// Lines 1007-1011: a casting target prints 'lost a spell' after the
    /// damage, loses the spell and its actions end.
    /// </summary>
    [Fact]
    public void CastingTargetLosesTheSpellAfterTheDamage()
    {
        var (session, _, enemy) = Arena();
        enemy.Character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        enemy.QueuedSpell = new(SpellKind.MagicMissile);
        enemy.Movement = 6;
        enemy.Initiative = 5;

        CombatNonWeaponDamageService.Inflict(session, enemy, 2, 0);

        Assert.Null(enemy.QueuedSpell);
        Assert.Equal(0, enemy.Movement);
        Assert.Equal(0, enemy.Initiative);
        Assert.Equal(
            [
                new CombatNonWeaponDamageEvent(EnemyId, 2, 0),
                new CombatSpellLostEvent(EnemyId),
                new CombatMessageWindowClearedEvent(),
            ],
            session.TakeEvents());
    }

    /// <summary>
    /// Lines 1013-1031: a target out of play after InflictDamage prints its
    /// down line with the status of that moment, then CreatureDowned
    /// (cbtmap.pas:516-574) and the clear. Damage equal to the hit points
    /// leaves it Unconscious; 1-9 past them, Dying; 10 or more, Dead
    /// (charhlp.pas InflictDamage).
    /// </summary>
    [Theory]
    [InlineData(10, CreatureStatus.Unconscious)]
    [InlineData(11, CreatureStatus.Dying)]
    [InlineData(19, CreatureStatus.Dying)]
    [InlineData(20, CreatureStatus.Dead)]
    public void DownedTargetRecordsGoesDownThenCreatureDowned(
        byte damage,
        CreatureStatus status)
    {
        var (session, _, enemy) = Arena();

        CombatNonWeaponDamageService.Inflict(session, enemy, damage, 0);

        Assert.False(enemy.IsInPlay);
        Assert.Equal(status, enemy.Character.Status);
        Assert.Equal(
            [
                // The printed damage is currentDamage, not the hit points
                // lost.
                new CombatNonWeaponDamageEvent(EnemyId, damage, 0),
                new CombatNonWeaponGoesDownEvent(EnemyId, status),
                new CombatCreatureDownedEvent(EnemyId),
                new CombatMessageWindowClearedEvent(),
            ],
            session.TakeEvents());
    }

    /// <summary>
    /// Line 990: nothing happens to a creature out of play, and line 989:
    /// nothing for zero damage.
    /// </summary>
    [Fact]
    public void OutOfPlayTargetsAndZeroDamageRecordNothing()
    {
        var (session, _, enemy) = Arena();

        Assert.Null(
            CombatNonWeaponDamageService.Inflict(session, enemy, 0, 0));
        enemy.Character.InPlay = false;
        Assert.Null(
            CombatNonWeaponDamageService.Inflict(session, enemy, 5, 0));

        Assert.Equal(10, enemy.Character.CurrentHitPoints);
        Assert.Empty(session.TakeEvents());
    }

    /// <summary>
    /// magic.pas:1305-1310 SpellMagicMissile through ResolveSpell
    /// (magic.pas:869-870): the cast's own steps come first, then the
    /// target's damage. A caster level of 3 fires (3 + 1) div 2 = 2
    /// missiles, 2d4 + 2 = 4 with every die at 1.
    /// </summary>
    [Fact]
    public void ResolvedDamageFollowsTheCastSteps()
    {
        var (session, _, enemy) = Arena();
        var flight = new SpellPresentationEvent(
            SpellPresentationEventKind.ProjectileAnimation,
            CasterId,
            new(SpellKind.MagicMissile),
            EnemyId,
            Origin: new(1, 1),
            Destination: new(5, 1));

        var result = Dispatch(session, 15, EnemyId, flight);

        var mask = SourceCombatSpellCatalog.Create()
            .Get(new(SpellKind.MagicMissile)).ElementMask;
        Assert.Equal(
            [
                new CombatSpellPresentationEvent(flight),
                new CombatNonWeaponDamageEvent(EnemyId, 4, mask),
                new CombatMessageWindowClearedEvent(),
            ],
            result.Events);
        Assert.Empty(session.TakeEvents());
    }

    /// <summary>
    /// A ResolveSpell kill prints its down line and CreatureDowned in the
    /// spell's own events, before anything that follows it.
    /// </summary>
    [Fact]
    public void ResolvedKillDownsTheTargetInsideTheSpellEvents()
    {
        var (session, _, enemy) = Arena();
        enemy.Character.CurrentHitPoints = 3;

        var result = Dispatch(session, 15, EnemyId);

        Assert.Equal(
            [
                typeof(CombatNonWeaponDamageEvent),
                typeof(CombatNonWeaponGoesDownEvent),
                typeof(CombatCreatureDownedEvent),
                typeof(CombatMessageWindowClearedEvent),
            ],
            result.Events.Select(item => item.GetType()));
        Assert.Equal(
            new CombatNonWeaponGoesDownEvent(EnemyId, CreatureStatus.Dying),
            result.Events[1]);
    }

    /// <summary>
    /// fxengine.pas:1042-1045: a Minor Globe cancels Shield at condition 9
    /// (effhndlr.pas:1402-1406), so 'is Unaffected' prints through
    /// PrintCreatureMessage with its pause and clear.
    /// </summary>
    [Fact]
    public void UnaffectedTargetRecordsAPausedMessage()
    {
        var (session, caster, _) = Arena();
        caster.Character.AddEffect(
            new(KnownEffectIds.MinorGlobe, 9, 3, 0));

        var result = Dispatch(session, 19, CasterId);

        Assert.Equal(
            [new CombatCreatureMessageEvent(CasterId, "is Unaffected", Pause: true)],
            result.Events);
    }

    /// <summary>
    /// magic.pas:1316 SpellShield's 'is shielded' is AddEffectWithMessage's
    /// PrintNameStringAnim (fxengine.pas:1050-1053), still a spell
    /// presentation step, now in the stream.
    /// </summary>
    [Fact]
    public void TakenEffectMessageRidesInTheStream()
    {
        var (session, caster, _) = Arena();

        var result = Dispatch(session, 19, CasterId);

        var message = Assert.IsType<CombatSpellPresentationEvent>(
            Assert.Single(result.Events)).Presentation;
        Assert.Equal("Character 1 is shielded", message.Text);
        Assert.True(message.EffectAnimation);
    }

    /// <summary>
    /// magic.pas:1935 SpellPotionOfSpeed: RemoveEffectWithMessage on a
    /// Slowed target prints 'is Cured' (fxengine.pas:712) with the pause
    /// and clear, and the spell stops.
    /// </summary>
    [Fact]
    public void PotionOfSpeedRecordsIsCured()
    {
        var (session, caster, _) = Arena();
        caster.Character.AddEffect(new(KnownEffectIds.Slowed, 9, 3, 0));

        var result = Dispatch(session, 57, CasterId);

        Assert.False(caster.Character.HasEffect(KnownEffectIds.Slowed));
        Assert.Equal(
            [new CombatCreatureMessageEvent(CasterId, "is Cured", Pause: true)],
            result.Events);
    }

    /// <summary>
    /// magic.pas:1560-1564 SpellCureBlindness: RemoveEffectWithMessage
    /// prints 'is Cured' with the pause (fxengine.pas:712) and removes the
    /// first Blind effect only (lines 710-713); then PrintNameStringAnim
    /// (target, 1, 'can see') flashes the target.
    /// </summary>
    [Fact]
    public void CureBlindnessCuresFirstBlindEffectThenCanSee()
    {
        var (session, _, enemy) = Arena();
        enemy.Character.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        enemy.Character.AddEffect(new(KnownEffectIds.Blind, 0, 2, 0));

        var result = Dispatch(session, 37, EnemyId);

        Assert.Equal(
            [
                new CombatCreatureMessageEvent(EnemyId, "is Cured", Pause: true),
                new CombatEffectMessageEvent(EnemyId, "can see"),
            ],
            result.Events);
        var remaining = Assert.Single(enemy.Character.Effects);
        Assert.Equal(KnownEffectIds.Blind, remaining.Id);
        Assert.Equal(2, remaining.Strength);
        Assert.Equal(1, result.AmountApplied);
    }

    /// <summary>
    /// magic.pas:1562: RemoveEffectWithMessage returns False on a target
    /// that is not blind, so neither message prints.
    /// </summary>
    [Fact]
    public void CureBlindnessOnSightedTargetRecordsNothing()
    {
        var (session, caster, _) = Arena();

        var result = Dispatch(session, 37, CasterId);

        Assert.Empty(result.Events);
        Assert.Equal(0, result.AmountApplied);
        Assert.Empty(caster.Character.Effects);
    }

    /// <summary>
    /// magic.pas:1713-1714 SpellRemoveCurse: RemoveEffectWithMessage prints
    /// 'is Cured' with the pause (fxengine.pas:712) and removes the first
    /// Cursed effect only; then 'is un-cursed' flashes the target. The
    /// item list is not touched (line 1715 else).
    /// </summary>
    [Theory]
    [InlineData(43)]
    [InlineData(89)]
    [InlineData(104)]
    public void RemoveCurseCuresFirstCurseEffectThenUnCursed(byte spell)
    {
        var (session, _, enemy) = Arena();
        enemy.Character.AddEffect(new(KnownEffectIds.Cursed, 0, 1, 0));
        enemy.Character.AddEffect(new(KnownEffectIds.Cursed, 0, 2, 0));
        var item = CursedItem(1);
        enemy.Character.AddItem(item);

        var result = Dispatch(session, spell, EnemyId);

        Assert.Equal(
            [
                new CombatCreatureMessageEvent(EnemyId, "is Cured", Pause: true),
                new CombatEffectMessageEvent(EnemyId, "is un-cursed"),
            ],
            result.Events);
        var remaining = Assert.Single(enemy.Character.Effects);
        Assert.Equal(2, remaining.Strength);
        Assert.True(item.Equipped);
        Assert.Equal(1, result.AmountApplied);
    }

    /// <summary>
    /// magic.pas:1716-1731: with no Cursed effect the first item with
    /// cursed &lt;&gt; 0 in list order, equipped or not, is unequipped and
    /// 'has an item un-cursed' flashes the target; no 'is Cured'.
    /// </summary>
    [Fact]
    public void RemoveCurseUnequipsFirstCursedItemThenHasAnItemUnCursed()
    {
        var (session, _, enemy) = Arena();
        var plain = new Item(
            new(1),
            "Plain item",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        };
        var first = CursedItem(2);
        first.Equipped = false;
        var second = CursedItem(3);
        enemy.Character.AddItem(plain);
        enemy.Character.AddItem(first);
        enemy.Character.AddItem(second);

        var result = Dispatch(session, 43, EnemyId);

        Assert.Equal(
            [new CombatEffectMessageEvent(EnemyId, "has an item un-cursed")],
            result.Events);
        Assert.True(plain.Equipped);
        Assert.False(first.Equipped);
        Assert.True(second.Equipped);
        Assert.Equal(1, result.AmountApplied);
    }

    /// <summary>
    /// magic.pas:1713-1731: neither a Cursed effect nor a cursed item, so
    /// nothing prints.
    /// </summary>
    [Fact]
    public void RemoveCurseOnUncursedTargetRecordsNothing()
    {
        var (session, caster, _) = Arena();

        var result = Dispatch(session, 89, CasterId);

        Assert.Empty(result.Events);
        Assert.Equal(0, result.AmountApplied);
        Assert.Empty(caster.Character.Effects);
    }

    private static Item CursedItem(int id) =>
        new(
            new(id),
            $"Cursed item {id}",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Cursed = true,
            Equipped = true,
        };

    /// <summary>
    /// magic.pas:1279 SpellEnlarge prints a lowercase 'is unaffected'
    /// through PrintCreatureMessage(tgt, msg, 10, True) when the new
    /// Strength is no better: a base Strength of 19 is above the level-3
    /// 18/51.
    /// </summary>
    [Fact]
    public void EnlargeOnAStrongerTargetPrintsLowercaseUnaffected()
    {
        var (session, caster, _) = Arena();
        caster.Character.Abilities[Ability.Strength] = new(19, 19);

        var result = Dispatch(session, 12, CasterId);

        Assert.Equal(
            [new CombatCreatureMessageEvent(CasterId, "is unaffected", Pause: true)],
            result.Events);
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        byte spell,
        CharacterId target,
        params SpellPresentationEvent[] castEvents)
    {
        var cast = new CombatSpellCastOutcome(
            SpellId.FromChampions(spell),
            CasterId,
            target,
            Delayed: false,
            Completed: true,
            PresentationEvents: castEvents);
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                new FixedRandom(1))
            .Dispatch(session, cast);
    }

    private static (
        CombatSession Session,
        CombatantState Caster,
        CombatantState Enemy) Arena()
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var enemy = Combatant(2, CombatSide.Enemy, new(5, 1));
        var session = new CombatSession(
            [caster, enemy],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        Assert.Empty(session.TakeEvents());
        return (session, caster, enemy);
    }

    private static CombatantState Combatant(
        int id,
        CombatSide side,
        CombatPosition position) =>
        new(
            Character(id),
            side,
            position,
            side == CombatSide.Player);

    /// <summary>
    /// A cleric 1 / mage 3: caster level 3 for mage spells.
    /// </summary>
    private static Character Character(int id)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Character {id}",
                Race.Human,
                CharacterClass.ClericFighterMage,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel((int)CharacterClass.Cleric, 1);
        character.Progression.SetClassLevel((int)CharacterClass.Mage, 3);
        return character;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
