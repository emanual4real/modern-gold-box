using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Combat;

/// <summary>What the shared fight loop, computer turns, attacks and moves ask of Pool of Radiance.</summary>
internal sealed class PoolFightServices :
    ICombatLoopServices<CombatCreature>, ICombatAiServices<CombatCreature>, IAttackServices<CombatCreature, Item>,
    IMoveReactionServices<CombatCreature>
{
    // OVL13.PAS:209-214: a movement outside 1..$60 becomes 1.
    private const int HighestMovement = 0x60;

    private readonly PoolFight fight;
    private readonly PoolFightSettings settings;
    private readonly BaseItemTable items;
    private readonly IRandom random;
    private readonly CombatMovement<CombatCreature> movement;
    private readonly TargetFinder<CombatCreature> targets;
    private readonly PoolAttackResolver attacks;
    private readonly CombatMoveReactions<CombatCreature> reactions;
    private readonly PoolComputerTurn computer;
    private readonly AttackReport<CombatCreature> report;
    private byte hostileHpPercent;

    public PoolFightServices(PoolFight fight, PoolFightSettings settings, BaseItemTable items, IRandom random)
    {
        this.fight = fight;
        this.settings = settings;
        this.items = items;
        this.random = random;
        movement = new(fight.Arena, fight.Creatures);
        targets = new(fight.Arena, fight.Creatures, random, new NoTargetVeto<CombatCreature>()) { YellTarget = () => null };
        attacks = new(fight, targets, items, random, this);
        reactions = new(fight.Creatures, targets, movement, this, random);
        computer = new(this, fight.Arena.Policy, random);
        // Unimplemented: the combat sounds.
        // OVL13.PAS:322.
        report = new(Cues, new AttackSounds(0, 0, 0), "and is Dying");
        // A screen reads the cues, so the window clears are kept too.
        Cues.Added = () => Present?.Invoke();
        // OVL08.PAS:497.
        fight.Map.Bandaged = creature => Cues.CreatureMessage(creature, "is bandaged", true);
    }

    /// <summary>The steps made since the screen last asked.</summary>
    public List<MoveStep<CombatCreature>> Steps { get; } = [];

    /// <summary>The player's control of the party's turns; with none the computer plays every turn.</summary>
    public IPoolManualControl? Manual { get; set; }

    /// <summary>Told of each step and message as it happens, for a screen that shows them one by one.</summary>
    public Action? Present { get; set; }

    /// <summary>The space bar was pressed: the player takes the party back before the next turn.</summary>
    public bool ReleaseRequested { get; set; }

    public PoolManualActions Actions(CombatLoop<CombatCreature> loop) => actions ??= new(this, loop);

    private PoolManualActions? actions;

    internal PoolFight Fight => fight;

    internal CombatMovement<CombatCreature> Movement => movement;

    internal TargetFinder<CombatCreature> Targets => targets;

    internal PoolComputerTurn Computer => computer;

    internal CombatLoop<CombatCreature> Loop { get; set; } = null!;

    public CombatCueLog<CombatCreature> Cues { get; } = new();

    private static PoolCharacter Character(CombatCreature creature) => (PoolCharacter)creature.Character;

    // The loop.

    // Unimplemented: the clouds (ApplyCloudTile), which only spells make.
    public bool InStinkingCloud(CombatCreature creature) => false;

    // OVL13.PAS:532-574, RefreshAttacks: a ranged weapon with something to shoot has its own rate, no more than its
    // ammunition.
    public void RecalcAttacksLeft(CombatCreature creature)
    {
        var slots = Slots(creature);
        Item? ammunition = null;
        var shooting = RangedWeaponRules.HasRangedWeapon(slots, items) &&
            RangedWeaponRules.FindDamagingRangedWeapon(slots, items, out ammunition);
        var rate = shooting
            ? Math.Max(items[slots[0]!.Type].RateOfFire, AttackRateRules.MinimumRateOfFire)
            : Character(creature).Attacks;
        var count = AttackRateRules.AttacksFromRate(rate, fight.RoundNumber);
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

    private EquippedSlots Slots(CombatCreature creature) => PoolInventory.Slots(Character(creature), items);

    // Unimplemented: the movement effects (hook $12), so both rates are unchanged.
    public byte AdjustMoveAttackRate(CombatCreature creature, byte rate) => rate;

    // OVL13.PAS:199-221, ComputeMovement.
    public byte RecalcMovement(CombatCreature creature)
    {
        var moves = (int)Character(creature).Combat.Movement;
        if (creature.Side == CombatSide.Player)
        {
            moves = (byte)(moves + settings.PartyMovementBonus);
        }

        return (byte)((moves is < 1 or > HighestMovement ? 1 : moves) * 2);
    }

    public void PrepareFight() => fight.Map.CenterOnPartyHead();

    public void RecalcStats(CombatCreature creature) => PoolCombatValues.Recalculate(Character(creature), items);

    // Unimplemented: the affect hooks (RunAffectHooks), here and in the attacks.
    public void TriggerEffects(CombatCreature creature, int condition)
    {
    }

    public void BeginTurn(CombatCreature creature)
    {
        fight.Map.ScrollViewTo(creature.X, creature.Y, 2);
        RecalcStats(creature);
        // OVL08.PAS:136-153: the turn's creature takes the cursor and the panel before it acts.
        TurnBegun = creature;
        Present?.Invoke();
    }

    /// <summary>The creature whose turn began and has not been shown, or null.</summary>
    public CombatCreature? TurnBegun { get; set; }

    /// <summary>The readied weapon's name, or null.</summary>
    public string? WeaponName(CombatCreature creature) =>
        PoolInventory.Slots(Character(creature), items)[0] is { } weapon
            ? PoolItemNames.Build(weapon, readiedColumn: false, detectMagic: false)
            : null;

    public void Act(CombatCreature creature) => computer.Control(creature);

    // OVL08.PAS:158-161: QuickTurn for a member under the computer (Quick), else PlayerTurn.
    public IEnumerable<bool> ActSteps(CombatCreature creature)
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

    public void AdvanceRound() => fight.RoundsPassed++;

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

    public void ConsiderTerrainEffects(CombatCreature creature)
    {
    }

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

    public void RemoveEffectsAtZeroHitPoints(CombatCreature creature)
    {
    }

    public void FinishCleanup()
    {
    }

    public void AgingDeaths()
    {
    }

    public bool IsCharmed(CombatCreature creature) => false;

    // The computer's turn.

    public bool HasEffect(CombatCreature creature, EffectKind kind) => false;

    public byte NpcByte(CombatCreature creature) => Character(creature).Npc;

    public bool IsMage(CombatCreature creature) => Character(creature).Classes == ClassCombination.MagicUser;

    public int HighestLevel(CombatCreature creature) => Character(creature).HighestLevel;

    public int Intelligence(CombatCreature creature) => Character(creature).Score(Ability.Intelligence);

    // OVL09.PAS:127-139 and OVL08.PAS:282-305: a cleric.
    public bool CanTurnUndead(CombatCreature creature) => Character(creature).Level(CharacterClass.Cleric) > 0;

    public IReadOnlyList<byte> ItemSpells(CombatCreature creature) => [];

    public bool HasSpells(CombatCreature creature) => false;

    public bool ComputerCasts(CombatCreature creature, byte spell, IRandom random) => false;

    // Combat^.Turned: once a fight, so the shared test of attempts against this allows one.
    public int UndeadCount => 1;

    public bool AntiMagic => false;

    public bool MagicOn => false;

    public byte HostileHpPercent => hostileHpPercent;

    public byte MoraleBase => settings.Morale;

    public int EnemyTeamCount(CombatCreature creature) =>
        fight.Creatures.Count(other => other.Side != creature.Side && other.Character.InPlay);

    public bool AcquireTarget(CombatCreature creature, byte range, bool anyReachable, bool dropCurrent, bool allies) =>
        targets.AcquireTarget(creature, range, anyReachable, dropCurrent, allies);

    public bool CheckKeystroke(CombatCreature creature) => false;

    public void ClearMessages() => Cues.ClearWindow();

    // OVL09.PAS:103-104 and 728.
    public void PrintPanic(CombatCreature creature) => Cues.CreatureMessage(creature, "flees in panic", true);

    public void PrintForcedToFlee(CombatCreature creature) => Cues.CreatureMessage(creature, "is forced to flee", true);

    // RES12.PAS:1538.
    public void PrintGuarding() =>
        Cues.Add(new CombatCue<CombatCreature>(null, "Guarding", false, false, true, BottomLine: true));

    public void CastSpell(CombatCreature creature)
    {
    }

    public bool FindTurnUndeadTarget(CombatCreature creature, sbyte best) =>
        PoolTurnUndead.Select(EnemiesInSight(creature)) is not null;

    public void TurnUndead(CombatCreature creature)
    {
        // OVL13.PAS:701-757.
        Cues.CreatureMessage(creature, "turns undead...", true);
        var any = Turn(
            creature,
            target => Cues.CreatureMessage(target, "is turned", true),
            target => Cues.CreatureMessage(target, "Is destroyed", true));
        if (!any)
        {
            Cues.Add(new CombatCue<CombatCreature>(null, "Nothing Happens...", false, false, true, BottomLine: true));
        }
    }

    // The turning itself, for the computer and the player, who word it their own ways.
    internal bool Turn(CombatCreature creature, Action<CombatCreature> turned, Action<CombatCreature> destroyed)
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

    private List<CombatCreature> EnemiesInSight(CombatCreature creature)
    {
        targets.CountTargets(creature, 255, false);
        return [.. targets.TargetIndices.OfType<CombatCreature>()];
    }

    public bool AcceptsItemSpell(CombatCreature creature, byte spell, byte minimumPriority) => false;

    public void UseItem(CombatCreature creature, int itemIndex)
    {
    }

    public byte PickCastableSpell(CombatCreature creature) => 0;

    public byte SpellAiPriority(byte spell) => 0;

    public bool CastSpellCombat(CombatCreature creature, byte spell) => false;

    public void EquipWeaponAndArmor(CombatCreature creature) =>
        PoolArming.Arm(
            creature, items, () => targets.CountTargets(creature, 1, false), () => RecalcAttacksLeft(creature));

    public bool AiMoveAttack(CombatCreature creature) => computer.AiMoveAttack(creature);

    public bool IsHelpless(CombatCreature creature) => false;

    public bool HasRangedWeapon(CombatCreature creature) => RangedWeaponRules.HasRangedWeapon(Slots(creature), items);

    public void RemoveAiEffects(CombatCreature creature)
    {
    }

    public byte AdjustMorale(CombatCreature creature, byte morale) => morale;

    public byte HighestEnemyMovement(CombatCreature creature) => reactions.HighestEnemyMovement(creature);

    // OVL09.PAS:750-762, DropCombatant(Who, 4, 'Surrenders'), and OVL13.PAS:520, 'Got Away'.
    public void Surrender(CombatCreature creature, CreatureStatus status)
    {
        if (!creature.Character.InPlay)
        {
            return;
        }

        Cues.CreatureMessage(creature, status == CreatureStatus.Running ? "Got Away" : "Surrenders", true);
        creature.IconSize = 0;
        creature.Character.Status = status;
        if (status != CreatureStatus.Running)
        {
            Character(creature).CurrentHitPoints = 0;
        }

        CombatAi<CombatCreature>.EndActions(creature);
    }

    public int MapFacing => settings.Facing;

    public AiProbe Probe(CombatCreature creature, int direction) => movement.Probe(creature, direction);

    public bool RollSavingThrow(CombatCreature creature) => false;

    public void ShowMovePrompt(int steps)
    {
    }

    // The shared step asks only for a shield, to let a mage with one close in; here a mage never does (OVL09.PAS:415).
    public bool HasEquipped(CombatCreature creature, int slot) => false;

    public byte DirectionToward(CombatCreature creature, CombatCreature? target) => target is null
        ? (byte)CombatGeometry.DirectionToward(creature.X, creature.Y, 0, 0)
        : (byte)AttackFacing.Toward(creature, target);

    public bool AttemptFlee(CombatCreature creature) => reactions.AttemptFlee(creature);

    public void BeginStep(CombatCreature creature, int direction, bool movementOption)
    {
        creature.Facing = (GridDirection)direction;
        reactions.AttacksOfOpportunity(creature, direction);
    }

    public void MoveCreature(CombatCreature creature) => reactions.MoveCreature(creature);

    public void ConsiderTerrainEffectsAfterStep(CombatCreature creature)
    {
    }

    public void TriggerMonsterSpecial(CombatCreature creature)
    {
    }

    public bool BandageDyingForAi() => false;

    // OVL09.PAS:571-575: one less than the readied weapon's range, and 1 for a range of 0 or 1.
    public byte WeaponRange(CombatCreature creature) =>
        Slots(creature)[0] is { } weapon && items[weapon.Type].Range > 1
            ? (byte)(items[weapon.Type].Range - 1)
            : (byte)1;

    public bool CanTarget(CombatCreature creature, CombatCreature target) => targets.CanTarget(creature, target, false);

    public bool WalkLine(CombatCreature creature, CombatCreature target, ref ushort distance) =>
        movement.WalkLine(creature, target, ref distance);

    public int CountTargets(CombatCreature creature, byte range) => targets.CountTargets(creature, range, false);

    public CombatCreature TargetAt(int pick) =>
        targets.TargetIndices[pick - 1] ?? throw new InvalidOperationException("The target was struck out of the list.");

    public bool HasThrowableWeapon(CombatCreature creature) => RangedWeaponRules.HasThrowableWeapon(Slots(creature), items);

    public byte Distance(CombatCreature creature, CombatCreature target) => targets.Distance(creature, target);

    public void ScrollViewToward(CombatCreature creature, CombatCreature target)
    {
    }

    // OVL13.PAS:595-645, SweepEnemies.
    public bool SweepAttack(CombatCreature creature, CombatCreature target) =>
        SweepAttackRules.TrySweep(
            creature, target, targets, HighestLevel, () => Cues.CreatureMessage(creature, "sweeps", true),
            foe => attacks.MakeAttack(creature, foe, false, null));

    public void NoteAttackDirection(CombatCreature creature, CombatCreature target) => AttackFacing.Note(creature, target);

    public bool FindDamagingRangedWeapon(CombatCreature creature) =>
        RangedWeaponRules.FindDamagingRangedWeapon(Slots(creature), items, out _);

    public bool MakeAttack(CombatCreature creature, CombatCreature target, bool ranged) =>
        attacks.MakeComputerAttack(creature, target, ranged);

    // The attacks.

    public CombatCreature? SetCurrentCreature(CombatCreature? creature) => null;

    public void RemoveInvisibility(CombatCreature creature)
    {
    }

    public void RemoveSpell(CombatCreature creature, byte spell)
    {
    }

    public sbyte PartyThac0Modifier => settings.PartyHitBonus;

    public sbyte MonsterThac0Modifier => settings.MonsterHitBonus;

    public void TeamMemberDown(int side)
    {
    }

    public bool IconVisible(CombatCreature creature) => true;

    public void CreatureDowned(CombatCreature creature)
    {
        report.GoesDown(creature, false);
        report.Fall(creature, fight.Map);
    }

    public void AnimateMissile(CombatCreature attacker, CombatCreature defender, Item weapon)
    {
        if (PoolMissile.Plan(weapon.Type, attacker, defender) is { } flight)
        {
            Flights.Add(flight);
            Present?.Invoke();
        }
    }

    /// <summary>The missiles that flew since the screen last asked.</summary>
    public List<FlightPath> Flights { get; } = [];

    // The player's attack, by the aim menu or by walking into an enemy.
    internal bool MakePlayerAttack(CombatCreature attacker, CombatCreature foe) => attacks.MakePlayerAttack(attacker, foe);

    public void ShowAttack(CombatCreature attacker, CombatCreature defender, int manner, byte shownDamage, bool hit) =>
        report.Attack(attacker, defender, manner, shownDamage, hit);

    public void AttackReported() => Cues.ClearWindow();

    // The moves.

    // OVL13.PAS:413-490, PartingShots: a shooter strikes too.
    bool IMoveReactionServices<CombatCreature>.HasRangedWeapon(CombatCreature creature) => false;

    bool IMoveReactionServices<CombatCreature>.IsEntangled(CombatCreature creature) => false;

    bool IMoveReactionServices<CombatCreature>.HasNoFirstAttack(CombatCreature creature) => Character(creature).Attacks == 0;

    void IMoveReactionServices<CombatCreature>.MeleeAttack(CombatCreature attacker, CombatCreature defender, bool fromBehind) =>
        attacks.MakeAttack(attacker, defender, fromBehind, null);

    void IMoveReactionServices<CombatCreature>.GetAway(CombatCreature creature) => Surrender(creature, CreatureStatus.Running);

    void IMoveReactionServices<CombatCreature>.EscapeBlocked() =>
        Cues.Add(new CombatCue<CombatCreature>(null, "Escape is blocked", false, false, true, BottomLine: true));

    void IMoveReactionServices<CombatCreature>.Stepped(CombatCreature creature, int fromX, int fromY)
    {
        Steps.Add(new(creature, fromX, fromY, creature.X, creature.Y, Character(creature).QuickFight, Shown: true));
        Present?.Invoke();
    }
}
