using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Effects;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Combat.Effects;
using Krynn.Core.Moons;
using Krynn.Core.SavingThrows;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>
/// A CoK fight on the shared combat rules: the arena, the target lists, the effect engine and the attacks, what the effect handlers
/// ask (<see cref="IChampionsFight"/>) and what the attacks report. Messages go to <see cref="Cues"/> for the shared screen.
/// </summary>
public sealed class ChampionsFight : IChampionsFight, IKrynnFightHost<CombatantState>, IAttackServices<CombatantState, Item>,
    ITerrainEffectServices<CombatantState>
{
    private const byte GateTerrainId = 23;
    private const int MostExplosions = 20;

    private readonly List<CombatantState> creatures;
    private readonly CombatMovement<CombatantState> movement;
    private readonly ReadiedItemQuery items;
    private readonly IRandom random;
    private readonly EquipmentRecalculationService recalculation;
    private readonly List<CombatantState> explosions = [];
    private readonly List<AcidPool> acidPools = [];

    public ChampionsFight(
        IReadOnlyList<CombatantState> combatants,
        CombatArenaGrid arena,
        ReadiedItemQuery items,
        IRandom random,
        AttackSounds sounds,
        IRobeMoonSource? robeMoon = null,
        ZoneThac0Modifiers? zoneThac0 = null)
    {
        ArgumentNullException.ThrowIfNull(combatants);
        ArgumentNullException.ThrowIfNull(arena);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(random);
        creatures = [.. combatants];
        this.items = items;
        this.random = random;
        recalculation = new(items.BaseItems);
        RobeMoon = robeMoon;
        ZoneThac0 = zoneThac0 ?? new(0, 0);
        State = new ChampionsFightState(arena);
        var movement = new CombatMovement<CombatantState>(arena, creatures);
        this.movement = movement;
        Map = new CombatMap<CombatantState>(State, creatures, movement, creature => !creature.IsPartyMember);
        var veto = new Veto(this);
        Targets = new YellTargetFinder(arena, creatures, random, veto);
        Effects = new ChampionsEffectEngine(this, this, Cues, random, new EffectState<CombatantState>());
        Attacks = new ChampionsAttackResolver(State, Targets, items, random, this);
        Report = new AttackReport<CombatantState>(Cues, sounds);
        Targets.YellTarget = () => Effects.State.YellTarget;
        // DECIDED (user, 2026-12-26): DKK's lowercase wording (DKK gdconsts.pas:1063); CoK writes 'is bandaged' too (charhlp.pas:1674).
        Map.Bandaged = creature => Cues.CreatureMessage(creature, "is bandaged", true);
        Terrain = new TerrainEffects<CombatantState>(this, Effects);
    }

    public ChampionsFightState State { get; }

    /// <summary>The fight's creatures, in slot order (slot 1 is the first).</summary>
    public IReadOnlyList<CombatantState> Creatures => creatures;

    /// <summary>The fight's dice.</summary>
    internal IRandom Dice => random;

    public CombatCueLog<CombatantState> Cues { get; } = new();

    public CombatMap<CombatantState> Map { get; }

    public TargetFinder<CombatantState> Targets { get; }

    public ChampionsEffectEngine Effects { get; }

    public ChampionsAttackResolver Attacks { get; }

    public AttackReport<CombatantState> Report { get; }

    /// <summary>What a cloud or an acid pool does to a creature on it: 0 at the start of a turn's upkeep, 1 after a step.</summary>
    public TerrainEffects<CombatantState> Terrain { get; }

    public IRobeMoonSource? RobeMoon { get; }

    public ZoneThac0Modifiers ZoneThac0 { get; }

    /// <summary>The bodies of the fallen as the fight began (combatst.pas:776-787), which the arena already shows.</summary>
    public IReadOnlyList<PlacedBody> Bodies { get => State.Bodies; init => State.Bodies = value; }

    /// <summary>zone0^.view3dFlag: the fight is on a dungeon map, so walls turn a bolt and a fireball takes the targets chosen.</summary>
    public bool InDungeon { get; init; }

    /// <summary>The zone's change to the party's movement.</summary>
    public ushort PartyMovementModifier { get; init; }

    internal CombatMovement<CombatantState> Movement => movement;

    internal ReadiedItemQuery Items => items;

    internal void RecalcStats(CombatantState creature) => recalculation.Recalculate(creature.Character);

    /// <summary>cbtacts.pas:556-592 RecalcAttacksLeft: the first form's attacks for the round.</summary>
    public void RecalcAttacksLeft(CombatantState creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var previous = creature.AttacksLeft1;
        var rate = creature.Character.Runtime.Attacks ?? 2;
        // The source first sets attacksLeft[1] to the attack rate, which the effects can see.
        creature.AttacksLeft1 = rate;
        byte? ammunition = null;
        if (items.HasRangedWeapon(creature.Character))
        {
            if (items.CanDamageAtRange(creature.Character) && items.GetReadiedWeapon(creature.Character) is { } weapon)
            {
                rate = Math.Max(items.BaseItems.Require(weapon.Type).RateOfFire, AttackRateRules.MinimumRateOfFire);
            }

            ammunition = items.FindDamagingRangedWeapon(creature.Character)?.Quantity;
        }

        creature.AttacksLeft1 = AttackRateRules.AttacksLeft(
            Effects.AdjustMoveAttackRate(creature, rate), State.RoundNumber, ammunition, creature.Attacked, previous);
    }

    /// <summary>The creatures that took their second pose since the screen last asked.</summary>
    public List<CombatantState> Posed { get; } = [];

    /// <summary>Told when there is something to show (a message, a pose, a missile, a step), so that a screen can show it as it happens.</summary>
    public Action? Present
    {
        get => Cues.Added;
        set => Cues.Added = value;
    }

    /// <summary>The creature whose turn began and is shown (combat.pas:204-208), until the screen takes it.</summary>
    public CombatantState? TurnCursor { get; set; }

    /// <summary>The missiles, bolts and flames since the screen last asked, in order.</summary>
    public List<ChampionsFlight> Flights { get; } = [];

    /// <summary>The reflected spells since the screen last asked.</summary>
    public List<(CombatantState Reflecting, CombatantState Caster)> Reflections { get; } = [];

    /// <summary>The weapons stuck in stone, by their owners (the treasure after the fight).</summary>
    public List<(CharacterId Owner, Item Weapon)> DisarmedWeapons { get; } = [];

    internal void Fly(ChampionsFlight flight)
    {
        Flights.Add(flight);
        Present?.Invoke();
    }

    // IChampionsFight.
    bool IChampionsFight.InCombat => true;

    int IChampionsFight.EffectAttackRoll
    {
        get => State.CurrentAttackRoll;
        set => State.CurrentAttackRoll = value;
    }

    int IChampionsFight.Round => State.RoundNumber + 1;

    Item? IChampionsFight.ReadiedWeapon(CombatantState creature) => items.GetReadiedWeapon(creature.Character);

    bool IChampionsFight.HasItemData => true;

    bool IChampionsFight.ShootsFromAfar(CombatantState creature) =>
        items.GetReadiedWeapon(creature.Character) is { } weapon && (items.BaseItems.Require(weapon.Type).Properties & 0x18) != 0;

    void IChampionsFight.BankDisarmedWeapon(CharacterId ownerId, Item item) => DisarmedWeapons.Add((ownerId, item));

    void IChampionsFight.RefreshDisarmed(CombatantState combatant) => recalculation.Recalculate(combatant.Character);

    public bool IsExplosionBusy { get; private set; }

    public void QueueDownedExplosion(CombatantState combatant)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        // effhndlr.pas:1503-1516. An effect that also runs its handler as it is removed is queued once.
        if (combatant.IsInPlay ||
            combatant.Character.Status == CreatureStatus.Exploded ||
            !combatant.Character.HasEffect(KnownEffectIds.ExplodeWhenDowned))
        {
            return;
        }

        combatant.Character.Status = CreatureStatus.Exploded;
        if (explosions.Count < MostExplosions)
        {
            explosions.Add(combatant);
        }

        combatant.Character.RemoveEffect(KnownEffectIds.ExplodeWhenDowned);
    }

    /// <summary>fxengine.pas:1116-1137: each queued creature explodes over the creatures beside it, dies and goes down.</summary>
    public void ProcessExplosionQueue()
    {
        if (explosions.Count == 0)
        {
            return;
        }

        IsExplosionBusy = true;
        Effects.State.ElementMask = 0;
        // A creature the explosions bring down can join the queue while it is worked through.
        for (var index = 0; index < explosions.Count; index++)
        {
            var exploded = explosions[index];
            Cues.CreatureMessage(exploded, "explodes.", true);
            foreach (var nearby in ((IGoldBoxEffectHost<CombatantState>)this).BuildTargetList(exploded, 1).Skip(1))
            {
                if (nearby.Character.Status != CreatureStatus.Exploded)
                {
                    Effects.InflictNonWeaponDamage(nearby, Effects.RollDamageDice(1, 6), 0, false);
                }
            }

            exploded.Character.Status = CreatureStatus.Dead;
            exploded.Character.InPlay = false;
            exploded.Character.CurrentHitPoints = 0;
            exploded.Target = null;
            exploded.Attacked = false;
            exploded.EndActions();
            Report.Fall(exploded, Map);
        }

        explosions.Clear();
        IsExplosionBusy = false;
    }

    public void DissolveIntoAcid(CombatantState creature, IRandom dice)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(dice);
        // effhndlr.pas:1518-1577.
        if (creature.Character.CurrentHitPoints > 0 && creature.IsInPlay)
        {
            return;
        }

        var owned = (byte)creature.Character.Effects.Count(effect => effect.Id == KnownEffectIds.RemoveAcidPool);
        creature.Character.AddEffect(new(KnownEffectIds.RemoveAcidPool, (byte)dice.Next(1, 6), owned, 1));
        var under = State.Arena.TerrainId(creature.X, creature.Y);
        acidPools.Add(new(creature.Character.Identity.Id, owned, creature.X, creature.Y, under));
        State.Arena.SetTerrain(creature.X, creature.Y, State.Arena.Policy.SpecialTerrains.AcidPool!.Value);
        Cues.CreatureMessage(creature, "dissolves into acid!", false);
    }

    public bool DrainAcidPool(CharacterId owner, byte instanceId)
    {
        var index = acidPools.FindIndex(pool => pool.Owner == owner && pool.Instance == instanceId);
        if (index < 0)
        {
            return false;
        }

        var pool = acidPools[index];
        acidPools.RemoveAt(index);
        var bodyThere = State.Downed.Any(body => body.X == pool.X && body.Y == pool.Y);
        State.Arena.SetTerrain(pool.X, pool.Y, bodyThere ? State.Arena.Policy.SpecialTerrains.Corpse : pool.Under);
        return true;
    }

    public void GateInDeadAllies(CombatantState creature, Action<CombatantState> revived, Action spent) =>
        GateInDeadAlliesRules.GateInDeadAllies(
            creature,
            creatures,
            (x, y) =>
            {
                var (occupant, terrain) = Map.GetArenaContents(x, y);
                return (occupant != 0, terrain == 0 ? null : terrain);
            },
            (walk, position) => TryRestoreToArena(walk, position, moving: true),
            revived,
            spent);

    public bool TryRestoreToArena(CombatantState combatant, bool moving)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        return TryRestoreToArena(combatant, combatant.Position, moving);
    }

    private bool TryRestoreToArena(CombatantState combatant, CombatPosition position, bool moving) =>
        Map.IsValidCreatureLoc(combatant, position.X, position.Y, moving);

    void IChampionsFight.ShowReflection(CombatantState reflecting, CombatantState caster) => Reflections.Add((reflecting, caster));

    // The terrain's services.
    bool ITerrainEffectServices<CombatantState>.RollSavingThrow(CombatantState creature, byte modifier) =>
        Effects.Host.RollSavingThrow(creature, 0, modifier);

    void ITerrainEffectServices<CombatantState>.RemoveSpell(CombatantState creature, byte spell) => Forget(creature, spell);

    AiProbe ITerrainEffectServices<CombatantState>.ProbeOwnCells(CombatantState creature) => movement.Probe(creature, 8);

    byte ITerrainEffectServices<CombatantState>.UndeadLevel(CombatantState creature) => creature.UndeadLevel;

    // fxengine.pas:494-504 FindCreatureAtCell: the caster of the first cloud over the creature's upper-left cell, or partyHead.
    CombatantState? ITerrainEffectServices<CombatantState>.CloudCaster(CombatantState creature) =>
        State.Clouds.FirstOrDefault(cloud => Enumerable.Range(0, cloud.CellCount)
            .Any(cell => cloud.Cell(cell) == new GridPoint(creature.X, creature.Y)))?.Caster ?? creatures.FirstOrDefault();

    // The effect host.
    IEnumerable<CombatantState> IEffectHost<CombatantState>.Party => creatures;

    byte IEffectHost<CombatantState>.CasterLevel(byte spell) => Effects.State.CurrentCreature is { } caster
        ? (byte)CasterLevelRules.Calculate(
            caster.Character, Definition(spell) ?? new SpellDefinition(new(0), 0), RobeMoon, Effects.State.UsingItem)
        : (byte)0;

    void IEffectHost<CombatantState>.RemoveSpell(CombatantState creature, byte spell) => Forget(creature, spell);

    void IEffectHost<CombatantState>.EndActions(CombatantState creature) => creature.EndActions();

    void IEffectHost<CombatantState>.InflictDamage(CombatantState creature, byte damage) => Attacks.InflictDamage(creature, damage);

    // The engine has printed the message; CbtMap.CreatureDowned prints nothing itself.
    void IEffectHost<CombatantState>.CreatureDowned(CombatantState creature) => Report.Fall(creature, Map);

    void IGoldBoxEffectHost<CombatantState>.RecalcStats(CombatantState creature) => recalculation.Recalculate(creature.Character);

    byte IGoldBoxEffectHost<CombatantState>.WeaponPlus(CombatantState creature) =>
        unchecked((byte)(items.GetReadiedWeapon(creature.Character)?.Plus ?? 0));

    DamagingWeaponInfo? IGoldBoxEffectHost<CombatantState>.FindDamagingWeapon(CombatantState creature) =>
        items.FindDamagingWeapon(creature.Character) is { } weapon
            ? new(weapon.Plus, items.BaseItems.Require(weapon.Type).DefenseFlags)
            : null;

    void IGoldBoxEffectHost<CombatantState>.ShowImmolation(CombatantState creature) => Fly(new ImmolationFlight(creature));

    // SOURCE DEFECT (C# requirement): with no spell being cast, effhndlr.pas:1582-1583 reads spellTbl[0], outside spellTbl[1..107]
    // (gdconsts.pas:605). C# requires a defined value, so CoK reads a zeroed record: area 0, so a d10 of 1 still reflects.
    EffectSpellInfo? IGoldBoxEffectHost<CombatantState>.Spell(byte spell) =>
        spell == 0 ? new(0, 0) : Definition(spell) is { } row ? new(row.Level, checked((byte)row.Area)) : null;

    bool IGoldBoxEffectHost<CombatantState>.HasSpiritualHammer(CombatantState creature) =>
        SpiritualHammerService.FindItem(creature.Character) is not null;

    void IGoldBoxEffectHost<CombatantState>.RemoveSpiritualHammer(CombatantState creature) =>
        SpiritualHammerService.RemoveItem(creature.Character);

    bool IGoldBoxEffectHost<CombatantState>.GiveSpiritualHammer(CombatantState creature) =>
        SpiritualHammerService.Grant(creature.Character, recalculate: null);

    TargetFinder<CombatantState> IGoldBoxFightHost<CombatantState>.EffectTargets => Targets;

    EffectEngine<CombatantState> IKrynnFightHost<CombatantState>.EffectRules => Effects;

    IRobeMoonSource? IKrynnFightHost<CombatantState>.SaveMoons => RobeMoon;

    ISavingThrower IKrynnFightHost<CombatantState>.SaveSubject(CombatantState creature) => creature.Character;

    // The attacks' services. The weapon damage conditions (4 and 5) work on the attack's damage, which the resolver keeps.
    public void TriggerEffects(CombatantState creature, int condition)
    {
        if (condition is 4 or 5)
        {
            Effects.State.CurrentDamage = (byte)Math.Clamp(Attacks.CurrentDamage, 0, 255);
            Effects.Trigger(condition, creature);
            Attacks.CurrentDamage = Effects.State.CurrentDamage;
            return;
        }

        Effects.Trigger(condition, creature);
    }

    CombatantState? IAttackServices<CombatantState, Item>.SetCurrentCreature(CombatantState? creature)
    {
        var previous = Effects.State.CurrentCreature;
        Effects.State.CurrentCreature = creature;
        return previous;
    }

    void IAttackServices<CombatantState, Item>.RemoveInvisibility(CombatantState creature) => Effects.RemoveInvisibility(creature);

    void IAttackServices<CombatantState, Item>.RemoveEffectsAtZeroHitPoints(CombatantState creature) =>
        Effects.RemoveEffectsAtZeroHitPoints(creature);

    void IAttackServices<CombatantState, Item>.RemoveSpell(CombatantState creature, byte spell) => Forget(creature, spell);

    sbyte IAttackServices<CombatantState, Item>.PartyThac0Modifier => ZoneThac0.Party;

    sbyte IAttackServices<CombatantState, Item>.MonsterThac0Modifier => ZoneThac0.Monsters;

    // GDVars.teamCount: the loop counts the teams again at the end of every round; readers count the creatures in play.
    void IAttackServices<CombatantState, Item>.TeamMemberDown(int side)
    {
    }

    // cbtacts.pas:903-909 (CoK): CbtMap.CombatIconVisible(creature, 0).
    bool IAttackServices<CombatantState, Item>.IconVisible(CombatantState creature) => Map.CombatIconVisible(creature, false);

    // cbtacts.pas:348-360 (CoK): the report's lines, then the fall.
    void IAttackServices<CombatantState, Item>.CreatureDowned(CombatantState creature)
    {
        Report.GoesDown(creature, false);
        Report.Fall(creature, Map);
    }

    void IAttackServices<CombatantState, Item>.AnimateMissile(CombatantState attacker, CombatantState defender, Item weapon)
    {
        Flights.Add(new WeaponFlight(attacker, defender, weapon));
        Present?.Invoke();
    }

    void IAttackServices<CombatantState, Item>.ShowPose(CombatantState attacker)
    {
        Posed.Add(attacker);
        Present?.Invoke();
    }

    void IAttackServices<CombatantState, Item>.AttackReported() => Cues.ClearWindow();

    void IAttackServices<CombatantState, Item>.SpellLost(CombatantState defender) => ((ICombatMessages<CombatantState>)Cues).SpellLost(defender, "lost a spell");

    void IAttackServices<CombatantState, Item>.ShowAttack(
        CombatantState attacker, CombatantState defender, int manner, byte shownDamage, bool hit) =>
        Report.Attack(attacker, defender, manner, shownDamage, hit);

    internal static void Forget(CombatantState creature, byte spell) =>
        creature.Character.Spells.ExpendMemorized(new SpellId((SpellKind)spell));

    // charhlp.pas and cbtacts.pas: a creature that wants to kill the yeller (effect 91) picks the yeller first.
    private sealed class YellTargetFinder(
        CombatArenaGrid arena, IReadOnlyList<CombatantState> creatures, IRandom random, ITargetVeto<CombatantState> veto)
        : TargetFinder<CombatantState>(arena, creatures, random, veto)
    {
        protected override bool HasYellEffect(CombatantState creature) =>
            creature.Character.HasEffect(new EffectId(EffectKind.Effect91));
    }

    internal static SpellDefinition? Definition(byte spell) =>
        spell == 0 ? null : KnownSpellDefinitions.All.FirstOrDefault(row => row.Id.Kind == (SpellKind)spell);

    private sealed record AcidPool(CharacterId Owner, byte Instance, int X, int Y, byte Under);

    // cbtacts.pas:654-674 CanTarget: the target's effects (TARGET_VETO), then the attacker's (ATTACKER_VETO, condition 0), may keep
    // the attacker from choosing it.
    private sealed class Veto(ChampionsFight fight) : ITargetVeto<CombatantState>
    {
        public bool TargetRefuses(CombatantState attacker, CombatantState target) => fight.Effects.RefusesTarget(attacker, target);

        // The flag is not cleared here: CanTarget only asks after the target's effects left it unset.
        public bool AttackerRefuses(CombatantState attacker)
        {
            fight.Effects.Trigger(0, attacker);
            return fight.Effects.State.TargetRefused;
        }
    }
}
