using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;
using PoolOfRadiance.Core.Magic;
using ModernGoldBox.Core.Combat.Spells;

namespace PoolOfRadiance.Core.Combat;

/// <summary>What the shared fight loop, computer turns, attacks and moves ask of Pool of Radiance.</summary>
internal sealed partial class PoolFightServices :
    ICombatLoopServices<PoolCreature>, ICombatAiServices<PoolCreature>, IAttackServices<PoolCreature, Item>,
    IMoveReactionServices<PoolCreature>, IPoolSpellHost
{
    // OVL13.PAS:209-214: a movement outside 1..$60 becomes 1.
    private const int HighestMovement = 0x60;

    private readonly PoolFight fight;
    private readonly PoolFightSettings settings;
    private readonly BaseItemTable items;
    private readonly IRandom random;
    private readonly CombatMovement<PoolCreature> movement;
    private readonly TargetFinder<PoolCreature> targets;
    private readonly PoolAttackResolver attacks;
    private readonly CombatMoveReactions<PoolCreature> reactions;
    private readonly PoolComputerTurn computer;
    private readonly AttackReport<PoolCreature> report;
    private byte hostileHpPercent;
    private readonly PoolSpellCaster caster;

    public PoolFightServices(PoolFight fight, PoolFightSettings settings, BaseItemTable items, IRandom random)
    {
        this.fight = fight;
        this.settings = settings;
        this.items = items;
        this.random = random;
        movement = new(fight.Arena, fight.Creatures);
        // The veto asks the effects, and the effects look for targets: the engine is made after the finder.
        var veto = new LateVeto();
        targets = new(fight.Arena, fight.Creatures, random, veto) { YellTarget = () => null };
        effects = new(this, random) { Messages = Cues };
        veto.Effects = new(effects);
        attacks = new(fight, targets, items, random, this, effects);
        reactions = new(fight.Creatures, targets, movement, this, random);
        computer = new(this, fight.Arena.Policy, random);
        caster = new(effects, this) { InDungeon = settings.InDungeon };
        var shapes = new SpellShapes(
            fight.Arena,
            (x, y) => fight.Map.GetArenaContents(x, y).CreatureSlot,
            (x, y, range) => [.. CreaturesNear(x, y, range).Select(creature => (byte)(IndexOf(creature) + 1))]);
        caster.Flew = Fly;
        caster.Shapes = shapes;
        caster.Map = fight.Map;
        caster.ConsiderTerrainEffects = ApplyCloud;
        Spells = new(this, caster, shapes, random) { DelayTurn = creature => Loop.DelayToEnd(creature) };
        // OVL13.PAS:322; the sounds are OVL13.PAS:880 and 892 and OVL31.PAS:500.
        report = new(
            Cues, new AttackSounds(PoolSounds.NoAction, PoolSounds.AttackMissed, PoolSounds.CombatantDies), "and is Dying");
        // A screen reads the cues, so the window clears are kept too.
        Cues.Added = () => Present?.Invoke();
        // OVL08.PAS:497.
        fight.Map.Bandaged = creature => Cues.CreatureMessage(creature, "is bandaged", true);
    }

    private sealed class LateVeto : ITargetVeto<PoolCreature>
    {
        public PoolTargetVeto? Effects { get; set; }

        public bool TargetRefuses(PoolCreature attacker, PoolCreature target) =>
            Effects?.TargetRefuses(attacker, target) ?? false;

        public bool AttackerRefuses(PoolCreature attacker) => Effects?.AttackerRefuses(attacker) ?? false;
    }

    /// <summary>The steps made since the screen last asked.</summary>
    public List<MoveStep<PoolCreature>> Steps { get; } = [];

    /// <summary>The player's control of the party's turns; with none the computer plays every turn.</summary>
    public IPoolManualControl? Manual { get; set; }

    /// <summary>Told of each step and message as it happens, for a screen that shows them one by one.</summary>
    public Action? Present { get; set; }

    /// <summary>The space bar was pressed: the player takes the party back before the next turn.</summary>
    public bool ReleaseRequested { get; set; }

    public PoolManualActions Actions(CombatLoop<PoolCreature> loop) => actions ??= new(this, loop);

    private PoolManualActions? actions;

    internal PoolFight Fight => fight;

    internal bool NoCasting => settings.NoCasting;

    internal BaseItemTable Items => items;

    internal CombatMovement<PoolCreature> Movement => movement;

    internal TargetFinder<PoolCreature> Targets => targets;

    internal PoolComputerTurn Computer => computer;

    internal CombatLoop<PoolCreature> Loop { get; set; } = null!;

    public CombatCueLog<PoolCreature> Cues { get; } = new();

    private static PoolCharacter Character(PoolCreature creature) => (PoolCharacter)creature.Character;

    // The loop.

    // OVL13.PAS:167: a cloud does not stop casting; the cough and the nausea it leaves do.
    public bool InStinkingCloud(PoolCreature creature) => false;

    // OVL13.PAS:532-574, RefreshAttacks: a ranged weapon with something to shoot has its own rate, no more than its
    // ammunition.
    public void RecalcAttacksLeft(PoolCreature creature)
    {
        var slots = Slots(creature);
        Item? ammunition = null;
        var shooting = RangedWeaponRules.HasRangedWeapon(slots, items) &&
            RangedWeaponRules.FindDamagingRangedWeapon(slots, items, out ammunition);
        var rate = shooting
            ? Math.Max(items[slots[0]!.Type].RateOfFire, AttackRateRules.MinimumRateOfFire)
            : Character(creature).Attacks;
        // OVL13.PAS:555: the effects change the rate before it becomes this round's attacks.
        var count = AttackRateRules.AttacksFromRate(AdjustMoveAttackRate(creature, (byte)rate), fight.RoundNumber);
        if (ammunition is not null)
        {
            count = Math.Min(count, Math.Max((byte)1, ammunition.Quantity));
        }

        var held = creature.AttacksLeft1;
        if (!creature.Attacked || count < held || (!shooting && count < held * 2))
        {
            creature.AttacksLeft1 = count;
        }
    }

    private EquippedSlots Slots(PoolCreature creature) => PoolInventory.Slots(Character(creature), items);

    // Hook $12 (OVL13.PAS:174, 214 and 555). The game keeps the attack rate and the movement in the one value.
    public byte AdjustMoveAttackRate(PoolCreature creature, byte rate)
    {
        effects.State.MovementRate = 0;
        return effects.AdjustMoveAttackRate(creature, rate);
    }

    // OVL13.PAS:199-221, ComputeMovement.
    public byte RecalcMovement(PoolCreature creature)
    {
        var moves = (int)Character(creature).Combat.Movement;
        if (creature.Side == CombatSide.Player)
        {
            moves = (byte)(moves + settings.PartyMovementBonus);
        }

        return AdjustMoveAttackRate(creature, (byte)((moves is < 1 or > HighestMovement ? 1 : moves) * 2));
    }

    public void PrepareFight() => fight.Map.CenterOnPartyHead();

    public void RecalcStats(PoolCreature creature) => PoolCombatValues.Recalculate(Character(creature), items);

    // RunAffectHooks. The damage of a blow is the attack's, which its effects change (OVL13.PAS:225-236).
    public void TriggerEffects(PoolCreature creature, int condition)
    {
        // The count of an attack's first-form hits (OVL13.PAS:816 and 878), which the rake asks: it starts over as
        // the defender is readied for the attack (RunAffectHooks 11).
        if (condition == EffectCondition.DefenderArmorClass)
        {
            FirstFormHits = 0;
        }
        else if (condition == EffectCondition.FirstFormHit)
        {
            FirstFormHits++;
        }

        if (condition is EffectCondition.WeaponDamageAttacker or EffectCondition.WeaponDamageDefender)
        {
            if (condition == EffectCondition.WeaponDamageAttacker)
            {
                effects.State.ElementMask = 0;
            }

            effects.State.CurrentDamage = (byte)Math.Clamp(attacks.CurrentDamage, 0, byte.MaxValue);
            effects.Trigger(condition, creature);
            attacks.CurrentDamage = effects.State.CurrentDamage;
            return;
        }

        effects.Trigger(condition, creature);
    }

    public void BeginTurn(PoolCreature creature)
    {
        fight.Map.ScrollViewTo(creature.X, creature.Y, 2);
        RecalcStats(creature);
        // OVL08.PAS:136-153: the turn's creature takes the cursor and the panel before it acts.
        TurnBegun = creature;
        Present?.Invoke();
    }

    /// <summary>The creature whose turn began and has not been shown, or null.</summary>
    public PoolCreature? TurnBegun { get; set; }

    /// <summary>The readied weapon's name, or null.</summary>
    public string? WeaponName(PoolCreature creature) =>
        PoolInventory.Slots(Character(creature), items)[0] is { } weapon
            ? PoolItemNames.Build(weapon, readiedColumn: false, PoolItemNames.DetectsMagic(
                fight.Creatures.Select(other => (PoolCharacter)other.Character)))
            : null;

    public void Act(PoolCreature creature) => computer.Control(creature);

    // OVL08.PAS:158-161: QuickTurn for a member under the computer (Quick), else PlayerTurn.
    public IEnumerable<bool> ActSteps(PoolCreature creature)
    {
        // DECIDED (user, 2026-12-29): OVL09.PAS:651-708 reads the space bar between the computer's steps and can give the player the rest of
        // that turn; here it takes effect before the next turn.
        if (ReleaseRequested)
        {
            ReleaseRequested = false;
            Actions(Loop).StopQuickFighting();
        }

        var character = Character(creature);
        if (creature.Side != CombatSide.Player || character.IsNonPlayer || character.QuickFight || Manual is null)
        {
            Act(creature);
        }
        else
        {
            foreach (var wait in Manual.Turn(creature, Actions(Loop)))
            {
                yield return wait;
            }
        }

        Cues.ClearWindow();
    }

    // OVL08.PAS:318, AdvanceGameClock(1, 1): a minute passes, and effects run out.
    public void AdvanceRound()
    {
        fight.RoundsPassed++;
        foreach (var creature in fight.Creatures)
        {
            PoolRest.Age(creature.Member, 1, node => effects.RemoveEffect(creature, node.Id, node));
        }
    }

    public void CountDownAreaEffects()
    {
    }

    // OVL13.PAS:1508-1532, UpdateMonsterMorale.
    public void UpdateHostileHpPercent()
    {
        var maximum = 0;
        var current = 0;
        foreach (var creature in fight.Creatures.Where(c => c.Side == CombatSide.Enemy))
        {
            if (creature.Character.InPlay)
            {
                current += creature.Character.CurrentHitPoints;
            }
            maximum += creature.Character.MaximumHitPoints;
        }

        if (maximum > 0)
        {
            hostileHpPercent = (byte)(20 * current / maximum * 5);
        }
    }

    public void ConsiderTerrainEffects(PoolCreature creature) => ApplyCloud(creature);

    // OVL08.PAS:334.
    public bool BandageDying()
    {
        var dying = fight.Map.BandageDying(false);
        if (dying)
        {
            Cues.BottomLine("Your Teammate is Dying");
        }

        return dying;
    }

    public void CenterView()
    {
    }

    public bool AskContinueBattle() => false;

    // OVL08.PAS:338-340, 'Continue Battle:'.
    public IEnumerable<bool> ContinueBattleSteps(Action<bool> answer)
    {
        if (Manual is null)
        {
            answer(false);
            yield break;
        }

        foreach (var wait in Manual.ContinueBattle(answer))
        {
            yield return wait;
        }
    }

    public void RemoveEffectsAtZeroHitPoints(PoolCreature creature) => effects.RemoveEffectsAtZeroHitPoints(creature);

    public void FinishCleanup()
    {
    }

    public void AgingDeaths()
    {
    }

    // AffectCharm ($0B).
    public bool IsCharmed(PoolCreature creature) => PoolEffectEngine.Affect(creature, 0x0B) is not null;

    // The computer's turn.

    public bool HasEffect(PoolCreature creature, EffectKind kind) => PoolEffectEngine.Find(creature, (byte)kind) is not null;

    public byte NpcByte(PoolCreature creature) => Character(creature).Npc;

    public bool IsMage(PoolCreature creature) => Character(creature).Classes == ClassCombination.MagicUser;

    public int HighestLevel(PoolCreature creature) => Character(creature).HighestLevel;

    public int Intelligence(PoolCreature creature) => Character(creature).Score(Ability.Intelligence);

    // OVL09.PAS:127-139 and OVL08.PAS:282-305: a cleric.
    public bool CanTurnUndead(PoolCreature creature) => Character(creature).Level(CharacterClass.Cleric) > 0;

    // OVL09.PAS:205-260, UseMagicItem: the readied items, not scrolls, by the spell each casts.
    public IReadOnlyList<byte> ItemSpells(PoolCreature creature) => NoCasting
        ? []
        : [.. creature.Member.Items.Select(item =>
            item.Equipped && PoolItemUse.Spell(item) is var spell and > 0 ? PoolSpellCaster.Spell(spell) : (byte)0)];

    // The numbers above are already the spells the items cast.
    public byte JudgedItemSpell(byte spell) => spell;

    public bool HasSpells(PoolCreature creature) => PoolCombatSpells.Memorized(creature).Count > 0;

    // DECIDED (user, 2026-12-29): OVL09.PAS:270-275, the computer's casting, does not ask whether magic works; it does, as
    // in the Krynn games.
    public bool ComputerCasts(PoolCreature creature, byte spell, IRandom random) => !NoCasting && spell != 0;

    // Combat^.Turned: once a fight, so the shared test of attempts against this allows one.
    public int UndeadCount => 1;

    public bool AntiMagic => false;

    // OVL08.PAS:226-233 and OVL09.PAS:662-667 (Alt-M), OVL09.PAS:304: the computer casts for party members while it is on.
    // Each fight starts with it off (OVL10.PAS, the round state reset), unlike the Krynn games, which keep it.
    public QuickFightMagic Magic { get; } = new();

    public bool MagicOn => Magic.IsOn;

    public byte HostileHpPercent => hostileHpPercent;

    public byte MoraleBase => settings.Morale;

    public int EnemyTeamCount(PoolCreature creature) =>
        fight.Creatures.Count(other => other.Side != creature.Side && other.Character.InPlay);

    public bool AcquireTarget(PoolCreature creature, byte range, bool anyReachable, bool dropCurrent, bool allies) =>
        targets.AcquireTarget(creature, range, anyReachable, dropCurrent, allies);

    public bool CheckKeystroke(PoolCreature creature) => false;

    public void ClearMessages() => Cues.ClearWindow();

    // OVL09.PAS:103-104 and 728.
    public void PrintPanic(PoolCreature creature) => Cues.CreatureMessage(creature, "flees in panic", true);

    public void PrintForcedToFlee(PoolCreature creature) => Cues.CreatureMessage(creature, "is forced to flee", true);

    // RES12.PAS:1538.
    public void PrintGuarding() =>
        Cues.Add(new CombatCue<PoolCreature>(null, "Guarding", false, false, true, BottomLine: true));

    // The spell begun in an earlier round.
    public void CastSpell(PoolCreature creature) => Spells.CastBegun(creature);

    public bool FindTurnUndeadTarget(PoolCreature creature, sbyte best) =>
        PoolTurnUndead.Select(EnemiesInSight(creature)) is not null;

    public void TurnUndead(PoolCreature creature)
    {
        // OVL13.PAS:701-757.
        Cues.CreatureMessage(creature, "turns undead...", true);
        // OVL13.PAS:723: the view is centred on each undead affected.
        var any = Turn(
            creature,
            target =>
            {
                Cues.Focus(target.X, target.Y);
                Cues.CreatureMessage(target, "is turned", true);
            },
            target =>
            {
                Cues.Focus(target.X, target.Y);
                Cues.CreatureMessage(target, "Is destroyed", true);
            });
        if (!any)
        {
            Cues.Add(new CombatCue<PoolCreature>(null, "Nothing Happens...", false, false, true, BottomLine: true));
        }
    }

    // The turning itself, for the computer and the player, who word it their own ways.
    internal bool Turn(PoolCreature creature, Action<PoolCreature> turned, Action<PoolCreature> destroyed)
    {
        creature.TurnAttempts++;
        return PoolTurnUndead.Resolve(
            Character(creature).Level(CharacterClass.Cleric), () => EnemiesInSight(creature), random, turned,
            target =>
            {
                destroyed(target);
                target.Character.Status = CreatureStatus.Gone;
                report.Fall(target, fight.Map);
                target.Initiative = 0;
            });
    }

    private List<PoolCreature> EnemiesInSight(PoolCreature creature) => EnemiesInRange(creature, 255);

    private List<PoolCreature> EnemiesInRange(PoolCreature creature, byte range)
    {
        targets.CountTargets(creature, range, false);
        return [.. targets.TargetIndices.OfType<PoolCreature>()];
    }

    public bool AcceptsItemSpell(PoolCreature creature, byte spell, byte minimumPriority)
    {
        effects.State.CurrentCreature = creature;
        return Spells.Accepted(creature, spell, minimumPriority);
    }

    public void UseItem(PoolCreature creature, int itemIndex)
    {
        var item = creature.Member.Items[itemIndex];
        var number = PoolItemUse.Spell(item);
        Cues.CreatureMessage(creature, "uses an item", true);
        Spells.UseItem(creature, PoolSpellCaster.Spell(number), () => PoolItemUse.Spend(creature.Member, item, number));
    }

    public byte PickCastableSpell(PoolCreature creature) => Spells.PickSpell(creature);

    public byte SpellAiPriority(byte spell) => PoolCombatSpells.Priority(spell);

    public bool CastSpellCombat(PoolCreature creature, byte spell)
    {
        effects.State.CurrentCreature = creature;
        var cast = Spells.CastSpellCombat(spell, true);
        // OVL13.PAS:1342.
        if (cast && creature.SpellCast > 0)
        {
            Cues.CreatureMessage(creature, "Begins Casting", true);
        }

        return cast;
    }

    internal CombatMoveReactions<PoolCreature> Reactions => reactions;

    internal PoolAttackResolver Attacks => attacks;

    internal PoolSpellCaster Caster => caster;

    internal PoolCombatSpells Spells { get; }

    internal IReadOnlyList<PoolCreature> CreaturesNear(int x, int y, int range) =>
        [.. targets.BuildTargetList(x, y, 1, range).Select(entry => entry.Target)];

    internal IReadOnlyList<PoolCreature> EnemiesWithin(PoolCreature creature, byte range) => EnemiesInRange(creature, range);

    IReadOnlyList<PoolCreature> IPoolSpellHost.Creatures => fight.Creatures;

    ICombatField<PoolCreature> IPoolSpellHost.Field => fight;

    bool IPoolSpellHost.AttackRoll(PoolCreature attacker, PoolCreature defender) =>
        attacks.AttackRoll(attacker, defender, defender.Member.Combat.ArmorClass);

    bool IPoolSpellHost.IsNextToEnemy(PoolCreature creature) => targets.CountTargets(creature, 1, false) > 0;

    bool IPoolSpellHost.Place(PoolCreature creature) =>
        fight.Map.IsValidCreatureLoc(creature, creature.X, creature.Y, true);

    // OVL13.PAS:1564-1592, ConfirmAttackTarget: a brawl, in which those the computer runs turn on the party.
    internal void NoteAllyAttacked()
    {
        fight.AllyAttacked = true;
        foreach (var creature in fight.Creatures)
        {
            var character = Character(creature);
            if (creature.Character.InPlay && character.Status == CreatureStatus.Okay && character.IsNonPlayer)
            {
                creature.Side = CombatSide.Enemy;
                creature.Target = null;
                character.Side = 1;
            }
        }
    }


    public void EquipWeaponAndArmor(PoolCreature creature) =>
        PoolArming.Arm(
            creature, items, () => targets.CountTargets(creature, 1, false), () => RecalcAttacksLeft(creature),
            (item, putAway) => effects.ItemReadied(creature, item, putAway));

    public bool AiMoveAttack(PoolCreature creature) => computer.AiMoveAttack(creature);

    public bool IsHelpless(PoolCreature creature) => creature.IsHeld;

    public bool HasRangedWeapon(PoolCreature creature) => RangedWeaponRules.HasRangedWeapon(Slots(creature), items);

    // OVL24.PAS:546-552 (RemoveExtraDeathAffects), at the start of each morale check (OVL09.PAS:715).
    public void RemoveAiEffects(PoolCreature creature)
    {
        effects.RemoveEffect(creature, PoolEffectTables.Id(0x4A));
        effects.RemoveEffect(creature, PoolEffectTables.Id(0x4B));
    }

    public byte AdjustMorale(PoolCreature creature, byte morale) => effects.AdjustMorale(creature, morale);

    public byte HighestEnemyMovement(PoolCreature creature) => reactions.HighestEnemyMovement(creature);

    // OVL09.PAS:750-762, DropCombatant(Who, 4, 'Surrenders'), and OVL13.PAS:520, 'Got Away'.
    public void Surrender(PoolCreature creature, CreatureStatus status)
    {
        if (!creature.Character.InPlay)
        {
            return;
        }

        // OVL24.PAS:509: the view is centred on the creature.
        Cues.Focus(creature.X, creature.Y);
        Cues.CreatureMessage(creature, status == CreatureStatus.Running ? "Got Away" : "Surrenders", true);
        creature.IconSize = 0;
        creature.Character.Status = status;
        // OVL24.PAS:521-522, DropCombatant: the death affects, charm among them.
        effects.RemoveEffectsAtZeroHitPoints(creature);
        if (status != CreatureStatus.Running)
        {
            Character(creature).CurrentHitPoints = 0;
        }

        CombatAi<PoolCreature>.EndActions(creature);
    }

    public int MapFacing => settings.Facing;

    public AiProbe Probe(PoolCreature creature, int direction) => movement.Probe(creature, direction);

    public bool RollSavingThrow(PoolCreature creature) => RollSavingThrow(creature, 0, 0);

    // OVL09.PAS:400-401: 'Move/Attack, Move Left = n' stands while the computer's step is shown.
    private int? moveLine;

    public void ShowMovePrompt(int steps) => moveLine = steps;

    // The shared step asks only for a shield, to let a mage with one close in; here a mage never does (OVL09.PAS:415).
    public bool HasEquipped(PoolCreature creature, int slot) => false;

    public byte DirectionToward(PoolCreature creature, PoolCreature? target) => target is null
        ? (byte)CombatGeometry.DirectionToward(creature.X, creature.Y, 0, 0)
        : (byte)AttackFacing.Toward(creature, target);

    public bool AttemptFlee(PoolCreature creature) => reactions.AttemptFlee(creature);

    public void BeginStep(PoolCreature creature, int direction, bool movementOption)
    {
        creature.Facing = (GridDirection)direction;
        reactions.AttacksOfOpportunity(creature, direction);
    }

    public void MoveCreature(PoolCreature creature) => reactions.MoveCreature(creature);

    public void ConsiderTerrainEffectsAfterStep(PoolCreature creature) => ApplyCloud(creature);

    public void TriggerMonsterSpecial(PoolCreature creature) => effects.Trigger(EffectCondition.MonsterSpecial, creature);

    public bool BandageDyingForAi() => false;

    // OVL09.PAS:571-575: one less than the readied weapon's range, and 1 for a range of 0 or 1.
    public byte WeaponRange(PoolCreature creature) =>
        Slots(creature)[0] is { } weapon && items[weapon.Type].Range > 1
            ? (byte)(items[weapon.Type].Range - 1)
            : (byte)1;

    public bool CanTarget(PoolCreature creature, PoolCreature target) => targets.CanTarget(creature, target, false);

    public bool WalkLine(PoolCreature creature, PoolCreature target, ref ushort distance) =>
        movement.WalkLine(creature, target, ref distance);

    public int CountTargets(PoolCreature creature, byte range) => targets.CountTargets(creature, range, false);

    public PoolCreature TargetAt(int pick) =>
        targets.TargetIndices[pick - 1] ?? throw new InvalidOperationException("The target was struck out of the list.");

    public bool HasThrowableWeapon(PoolCreature creature) => RangedWeaponRules.HasThrowableWeapon(Slots(creature), items);

    public byte Distance(PoolCreature creature, PoolCreature target) => targets.Distance(creature, target);

    // OVL09.PAS:598: the view is kept within two cells of the attacker's cell toward the target.
    public void ScrollViewToward(PoolCreature creature, PoolCreature target)
    {
        var toward = CombatGeometry.DirectionToward(creature.X, creature.Y, target.X, target.Y);
        var (x, y) = CombatScroll.Beside(creature.X, creature.Y, toward);
        Cues.Focus(x, y, 2, 2);
    }

    // OVL13.PAS:595-645, SweepEnemies.
    public bool SweepAttack(PoolCreature creature, PoolCreature target) =>
        SweepAttackRules.TrySweep(
            creature, target, targets, HighestLevel, () => Cues.CreatureMessage(creature, "sweeps", true),
            foe => attacks.MakeAttack(creature, foe, false, null));

    public void NoteAttackDirection(PoolCreature creature, PoolCreature target) => AttackFacing.Note(creature, target);

    public bool FindDamagingRangedWeapon(PoolCreature creature) =>
        RangedWeaponRules.FindDamagingRangedWeapon(Slots(creature), items, out _);

    public bool MakeAttack(PoolCreature creature, PoolCreature target, bool ranged) =>
        attacks.MakeComputerAttack(creature, target, ranged);

    // The attacks.

    public PoolCreature? SetCurrentCreature(PoolCreature? creature)
    {
        var previous = effects.State.CurrentCreature;
        effects.State.CurrentCreature = creature;
        return previous;
    }

    public void RemoveInvisibility(PoolCreature creature) => effects.RemoveInvisibility(creature);

    public sbyte PartyThac0Modifier => settings.PartyHitBonus;

    public sbyte MonsterThac0Modifier => settings.MonsterHitBonus;

    public void TeamMemberDown(int side)
    {
    }

    // OVL13.PAS:952-958 (PoR): a defender in or out of view turns toward the attacker alike, so the view does not matter.
    public bool IconVisible(PoolCreature creature) => true;

    public void CreatureDowned(PoolCreature creature)
    {
        report.GoesDown(creature, false);
        report.Fall(creature, fight.Map);
    }

    public void AnimateMissile(PoolCreature attacker, PoolCreature defender, Item weapon)
    {
        Fly(PoolMissile.Plan(weapon.Type, attacker, defender));
    }

    private void Fly(FlightPath? flight)
    {
        if (flight is not null)
        {
            Flights.Add(flight);
            Present?.Invoke();
        }
    }

    /// <summary>The missiles that flew since the screen last asked.</summary>
    public List<FlightPath> Flights { get; } = [];

    // The player's attack, by the aim menu or by walking into an enemy.
    internal bool MakePlayerAttack(PoolCreature attacker, PoolCreature foe) => attacks.MakePlayerAttack(attacker, foe);

    public void ShowAttack(PoolCreature attacker, PoolCreature defender, int manner, byte shownDamage, bool hit) =>
        report.Attack(attacker, defender, manner, shownDamage, hit);

    public void AttackReported() => Cues.ClearWindow();

    // The moves.

    // OVL13.PAS:413-490, PartingShots: a shooter strikes too.
    bool IMoveReactionServices<PoolCreature>.HasRangedWeapon(PoolCreature creature) => false;

    // OVL13.PAS:413-493, PartingShots: an enemy holding or draining (affect $4A or $4B) does not strike, a panicked one does.
    bool IMoveReactionServices<PoolCreature>.IsEntangled(PoolCreature creature) =>
        PoolEffectEngine.Affect(creature, 0x4A) is not null || PoolEffectEngine.Affect(creature, 0x4B) is not null;

    bool IMoveReactionServices<PoolCreature>.PanickedStrikes => true;

    bool IMoveReactionServices<PoolCreature>.HasNoFirstAttack(PoolCreature creature) => Character(creature).Attacks == 0;

    void IMoveReactionServices<PoolCreature>.MeleeAttack(PoolCreature attacker, PoolCreature defender, bool fromBehind) =>
        attacks.MakeAttack(attacker, defender, fromBehind, null);

    void IMoveReactionServices<PoolCreature>.GetAway(PoolCreature creature) => Surrender(creature, CreatureStatus.Running);

    void IMoveReactionServices<PoolCreature>.EscapeBlocked() =>
        Cues.Add(new CombatCue<PoolCreature>(null, "Escape is blocked", false, false, true, BottomLine: true));

    void IMoveReactionServices<PoolCreature>.Stepped(PoolCreature creature, int fromX, int fromY)
    {
        Steps.Add(new(creature, fromX, fromY, creature.X, creature.Y, Character(creature).QuickFight, Shown: true) { MovesLeft = moveLine });
        moveLine = null;
        Present?.Invoke();
    }
}
