namespace ModernGoldBox.Core.Combat;

/// <summary>What one arrow of the move menu did (combat.pas:MoveMenu, 450-540).</summary>
public enum MoveOutcome
{
    /// <summary>The creature stepped, or stays put because it was helpless or fell; <see cref="ManualActions.TurnOver"/> says whether its turn is over.</summary>
    Stepped,

    /// <summary>The step costs more than the movement left: the bottom line "cant go there".</summary>
    CantGoThere,

    /// <summary>The arrow points off the arena: the question "flee ?".</summary>
    AskFlee,

    /// <summary>A creature stands there: the move attacks it (<see cref="ManualActions.Foe"/>).</summary>
    Foe,
}

/// <summary>What an attack on a creature did (combat.pas:MeleeAttack, 543-560; cbtacts.pas:ConfirmAttackTarget).</summary>
public enum AttackOutcome
{
    /// <summary>The attack was made.</summary>
    Made,

    /// <summary>A ranged weapon that cannot be thrown: the bottom line "not with that weapon".</summary>
    NotWithWeapon,

    /// <summary>The target is an ally of the attacker: the question "attack ally? ".</summary>
    AskAttackAlly,
}

/// <summary>Where an aim landed (cbtacts.pas:TAimResult): the creature, if any, and the cell.</summary>
public readonly record struct AimResult<TCreature>(TCreature? Target, int X, int Y)
    where TCreature : CombatCreature;

/// <summary>
/// The player's turn with no screen: the move menu's steps, the aim menu's targets and cursor, the attack and the commands that end a
/// turn (combat.pas and cbtacts.pas, DKK line numbers). What the computer's turn also asks is answered by the game's
/// <see cref="ICombatAiServices{TCreature}"/>; a game derives from this to answer the rest.
/// </summary>
public abstract class ManualActions<TCreature>(
    CombatLoop<TCreature> loop, IReadOnlyList<TCreature> creatures, ICombatPolicy policy, ICombatAiServices<TCreature> turns)
    where TCreature : CombatCreature
{
    private const int Cell = 2;

    // What the game answers.

    protected virtual AiProbe Probe(TCreature creature, int direction) =>
        turns.Probe(creature, direction);

    protected virtual void BeginStep(TCreature creature, int direction) =>
        turns.BeginStep(creature, direction, false);

    /// <summary>The player's own step: the move menu draws it and scrolls the view itself.</summary>
    protected virtual void MoveOwnStep(TCreature creature) =>
        turns.MoveCreature(creature);

    protected virtual void ConsiderTerrainEffects(TCreature creature) =>
        turns.ConsiderTerrainEffectsAfterStep(creature);

    protected virtual bool IsHelpless(TCreature creature) =>
        turns.IsHelpless(creature);

    protected virtual bool AttemptFlee(TCreature creature) =>
        turns.AttemptFlee(creature);

    protected virtual bool HasRangedWeapon(TCreature creature) =>
        turns.HasRangedWeapon(creature);

    protected virtual bool HasThrowableWeapon(TCreature creature) =>
        turns.HasThrowableWeapon(creature);

    protected virtual bool FindDamagingRangedWeapon(TCreature creature) =>
        turns.FindDamagingRangedWeapon(creature);

    protected virtual byte WeaponRange(TCreature creature) =>
        turns.WeaponRange(creature);

    protected virtual bool SweepAttack(TCreature attacker, TCreature foe) =>
        turns.SweepAttack(attacker, foe);

    protected virtual void NoteAttackDirection(TCreature attacker, TCreature foe) =>
        turns.NoteAttackDirection(attacker, foe);

    /// <summary>The attack; true when the turn is over.</summary>
    protected abstract bool MakeManualAttack(TCreature attacker, TCreature foe);

    protected abstract IEnumerable<TCreature> BuildTargetList(TCreature creature, byte range);

    protected virtual bool CanTarget(TCreature creature, TCreature target) =>
        turns.CanTarget(creature, target);

    protected abstract bool CanTargetAllowingAllies(TCreature creature, TCreature target);

    /// <summary>
    /// cbtacts.pas:AimTargetMenu: the walk from the aimer's cell to the target's with the ground ignored, its doubled distance.
    /// </summary>
    protected virtual int HalfSquares(TCreature creature, TCreature target) =>
        GridLineWalker.Walk(new GridPoint(creature.X, creature.Y), new GridPoint(target.X, target.Y), 255, 0, _ => 0)
            .DoubledDistance;

    protected virtual int CountTargets(TCreature creature, byte range) =>
        turns.CountTargets(creature, range);

    protected abstract bool WalkLine(TCreature creature, int x, int y, ref ushort walked);

    protected abstract (byte Creature, byte Terrain) ArenaContents(int x, int y);

    /// <summary>The creature lying on a cell, or null.</summary>
    protected abstract TCreature? LyingAt(int x, int y);

    protected abstract bool IsQuickFighting(TCreature creature);

    protected abstract void SetQuickFighting(TCreature creature, bool quick);

    /// <summary>A character of the player's own, which the space bar takes back.</summary>
    protected abstract bool IsPlayerCharacter(TCreature creature);

    /// <summary>The party has attacked one of its own.</summary>
    protected abstract void NoteAllyAttacked();

    /// <summary>charhlp.pas:Guard.</summary>
    protected virtual bool GuardCreature(TCreature creature) =>
        CombatAi<TCreature>.Guard(creature, turns);

    protected abstract bool BandageDying(bool bandage);

    /// <summary>The computer plays the creature's turn.</summary>
    protected abstract void PlayByComputer(TCreature creature);

    /// <summary>The creature a move bumped into (<see cref="MoveOutcome.Foe"/>).</summary>
    public TCreature? Foe { get; private set; }

    /// <summary>The creature's turn is over after the last action (MoveMenu's done).</summary>
    public bool TurnOver { get; protected set; }

    /// <summary>combat.pas:ManualControl (293, 321-370): each command starts with done = False; a command that does not end the turn (Done, Exit, Speed) leaves it so.</summary>
    public void BeginCommand() => TurnOver = false;

    /// <summary>
    /// The creature's place when a move menu opens, for <see cref="Undo"/> (combat.pas:MoveMenu, 478-486): its movement, facing and cell.
    /// </summary>
    public sealed record MoveStart(byte Movement, GridDirection Facing, int X, int Y);

    public MoveStart BeginMove(TCreature creature) => new(creature.Movement, creature.Facing, creature.X, creature.Y);

    /// <summary>combat.pas:MoveMenu's UndoMove (469-477): the creature goes back to where the menu opened, with its movement and facing.</summary>
    public void Undo(TCreature creature, MoveStart start)
    {
        creature.Movement = start.Movement;
        creature.X = start.X;
        creature.Y = start.Y;
        creature.Facing = start.Facing;
        TurnOver = false;
    }

    /// <summary>
    /// combat.pas:MoveMenu (450-540), one arrow: the creature turns that way and, by what lies there, bumps a creature, asks to flee off the arena,
    /// is refused for the cost, or takes its attacks of opportunity and steps.
    /// </summary>
    public MoveOutcome Move(TCreature creature, int direction)
    {
        TurnOver = false;
        Foe = null;
        creature.Facing = (GridDirection)direction;
        var probe = Probe(creature, direction);
        if (probe.CreatureIndex > 0)
        {
            Foe = creatures[probe.CreatureIndex - 1];
            return MoveOutcome.Foe;
        }
        if (probe.Terrain == 0)
        {
            return MoveOutcome.AskFlee;
        }
        var terrain = policy.GetTerrain(probe.Terrain);
        var cost = terrain.MovementCost == CombatTerrain.Impassable ? 255 : terrain.MovementCost * ((direction & 1) != 0 ? 3 : 2);
        if (cost > creature.Movement)
        {
            return MoveOutcome.CantGoThere;
        }
        // SOURCE DEFECT: possible, not yet reviewed. DKK combat.pas:527-533, CoK combat.pas:484-490: a creature paralyzed by a free attack
        // is not checked for before the step, so it still takes that step and only then loses its turn. The port does the same.
        BeginStep(creature, direction);
        if (!creature.Character.InPlay)
        {
            TurnOver = CombatAi<TCreature>.EndActions(creature);
            return MoveOutcome.Stepped;
        }
        if (creature.Movement > 0)
        {
            MoveOwnStep(creature);
        }
        if (!creature.Character.InPlay)
        {
            TurnOver = CombatAi<TCreature>.EndActions(creature);
        }
        ConsiderTerrainEffects(creature);
        if (IsHelpless(creature))
        {
            TurnOver = CombatAi<TCreature>.EndActions(creature);
        }
        return MoveOutcome.Stepped;
    }

    /// <summary>The end of the move menu (combat.pas:536): under 2 movement left counts as none.</summary>
    public static void EndMove(TCreature creature)
    {
        if (creature.Movement < 2)
        {
            creature.Movement = 0;
        }
    }

    /// <summary>cbtacts.pas:AttemptFlee, for the answer yes to "flee ?": the turn is over either way.</summary>
    public bool Flee(TCreature creature) => TurnOver = AttemptFlee(creature);

    /// <summary>
    /// combat.pas:MeleeAttack (543-560): refused with a ranged weapon that cannot be thrown; an ally asks first (<paramref name="allyConfirmed"/>
    /// is the answer to that question); then the attack is made.
    /// </summary>
    public AttackOutcome MeleeAttack(TCreature attacker, TCreature foe, bool allyConfirmed)
    {
        TurnOver = false;
        if (HasRangedWeapon(attacker) && !HasThrowableWeapon(attacker))
        {
            return AttackOutcome.NotWithWeapon;
        }
        return Attack(attacker, foe, allyConfirmed, sweep: true);
    }

    /// <summary>cbtacts.pas:ConfirmAttackTarget (aim menu, attack mode): the attack on the chosen target.</summary>
    public AttackOutcome AimAttack(TCreature attacker, TCreature target, bool allyConfirmed) =>
        Attack(attacker, target, allyConfirmed, sweep: true);

    // cbtacts.pas:CheckAttackAlly (1382-): a creature of the other side, or any attack by a quick-fighting one, needs no question; an attack on
    // an ally records that the party attacked one. Then SweepAttack, else NoteAttackDirection and MakeAttack.
    private AttackOutcome Attack(TCreature attacker, TCreature foe, bool allyConfirmed, bool sweep)
    {
        var enemy = foe.Side != attacker.Side;
        if (!enemy && !IsQuickFighting(attacker))
        {
            if (!allyConfirmed)
            {
                return AttackOutcome.AskAttackAlly;
            }
            NoteAllyAttacked();
        }
        attacker.Target = foe;
        if (sweep && SweepAttack(attacker, foe))
        {
            TurnOver = true;
            return AttackOutcome.Made;
        }
        NoteAttackDirection(attacker, foe);
        TurnOver = MakeManualAttack(attacker, foe);
        return AttackOutcome.Made;
    }

    /// <summary>
    /// cbtacts.pas:CombatAimMenu's BuildAimTargets (1721-1745): the creatures the aimer may target, nearest first (the aimer itself is first at
    /// distance 0), and the index of its current target (0 when it has none).
    /// </summary>
    public (IReadOnlyList<TCreature> Targets, int Selected) AimTargets(TCreature creature)
    {
        var targets = BuildTargetList(creature, 255).Where(candidate => CanTarget(creature, candidate)).ToList();
        var selected = Math.Max(0, targets.FindIndex(candidate => ReferenceEquals(candidate, creature.Target)));
        return (targets, selected);
    }

    /// <summary>The weapon's range, or 1 (cbtacts.pas:1700-1707).</summary>
    public byte AimRange(TCreature creature)
    {
        var range = WeaponRange(creature);
        return range is 0 or 255 ? (byte)1 : range;
    }

    /// <summary>The distance in whole squares from the creature to another (the aim menu's "range = ").</summary>
    public int Distance(TCreature creature, TCreature target) => HalfSquares(creature, target) / Cell;

    /// <summary>cbtacts.pas:AimTargetMenu (3): whether Target is offered: in range, and a ranged weapon that can fire.</summary>
    public bool CanAimAt(TCreature creature, TCreature target)
    {
        if (ReferenceEquals(creature, target) || AimRange(creature) < Distance(creature, target))
        {
            return false;
        }
        if (!HasRangedWeapon(creature))
        {
            return true;
        }
        return FindDamagingRangedWeapon(creature) && (CountTargets(creature, 1) == 0 || HasThrowableWeapon(creature));
    }

    /// <summary>charhlp.pas:Guard (1455-1462): the creature's actions end and it guards.</summary>
    public bool Guard(TCreature creature) => TurnOver = GuardCreature(creature);

    /// <summary>charhlp.pas:EndActions.</summary>
    public bool End(TCreature creature) => TurnOver = CombatAi<TCreature>.EndActions(creature);

    /// <summary>charhlp.pas:BandageDying(True) and EndActions.</summary>
    public bool Bandage(TCreature creature)
    {
        BandageDying(true);
        return End(creature);
    }

    /// <summary>combat.pas:ClearTarget and the Quick command (368-374): the creature goes on quick-fight and its AI plays out the turn.</summary>
    public void Quick(TCreature creature)
    {
        ClearTarget(creature);
        PlayByComputer(creature);
        TurnOver = true;
    }

    /// <summary>
    /// combat.pas:ManualControl, Alt-Q and Alt-A (352-357): every creature goes on quick-fight (ClearTarget) and the creature's turn is played again by the computer.
    /// </summary>
    public void QuickAll(TCreature creature)
    {
        creature.Initiative = 20;
        foreach (var other in creatures)
        {
            ClearTarget(other);
        }
        PlayByComputer(creature);
        TurnOver = true;
    }

    /// <summary>combat.pas:ClearTarget (437-446): quick-fight on, and a target of its own side dropped.</summary>
    public void ClearTarget(TCreature creature)
    {
        SetQuickFighting(creature, true);
        if (creature.Target is { } target && target.Side == creature.Side)
        {
            creature.Target = null;
        }
    }

    /// <summary>combat.pas:ManualControl, Delay (375-385).</summary>
    public void Delay(TCreature creature)
    {
        loop.DelayToEnd(creature);
        TurnOver = true;
    }

    /// <summary>combat.pas:ManualControl, the space bar (395-401): every player character stops quick-fighting.</summary>
    public void StopQuickFighting()
    {
        foreach (var creature in creatures.Where(IsPlayerCharacter))
        {
            SetQuickFighting(creature, false);
        }
    }

    /// <summary>What a cast still needs from the player (see <see cref="Cast"/>).</summary>
    public enum CastStatus
    {
        /// <summary>The cast ran (or was begun): <see cref="TurnOver"/> says whether the turn ended.</summary>
        Done,

        /// <summary>The next target is needed: an aim (<see cref="CastStep.GroundOk"/> when an empty cell may be chosen), or null to give up.</summary>
        NeedAim,

        /// <summary>The aim was given up: "abort the spell?" (a yes spends the spell, a no aims again).</summary>
        NeedAbort,

        /// <summary>Fire Shield's menu (magic.pas:SpellFireShield): 0 for hot flames, 1 for cold, anything else leaves the menu.</summary>
        NeedFlame,
    }

    /// <summary>The outcome of one try of a cast.</summary>
    /// <param name="Refusal">What to say about the last pick before asking for another.</param>
    public readonly record struct CastStep(CastStatus Status, bool GroundOk, string? Refusal = null);

    /// <summary>One answer to a cast's questions: an aim (null when given up) or a yes/no.</summary>
    public readonly record struct CastAnswer(AimResult<TCreature>? Aim, bool Yes, int Flame = -1);

    /// <summary>One creature a turn affected: it ran away, or was destroyed.</summary>
    public readonly record struct TurnedCreature(TCreature Creature, bool Destroyed);

    /// <summary>What lies under the aim cursor (see <see cref="CursorAt"/>).</summary>
    /// <param name="InLine">A clear line reaches the cell.</param>
    /// <param name="TargetOk">The cell may be chosen.</param>
    /// <param name="Target">The creature, or the one lying there, on the cell.</param>
    /// <param name="Distance">The distance in squares.</param>
    public readonly record struct CursorCell(bool InLine, bool TargetOk, TCreature? Target, int Distance);

    /// <summary>
    /// cbtacts.pas:ManualAimCursor (1517-1620), the rules for one cell: it is a valid target when a clear line reaches it, it is within
    /// <paramref name="range"/>, it can be entered, and it holds a creature the aimer may target (or open ground, when
    /// <paramref name="emptyOk"/>). For an attack the aimer itself, a corpse, and a creature its ranged weapon cannot fire at are not.
    /// </summary>
    public CursorCell CursorAt(TCreature creature, int x, int y, byte range, bool attackMode, bool emptyOk, bool creatureOk)
    {
        ushort walked = 255;
        var inLine = WalkLine(creature, x, y, ref walked);
        var ok = inLine;
        var (slot, terrain) = ArenaContents(x, y);
        TCreature? target = null;
        if (inLine)
        {
            if (slot > 0)
            {
                target = creatures[slot - 1];
            }
            else if (terrain == policy.SpecialTerrains.Corpse)
            {
                target = LyingAt(x, y);
            }
        }
        var distance = walked / 2;
        if (range < distance || !policy.GetTerrain(terrain).IsPassable)
        {
            ok = false;
        }
        if (target is not null)
        {
            if (!CanTargetAllowingAllies(creature, target) || !creatureOk)
            {
                ok = false;
            }
            if (attackMode)
            {
                if (ReferenceEquals(creature, target) || (slot == 0 && terrain == policy.SpecialTerrains.Corpse))
                {
                    ok = false;
                }
                else if (HasRangedWeapon(creature)
                    && (!FindDamagingRangedWeapon(creature) || (CountTargets(creature, 1) > 0 && !HasThrowableWeapon(creature))))
                {
                    ok = false;
                }
            }
        }
        else if (!emptyOk)
        {
            ok = false;
        }
        return new CursorCell(inLine, ok, target, distance);
    }
}
