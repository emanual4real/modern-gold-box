using ModernGoldBox.Core.Characters;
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

/// <summary>The commands as <c>CommandChoices</c> numbers them: the places of the shared menu's words.</summary>
public enum PoolCombatWord
{
    Move, Aim, Use, Cast, Turn, Guard, Quick, Delay, Bandage, Yell, View, Speed, End,
}

/// <summary>
/// The player's commands (OVL08.PAS:PlayerTurn, MoveCharacter, EndTurnMenu and OVL13.PAS:RunAimTargets) on the shared
/// <see cref="ManualActions{TCreature}"/>.
/// </summary>
// Unimplemented: Use and Cast, so they are not offered.
public sealed class PoolManualActions : ManualActions<CombatCreature>, ICombatCommands<CombatCreature>
{
    private readonly PoolFightServices fight;

    internal PoolManualActions(PoolFightServices fight, CombatLoop<CombatCreature> loop)
        : base(loop, fight.Fight.Creatures, fight.Fight.Arena.Policy, fight) => this.fight = fight;

    // OVL08.PAS:282-305, and EndTurnMenu's Guard and Bandage (449-482).
    // DECIDED (user, 2026-12-29): the Krynn games' one menu. OVL08.PAS:282-305 ends with Done, which asks a second menu
    // (449-482: Guard Delay Quit Bandage Speed Exit); its Quit is End here.
    public IReadOnlyList<int> CommandChoices(CombatCreature creature)
    {
        List<PoolCombatWord> choices = [];
        if (creature.Movement > 0)
        {
            choices.Add(PoolCombatWord.Move);
        }

        choices.Add(PoolCombatWord.Aim);
        if (CanTurnUndead(creature))
        {
            choices.Add(PoolCombatWord.Turn);
        }

        // OVL08.PAS:456: no Guard with a weapon that cannot strike in melee.
        if (!fight.HasRangedWeapon(creature) || fight.HasThrowableWeapon(creature))
        {
            choices.Add(PoolCombatWord.Guard);
        }

        choices.AddRange([PoolCombatWord.Quick, PoolCombatWord.Delay]);
        if (fight.Fight.Map.BandageDying(false))
        {
            choices.Add(PoolCombatWord.Bandage);
        }

        choices.AddRange([PoolCombatWord.View, PoolCombatWord.Speed, PoolCombatWord.End]);
        return [.. choices.Select(word => (int)word)];
    }

    // RES12.PAS:DrawCharacterPanel, 574-600: the readied weapon's line.
    public string? WeaponName(CombatCreature creature) => fight.WeaponName(creature);

    // OVL13.PAS:2095-2130, GodsIntervene: every monster is dead and off the map, a charmed member fighting for them too,
    // and every combatant's turn ends.
    // DECIDED (user, 2026-12-29): OVL13.PAS:2108 takes the cheat only with STING on the command line; the port takes it in
    // developer mode, as in the Krynn games. The screen checks that and shows the message.
    public void VictoryCheat()
    {
        foreach (var creature in fight.Fight.Creatures)
        {
            if (creature.Side == CombatSide.Enemy)
            {
                creature.Character.Status = CreatureStatus.Dead;
                creature.IconSize = 0;
            }

            CombatAi<CombatCreature>.EndActions(creature);
        }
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

    protected override bool MakeManualAttack(CombatCreature attacker, CombatCreature foe) =>
        fight.MakePlayerAttack(attacker, foe);

    protected override IEnumerable<CombatCreature> BuildTargetList(CombatCreature creature, byte range) =>
        fight.Targets.BuildTargetList(creature, range).Select(entry => entry.Target);

    protected override bool CanTargetAllowingAllies(CombatCreature creature, CombatCreature target) =>
        fight.Targets.CanTarget(creature, target, true);

    protected override bool WalkLine(CombatCreature creature, int x, int y, ref ushort walked) =>
        fight.Movement.WalkLine(creature, x, y, ref walked);

    protected override (byte Creature, byte Terrain) ArenaContents(int x, int y) => fight.Fight.Map.GetArenaContents(x, y);

    protected override CombatCreature? LyingAt(int x, int y) =>
        fight.Fight.Downed.FirstOrDefault(body => body.X == x && body.Y == y)?.Creature;

    protected override bool IsQuickFighting(CombatCreature creature) => Character(creature).QuickFight;

    protected override void SetQuickFighting(CombatCreature creature, bool quick) => Character(creature).QuickFight = quick;

    // OVL08.PAS:242-249: the space bar takes back those below $80.
    protected override bool IsPlayerCharacter(CombatCreature creature) => !Character(creature).IsNonPlayer;

    // OVL13.PAS:1564-1592, ConfirmAttackTarget: a brawl, in which those the computer runs turn on the party.
    protected override void NoteAllyAttacked()
    {
        fight.Fight.AllyAttacked = true;
        foreach (var creature in fight.Fight.Creatures)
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

    protected override bool BandageDying(bool bandage) => fight.Fight.Map.BandageDying(bandage);

    protected override void PlayByComputer(CombatCreature creature) => fight.Computer.Control(creature);

    private static PoolCharacter Character(CombatCreature creature) => (PoolCharacter)creature.Character;
}
