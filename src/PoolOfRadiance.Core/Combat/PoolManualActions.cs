using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Combat.Spells;
using PoolOfRadiance.Core.Items;
using PoolOfRadiance.Core.Magic;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Combat;

/// <summary>The player's turns (OVL08.PAS:PlayerTurn), which the screen supplies; each yields while it waits for keys.</summary>
public interface IPoolManualControl
{
    IEnumerable<bool> Turn(PoolCreature creature, ICombatCommands<PoolCreature> actions);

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
public sealed class PoolManualActions : CastingManualActions<PoolCreature>, ICombatCommands<PoolCreature>
{
    private readonly PoolFightServices fight;

    internal PoolManualActions(PoolFightServices fight, CombatLoop<PoolCreature> loop)
        : base(loop, fight.Fight.Creatures, fight.Fight.Arena.Policy, fight) => this.fight = fight;

    // OVL08.PAS:282-305, and EndTurnMenu's Guard and Bandage (449-482).
    // DECIDED (user, 2026-12-29): the Krynn games' one menu. OVL08.PAS:282-305 ends with Done, which asks a second menu
    // (449-482: Guard Delay Quit Bandage Speed Exit); its Quit is End here.
    public IReadOnlyList<int> CommandChoices(PoolCreature creature)
    {
        List<PoolCombatWord> choices = [];
        if (creature.Movement > 0)
        {
            choices.Add(PoolCombatWord.Move);
        }

        choices.Add(PoolCombatWord.Aim);

        // OVL08.PAS:296: no Cast where no magic works.
        if (!fight.NoCasting && creature.CanCast && PoolCombatSpells.Memorized(creature).Count > 0)
        {
            choices.Add(PoolCombatWord.Cast);
        }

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
    public string? WeaponName(PoolCreature creature) => fight.WeaponName(creature);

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

            CombatAi<PoolCreature>.EndActions(creature);
        }
    }

    public IReadOnlyList<PoolCreature> Yell(PoolCreature creature) => [];

    public void AfterView(PoolCreature creature) => fight.RecalcAttacksLeft(creature);

    // OVL08.PAS:282-305: a cleric who has not turned in this fight.
    // DECIDED (user, 2026-12-30): and only in a fight with undead, as in the Krynn games; OVL08.PAS:298 offers Turn in
    // every fight.
    public bool CanTurnUndead(PoolCreature creature) => creature.TurnAttempts == 0 && fight.CanTurnUndead(creature) &&
        fight.Fight.Creatures.Any(other => ((PoolCharacter)other.Character).UndeadRank > 0);

    public IReadOnlyList<TurnedCreature> TurnUndead(PoolCreature creature)
    {
        List<TurnedCreature> affected = [];
        fight.Turn(
            creature,
            target => affected.Add(new(target, false)),
            target => affected.Add(new(target, true)));
        TurnOver = CombatAi<PoolCreature>.EndActions(creature);
        return affected;
    }

    public IReadOnlyList<byte> CastableSpells(PoolCreature creature) =>
        [.. PoolCombatSpells.Memorized(creature).Distinct()];

    public byte SpellRange(PoolCreature creature, byte spell)
    {
        fight.Effects.State.CurrentCreature = creature;
        return fight.Spells.Reach(spell);
    }

    protected override GoldBoxEffectEngine<PoolCreature> Engine => fight.Effects;

    protected override SpellCaster<PoolCreature> Caster => fight.Caster;

    protected override CombatSpellActions<PoolCreature> Spells => fight.Spells;

    protected override bool UsableInCombat(byte spell) => PoolCombatSpells.Castable(spell);

    protected override bool CastsAtOnce(byte spell) =>
        PoolSpellTable.Row(PoolSpellCaster.Number(spell)).CastingTime / 3 == 0;

    protected override void SpendSpell(PoolCreature creature, byte spell) => fight.RemoveSpell(creature, spell);

    // OVL22.PAS:2064-2084, ShowSpellMessage.
    public string CastMessage => "Casts a Spell";

    // OVL19.PAS:437-446, RunItemMenu.
    public bool MayUseItems(PoolCreature creature) => !fight.NoCasting && creature.CanUseItem;

    public IReadOnlyList<byte> ItemSpells(PoolCreature creature, int itemIndex) =>
        [.. PoolItemUse.Spells(creature.Member, creature.Member.Items[itemIndex], fight.Items).Select(PoolSpellCaster.Spell)];

    // A scroll is readied only by a class that can read it.
    public bool MayCastFromItem(PoolCreature creature, int itemIndex) => true;

    public CastStep UseItem(PoolCreature creature, int itemIndex, byte spell, IReadOnlyList<CastAnswer> answers)
    {
        var item = creature.Member.Items[itemIndex];
        return CastFromItem(
            creature, spell, answers, creature.Member.QuickFight,
            PoolSpellTable.Row(PoolSpellCaster.Number(spell)).UsedIn != 0,
            () => PoolItemUse.Spend(creature.Member, item, PoolSpellCaster.Number(spell)));
    }

    protected override bool MakeManualAttack(PoolCreature attacker, PoolCreature foe) =>
        fight.MakePlayerAttack(attacker, foe);

    protected override IEnumerable<PoolCreature> BuildTargetList(PoolCreature creature, byte range) =>
        fight.Targets.BuildTargetList(creature, range).Select(entry => entry.Target);

    protected override bool CanTargetAllowingAllies(PoolCreature creature, PoolCreature target) =>
        fight.Targets.CanTarget(creature, target, true);

    protected override bool WalkLine(PoolCreature creature, int x, int y, ref ushort walked) =>
        fight.Movement.WalkLine(creature, x, y, ref walked);

    protected override (byte Creature, byte Terrain) ArenaContents(int x, int y) => fight.Fight.Map.GetArenaContents(x, y);

    protected override PoolCreature? LyingAt(int x, int y) =>
        fight.Fight.Downed.FirstOrDefault(body => body.X == x && body.Y == y)?.Creature;

    protected override bool IsQuickFighting(PoolCreature creature) => Character(creature).QuickFight;

    protected override void SetQuickFighting(PoolCreature creature, bool quick) => Character(creature).QuickFight = quick;

    // OVL08.PAS:242-249: the space bar takes back those below $80.
    protected override bool IsPlayerCharacter(PoolCreature creature) => !Character(creature).IsNonPlayer;

    protected override void NoteAllyAttacked() => fight.NoteAllyAttacked();

    protected override bool BandageDying(bool bandage) => fight.Fight.Map.BandageDying(bandage);

    protected override void PlayByComputer(PoolCreature creature) => fight.Computer.Control(creature);

    private static PoolCharacter Character(PoolCreature creature) => (PoolCharacter)creature.Character;
}
