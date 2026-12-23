using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1602-1698 SpellDispelMagic (spells 41 and 46) in combat.
/// </summary>
public sealed class CombatDispelMagicTests
{
    private static readonly CharacterId CasterId = new(1);
    private static readonly CharacterId EnemyId = new(2);
    private static readonly CharacterId OtherId = new(3);
    private static readonly CombatPosition CloudCell = new(10, 10);

    /// <summary>
    /// spellTbl[41] and [46] (gdconsts.pas:726-728, 741-743): cast time 4
    /// and 3, range base 6 and 12.
    /// </summary>
    [Theory]
    [InlineData(41, 4, 6)]
    [InlineData(46, 3, 12)]
    public void CatalogHasDispelMagicProfiles(byte spell, byte castTime, byte range)
    {
        var profile = SourceCombatSpellCatalog.Create().Get(SpellId.FromChampions(spell));

        Assert.Equal(CombatSpellTargetMode.DispelMagic, profile.TargetMode);
        Assert.Equal(castTime, profile.CastTime);
        Assert.Equal(range, profile.Range);
    }

    /// <summary>
    /// magic.pas:1638-1656: each effect with strength below 255 rolls
    /// d100 against 50 + 5 per caster level above strength and $0F, or
    /// 50 - 2 per level below; strength 255 draws no roll. Spell 46 is a
    /// magic-user spell, caster level 3. 'is affected' flashes once.
    /// </summary>
    [Fact]
    public void RemovesTimedEffectsThatRollWithinTheirChance()
    {
        var (session, _, enemy, _) = Arena();
        var equalLevel = new ActiveEffect(new(EffectKind.ResistCold), 5, 0x13, 0);
        var permanent = new ActiveEffect(new(EffectKind.Charm), 0, 255, 0);
        var higherLevel = new ActiveEffect(new(EffectKind.Enlarge), 5, 0x05, 0);
        var lowerLevel = new ActiveEffect(new(EffectKind.ReviveAsMad), 5, 0x01, 0);
        enemy.Character.AddEffect(equalLevel);
        enemy.Character.AddEffect(permanent);
        enemy.Character.AddEffect(higherLevel);
        enemy.Character.AddEffect(lowerLevel);
        // Chances: level 3 = 50, level 5 = 46, level 1 = 60.
        var random = new SequenceRandom(50, 47, 60);

        var result = Dispatch(session, random, 46, [EnemyId], enemy.Position);

        Assert.Equal(
            [new CombatEffectMessageEvent(EnemyId, "is affected")],
            result.Events);
        Assert.Equal(
            [new EffectId(EffectKind.Charm), new EffectId(EffectKind.Enlarge)],
            enemy.Character.Effects.Select(effect => effect.Id));
        Assert.Equal([new EffectId(EffectKind.ResistCold), new EffectId(EffectKind.ReviveAsMad)], result.DispelledEffectIds);
        Assert.True(random.Exhausted);
    }

    /// <summary>
    /// Line 1656: no effect removed, no message.
    /// </summary>
    [Fact]
    public void NothingRemovedPrintsNothing()
    {
        var (session, _, enemy, _) = Arena();
        enemy.Character.AddEffect(new(new(EffectKind.ResistCold), 5, 0x03, 0));
        var random = new SequenceRandom(51);

        var result = Dispatch(session, random, 46, [EnemyId], enemy.Position);

        Assert.Empty(result.Events);
        Assert.Single(enemy.Character.Effects);
        Assert.Equal(0, result.AmountApplied);
    }

    /// <summary>
    /// SOURCE DEFECT magic.pas:1635-1637: every pass of the target loop
    /// reads spellTargets[1], so with two targets the first is dispelled
    /// twice and the second keeps its effects.
    /// </summary>
    [Fact]
    public void EveryPassDispelsTheFirstTarget()
    {
        var (session, _, enemy, other) = Arena();
        enemy.Character.AddEffect(new(new(EffectKind.ResistCold), 5, 0x03, 0));
        enemy.Character.AddEffect(new(new(EffectKind.Enlarge), 5, 0x03, 0));
        other.Character.AddEffect(new(new(EffectKind.ResistCold), 5, 0x03, 0));
        // Pass 1: effect 10 removed, effect 12 resists; pass 2: effect 12
        // removed.
        var random = new SequenceRandom(1, 100, 1);

        var result = Dispatch(
            session,
            random,
            46,
            [EnemyId, OtherId],
            enemy.Position);

        Assert.Equal(
            [
                new CombatEffectMessageEvent(EnemyId, "is affected"),
                new CombatEffectMessageEvent(EnemyId, "is affected"),
            ],
            result.Events);
        Assert.Empty(enemy.Character.Effects);
        Assert.Single(other.Character.Effects);
        Assert.True(random.Exhausted);
    }

    /// <summary>
    /// Lines 1658-1694 with CloudDispelled (lines 1618-1630): a cloud on
    /// the 3x3 around the aimed cell rolls against its owner's
    /// magic-user level (3 = caster level 3, chance 50). Dispelled, the
    /// owner's effect 40 numbered for it is removed and its handler clears
    /// the cloud with 'The air clears a little...' (effhndlr.pas:1159).
    /// Nothing is in the target list, so no target roll is drawn.
    /// </summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, -1)]
    [InlineData(1, 0)]
    [InlineData(2, 2)]
    [InlineData(2, -1)]
    public void DispelsACloudOnTheThreeByThree(int dx, int dy)
    {
        var (session, _, enemy, _) = Arena();
        AddCloud(session, enemy, CloudCell);
        // The cloud covers origin, east, southeast and south; aiming at
        // the offset puts one of those cells in the 3x3.
        var aimed = new CombatPosition(CloudCell.X + dx, CloudCell.Y + dy);
        var random = new SequenceRandom(50);

        var result = Dispatch(session, random, 46, [], aimed);

        Assert.Empty(session.Terrain.Clouds);
        Assert.DoesNotContain(
            enemy.Character.Effects,
            effect => effect.Id == KnownEffectIds.ClearStinkingCloud);
        Assert.Equal(
            [new CombatBottomLineEvent("The air clears a little...")],
            result.Events);
        Assert.True(random.Exhausted);
    }

    /// <summary>
    /// The nine cells reach one cell from the aimed cell only: a cloud
    /// whose nearest cell is two away is not tried.
    /// </summary>
    [Fact]
    public void CloudOutsideTheThreeByThreeIsNotTried()
    {
        var (session, _, enemy, _) = Arena();
        AddCloud(session, enemy, CloudCell);
        var random = new SequenceRandom();

        var result = Dispatch(
            session,
            random,
            46,
            [],
            new(CloudCell.X - 2, CloudCell.Y));

        Assert.Empty(result.Events);
        Assert.Single(session.Terrain.Clouds);
    }

    /// <summary>
    /// Line 1692: a cloud that resists is marked spent; line 1678 skips it
    /// on the other cells it covers and in every later dispel.
    /// </summary>
    [Fact]
    public void ResistingCloudIsSpentAndNotTriedAgain()
    {
        var (session, _, enemy, _) = Arena();
        var node = AddCloud(session, enemy, CloudCell);
        // Aimed at the cloud's origin: all four of its cells are in the
        // 3x3, but only the first draws a roll.
        var first = new SequenceRandom(51);

        var result = Dispatch(session, first, 46, [], CloudCell);

        Assert.Empty(result.Events);
        Assert.True(node.Spent);
        Assert.Single(session.Terrain.Clouds);
        Assert.True(first.Exhausted);

        var second = new SequenceRandom();
        Dispatch(session, second, 46, [], CloudCell);
        Assert.Single(session.Terrain.Clouds);
    }

    /// <summary>
    /// Lines 1679-1690: with no effect 40 of the owner numbered for the
    /// cloud, nothing is removed and the cloud stays, unspent, so the next
    /// cell it covers rolls again.
    /// </summary>
    [Fact]
    public void DispelledCloudWithoutItsEffectStaysAndRollsAgain()
    {
        var (session, _, enemy, _) = Arena();
        var node = session.CreateStinkingCloud(EnemyId, 0, CloudCell);
        // Aimed at the cloud's northwest corner: only the origin cell is
        // in the 3x3, so one roll. Then aimed at the origin: four rolls.
        var random = new SequenceRandom(1);

        Dispatch(
            session,
            random,
            46,
            [],
            new(CloudCell.X - 1, CloudCell.Y - 1));

        Assert.False(node.Spent);
        Assert.Single(session.Terrain.Clouds);
        Assert.True(random.Exhausted);

        var again = new SequenceRandom(1, 1, 1, 1);
        Dispatch(session, again, 46, [], CloudCell);
        Assert.True(again.Exhausted);
        Assert.Single(session.Terrain.Clouds);
        Assert.Empty(enemy.Character.Effects);
    }

    /// <summary>
    /// SOURCE DEFECT magic.pas:1620-1622: the owner's earlier-class mage
    /// levels count when the caster's earlier class is active, not the
    /// owner's. Owner mage 3 now, 4 earlier; the caster's earlier class
    /// is active, so the owner level is 7 and the chance 50 - 8 = 42.
    /// </summary>
    [Fact]
    public void CloudOwnerLevelUsesTheCastersEarlierClassState()
    {
        var (session, caster, enemy, _) = Arena();
        enemy.Character.Progression.SetEarlierClassLevel(
            (int)CharacterClass.Mage,
            4);
        enemy.Character.Progression.DualClassThreshold = 10;
        caster.Character.Progression.DualClassThreshold = 0;
        AddCloud(session, enemy, CloudCell);

        Dispatch(session, new SequenceRandom(43), 46, [], CloudCell);
        Assert.Single(session.Terrain.Clouds);

        var (session2, caster2, enemy2, _) = Arena();
        enemy2.Character.Progression.SetEarlierClassLevel(
            (int)CharacterClass.Mage,
            4);
        enemy2.Character.Progression.DualClassThreshold = 10;
        caster2.Character.Progression.DualClassThreshold = 0;
        AddCloud(session2, enemy2, CloudCell);

        Dispatch(session2, new SequenceRandom(42), 46, [], CloudCell);
        Assert.Empty(session2.Terrain.Clouds);
    }

    /// <summary>
    /// Line 1650: RemoveEffect runs effect 40's handler, so dispelling a
    /// cloud caster's effect 40 as a target clears its cloud
    /// (effhndlr.pas:1138-1205) before the cloud pass, which then finds no
    /// cloud terrain.
    /// </summary>
    [Fact]
    public void DispellingTheTargetsEffectFortyClearsItsCloud()
    {
        var (session, _, enemy, _) = Arena();
        AddCloud(session, enemy, CloudCell);
        var random = new SequenceRandom(50);

        var result = Dispatch(session, random, 46, [EnemyId], CloudCell);

        Assert.Empty(session.Terrain.Clouds);
        Assert.Equal(
            [
                new CombatBottomLineEvent("The air clears a little..."),
                new CombatEffectMessageEvent(EnemyId, "is affected"),
            ],
            result.Events);
        Assert.True(random.Exhausted);
    }

    private static CombatStinkingCloudNode AddCloud(
        CombatSession session,
        CombatantState owner,
        CombatPosition origin)
    {
        // magic.pas:1468: AddEffect(curChar, 40, lvl, lvl + ownCnt * 16,
        // True) with level 3 and the owner's first cloud.
        owner.Character.AddEffect(new(KnownEffectIds.ClearStinkingCloud, 3, 3, 1));
        return session.CreateStinkingCloud(
            owner.Character.Identity.Id,
            0,
            origin);
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        IRandom random,
        byte spell,
        IReadOnlyList<CharacterId> targets,
        CombatPosition aimed)
    {
        var cast = new CombatSpellCastOutcome(
            SpellId.FromChampions(spell),
            CasterId,
            targets.Count > 0 ? targets[0] : CasterId,
            Delayed: false,
            Completed: true,
            TargetPosition: aimed,
            AreaTargets: targets);
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static (
        CombatSession Session,
        CombatantState Caster,
        CombatantState Enemy,
        CombatantState Other) Arena()
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var enemy = Combatant(2, CombatSide.Enemy, new(5, 1));
        var other = Combatant(3, CombatSide.Enemy, new(6, 1));
        var session = new CombatSession(
            [caster, enemy, other],
            new FixedRandom(1));
        session.Start();
        session.BeginRound();
        session.TakeEvents();
        return (session, caster, enemy, other);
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

    /// <summary>A cleric 1 / mage 3: caster level 3 for spell 46.</summary>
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
        character.Progression.SetClassLevel((int)CharacterClass.Cleric, 1);
        character.Progression.SetClassLevel((int)CharacterClass.Mage, 3);
        return character;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    /// <summary>Returns the given rolls in order; throws when exhausted.</summary>
    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public bool Exhausted => index == values.Length;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            if (index >= values.Length)
            {
                throw new InvalidOperationException("No more rolls.");
            }
            return Math.Clamp(values[index++], minimumInclusive, maximumInclusive);
        }
    }
}
