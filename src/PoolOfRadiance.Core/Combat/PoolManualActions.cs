using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Combat;

/// <summary>The player's turns (OVL08.PAS:PlayerTurn), which the screen supplies; each yields while it waits for keys.</summary>
public interface IPoolManualControl
{
    IEnumerable<bool> Turn(CombatCreature creature, ICombatCommands<CombatCreature> actions);

    IEnumerable<bool> ContinueBattle(Action<bool> answer);
}

/// <summary>The words of the combat menu (OVL08.PAS:CombatMenu), in the order <c>CommandChoices</c> numbers them.</summary>
public enum PoolCombatWord
{
    Move, View, Aim, Use, Cast, Turn, Quick, Done,
}

/// <summary>
/// The player's commands (OVL08.PAS:PlayerTurn, MoveCharacter, EndTurnMenu and OVL13.PAS:RunAimTargets) on the shared
/// <see cref="ManualActions{TCreature}"/>.
/// </summary>
// Unimplemented: View, Use and Cast, so they are not offered; a ranged attack; and the brawl an attack on an ally
// starts, which moves the computer's members to the monsters' side (OVL13.PAS:1083-1108).
public sealed class PoolManualActions : ManualActions<CombatCreature>, ICombatCommands<CombatCreature>
{
    private readonly PoolFightServices fight;

    internal PoolManualActions(PoolFightServices fight, CombatLoop<CombatCreature> loop)
        : base(loop, fight.Fight.Creatures, fight.Fight.Arena.Policy) => this.fight = fight;

    // OVL08.PAS:282-305.
    public IReadOnlyList<int> CommandChoices(CombatCreature creature)
    {
        List<int> choices = [];
        if (creature.Movement > 0)
        {
            choices.Add((int)PoolCombatWord.Move);
        }

        choices.Add((int)PoolCombatWord.Aim);
        if (CanTurnUndead(creature))
        {
            choices.Add((int)PoolCombatWord.Turn);
        }

        choices.AddRange([(int)PoolCombatWord.Quick, (int)PoolCombatWord.Done]);
        return choices;
    }

    /// <summary>OVL08.PAS:449-482: what the Done menu offers, as its Guard and Bandage words are conditional.</summary>
    public bool CanBandage => fight.Fight.Map.BandageDying(false);

    public string? WeaponName(CombatCreature creature) => null;

    public void VictoryCheat()
    {
    }

    public IReadOnlyList<CombatCreature> Yell(CombatCreature creature) => [];

    public void AfterView(CombatCreature creature) => fight.RecalcAttacksLeft(creature);

    // OVL08.PAS:282-305: a cleric who has not turned in this fight.
    public bool CanTurnUndead(CombatCreature creature) => creature.TurnAttempts == 0 && fight.CanTurnUndead(creature);

    public IReadOnlyList<TurnedCreature> TurnUndead(CombatCreature creature)
    {
        List<TurnedCreature> affected = [];
        fight.Turn(
            creature,
            target => affected.Add(new(target, false)),
            target => affected.Add(new(target, true)));
        TurnOver = CombatAi<CombatCreature>.EndActions(creature);
        return affected;
    }

    public IReadOnlyList<byte> CastableSpells(CombatCreature creature) => [];

    public bool CanCastInCombat(byte spell) => false;

    public byte SpellRange(CombatCreature creature, byte spell) => 0;

    public CastStep Cast(CombatCreature creature, byte spell, IReadOnlyList<CastAnswer> answers) =>
        new(CastStatus.Done, false);

    public bool MayUseItems(CombatCreature creature) => false;

    public IReadOnlyList<byte> ItemSpells(CombatCreature creature, int itemIndex) => [];

    public bool MayCastFromItem(CombatCreature creature, int itemIndex) => false;

    public CastStep UseItem(CombatCreature creature, int itemIndex, byte spell, IReadOnlyList<CastAnswer> answers) =>
        new(CastStatus.Done, false);

    protected override AiProbe Probe(CombatCreature creature, int direction) => fight.Probe(creature, direction);

    protected override void BeginStep(CombatCreature creature, int direction) => fight.BeginStep(creature, direction, false);

    protected override void MoveOwnStep(CombatCreature creature) => fight.MoveCreature(creature);

    protected override void ConsiderTerrainEffects(CombatCreature creature) => fight.ConsiderTerrainEffectsAfterStep(creature);

    protected override bool IsHelpless(CombatCreature creature) => fight.IsHelpless(creature);

    protected override bool AttemptFlee(CombatCreature creature) => fight.AttemptFlee(creature);

    protected override bool HasRangedWeapon(CombatCreature creature) => fight.HasRangedWeapon(creature);

    protected override bool HasThrowableWeapon(CombatCreature creature) => fight.HasThrowableWeapon(creature);

    protected override bool FindDamagingRangedWeapon(CombatCreature creature) => fight.FindDamagingRangedWeapon(creature);

    protected override byte WeaponRange(CombatCreature creature) => fight.WeaponRange(creature);

    protected override bool SweepAttack(CombatCreature attacker, CombatCreature foe) => fight.SweepAttack(attacker, foe);

    protected override void NoteAttackDirection(CombatCreature attacker, CombatCreature foe) =>
        fight.NoteAttackDirection(attacker, foe);

    protected override bool MakeManualAttack(CombatCreature attacker, CombatCreature foe) =>
        fight.MakeAttack(attacker, foe, false);

    protected override IEnumerable<CombatCreature> BuildTargetList(CombatCreature creature, byte range) =>
        fight.Targets.BuildTargetList(creature, range).Select(entry => entry.Target);

    protected override bool CanTarget(CombatCreature creature, CombatCreature target) => fight.CanTarget(creature, target);

    protected override bool CanTargetAllowingAllies(CombatCreature creature, CombatCreature target) =>
        fight.Targets.CanTarget(creature, target, true);

    // RES12.PAS:DistanceToTarget: the walk from one to the other with the ground ignored.
    protected override int HalfSquares(CombatCreature creature, CombatCreature target) =>
        GridLineWalker.Walk(new GridPoint(creature.X, creature.Y), new GridPoint(target.X, target.Y), 255, 0, _ => 0)
            .DoubledDistance;

    protected override int CountTargets(CombatCreature creature, byte range) => fight.CountTargets(creature, range);

    protected override bool WalkLine(CombatCreature creature, int x, int y, ref ushort walked) =>
        fight.Movement.WalkLine(creature, x, y, ref walked);

    protected override (byte Creature, byte Terrain) ArenaContents(int x, int y) => fight.Fight.Map.GetArenaContents(x, y);

    protected override CombatCreature? LyingAt(int x, int y) =>
        fight.Fight.Downed.FirstOrDefault(body => body.X == x && body.Y == y)?.Creature;

    protected override bool IsQuickFighting(CombatCreature creature) => Character(creature).QuickFight;

    protected override void SetQuickFighting(CombatCreature creature, bool quick) => Character(creature).QuickFight = quick;

    // OVL08.PAS:242-249: the space bar takes back those below $80.
    protected override bool IsPlayerCharacter(CombatCreature creature) => !Character(creature).IsNonPlayer;

    protected override void NoteAllyAttacked()
    {
    }

    protected override bool GuardCreature(CombatCreature creature) => CombatAi<CombatCreature>.Guard(creature, fight);

    protected override bool BandageDying(bool bandage) => fight.Fight.Map.BandageDying(bandage);

    protected override void PlayByComputer(CombatCreature creature) => fight.Computer.Control(creature);

    private static PoolCharacter Character(CombatCreature creature) => (PoolCharacter)creature.Character;
}
