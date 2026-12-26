using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;

using ModernGoldBox.Core.Combat;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// What the player's turn does to the fight, with no screen: the choices of the combat menu (combat.pas:CombatMenu, 330-372), the move menu's
/// steps, the aim menu's targets and the attack itself, each from the source's routine of that name. The screen asks the player and calls these.
/// </summary>
// Audited 2026-12-23: Use, Cast, Turn, Yell, View, Speed and the aim menu's manual cursor are built (CombatControl drives them).
// Unimplemented: the attack-of-opportunity and missile animations (E3).
public sealed class ManualActions : Krynn.Core.Combat.ManualActions<RoundCreature>, ICombatCommands<RoundCreature>
{
    private readonly FightAiServices fight;
    private readonly IReadOnlyList<RoundCreature> creatures;

    internal ManualActions(FightAiServices fight, CombatLoop loop, IReadOnlyList<RoundCreature> creatures)
        : base(loop, creatures, new DeathKnightsCombatPolicy())
    {
        this.fight = fight;
        this.creatures = creatures;
    }

    /// <summary>The name of the readied weapon (equipped[0]), or null when there is none (charhlp.pas:CombatPrintCreatureInfo, 665-671), as PrintItemString builds it from the name ids (the stored Name field is not kept current).</summary>
    public string? WeaponName(RoundCreature creature) => fight.ReadiedWeapon(creature) is { } weapon ? Core.Items.ItemNames.Build(weapon, false, false) : null;

    /// <summary>viewchar.pas:UseItemMenu's Use choice (439-445): the creature is able, no anti-magic, and may use items this turn (combat.pas canUseItem).</summary>
    public bool MayUseItems(RoundCreature creature) => creature.Character.Enabled && !fight.AntiMagic && creature.CanUseItem;

    /// <summary>
    /// viewchar.pas:UseItem (769-775): the spells a scroll holds (its list when the creature can read it), or for another item the one spell
    /// its effect casts (none when it has no usable effect).
    /// </summary>
    public IReadOnlyList<byte> ItemSpells(RoundCreature creature, int itemIndex)
    {
        var item = creature.Character.Items[itemIndex];
        if (!ItemRules.ItemReadable(item))
        {
            return ItemUseRules.EffectSpell(item) is var spell and > 0 ? [spell] : [];
        }
        if (fight.ItemTable is not { } table)
        {
            return [];
        }
        var list = new SpellList();
        ScrollRules.AddScrollSpells(creature.Character, itemIndex, false, table, list);
        return [.. list.EntrySpellIds.Take(list.EntryScrolls.Count)];
    }

    /// <summary>viewchar.pas:799-808: whether the creature may cast from a scroll (a thief's chance is rolled here, once); the caller prints "oops!" on false.</summary>
    // DECIDED (user, 2026-12-26): after 'oops!' the source still ends the turn and takes the spell off the scroll when it is a combat spell
    // (viewchar.pas:UseItem, CoK and DKK alike); here nothing is spent.
    public bool MayCastFromItem(RoundCreature creature, int itemIndex)
    {
        fight.Effects.State.CurrentCreature = creature;
        return ItemUseRules.MayCast(creature.Character, creature.Character.Items[itemIndex], () => fight.Effects.Roll(1, 100));
    }

    /// <summary>
    /// viewchar.pas:UseItem (781-830) once the spell is picked and the creature may cast: the spell is cast through the item (which is
    /// not spent while the cast is only asking), the turn ends after a combat spell, and a used item is spent. Answers as in <see cref="Cast"/>.
    /// </summary>
    public CastStep UseItem(RoundCreature creature, int itemIndex, byte spell, IReadOnlyList<CastAnswer> answers)
    {
        var next = 0;
        var spells = fight.Spells;
        var state = fight.Effects.State;
        state.CurrentCreature = creature;
        spells.ManualAim = (_, ground) => next < answers.Count
            ? answers[next++].Aim
            : throw new NeedAnswer(new CastStep(CastStatus.NeedAim, ground));
        spells.ConfirmAbort = () => next < answers.Count
            ? answers[next++].Yes
            : throw new NeedAnswer(new CastStep(CastStatus.NeedAbort, false));
        // Fire Shield's menu is asked whole before the cast begins (see FlameAsked): the player's answer is the flame (0 hot, 1 cold) or -1 for
        // an abort already confirmed, which the spell takes as one answer to its menu and to its abort question.
        fight.Caster.FlameChoice = () => answers.Count > 0 ? answers[0].Flame : -1;
        fight.Caster.ConfirmFlameAbort = () => true;
        if (NeedsFlame(creature, spell, true, answers))
        {
            return new CastStep(CastStatus.NeedFlame, false);
        }
        state.UsingItem = true;
        try
        {
            var quick = creature.Character.Combat.QuickFight != 0;
            var done = fight.Caster.CastSpell(
                spell, true, quick, () => spells.SelectCombatTargets(spell, quick), () => spells.ConfirmAbort(), () => { }, () => false);
            if ((SpellTable.Get(spell) ?? default).CombatOk != 0)
            {
                done = CombatAi.EndActions(creature);
            }
            TurnOver = done;
            if (done)
            {
                ItemUseRules.Spend(creature.Character, itemIndex, spell);
            }
        }
        catch (NeedAnswer need)
        {
            return need.Step;
        }
        finally
        {
            state.UsingItem = false;
            spells.ManualAim = null;
            spells.ConfirmAbort = null;
        }
        // combat.pas:350: CbtActs.RecalcAttacksLeft(cr) after the item menu.
        fight.RecalcAttacksLeft(creature);
        return new CastStep(CastStatus.Done, false);
    }

    /// <summary>combat.pas:ManualControl, View (#10, 333-336): after the character sheet, CbtActs.RecalcAttacksLeft(cr).</summary>
    public void AfterView(RoundCreature creature) => fight.RecalcAttacksLeft(creature);

    /// <summary>cbtacts.pas:VictoryCheat (1890-1913) once the password is right: every enemy is dead and off the map, and every creature's actions end.</summary>
    public void VictoryCheat() => CombatRules.VictoryCheat(creatures, true);

    /// <summary>combat.pas:ClearTarget for a creature of a fight, with no player's turn under way.</summary>
    public static void SetQuickFight(RoundCreature creature) => CombatRules.ClearTarget(creature);

    protected override Krynn.Core.Combat.Effects.KrynnEffectEngine<RoundCreature> Engine => fight.Effects;

    protected override Krynn.Core.Combat.Spells.SpellCaster<RoundCreature> Caster => fight.Caster;

    protected override Krynn.Core.Combat.Spells.CombatSpellActions<RoundCreature> Spells => fight.Spells;

    protected override bool AntiMagic => fight.AntiMagic;

    protected override int UndeadCount => fight.UndeadCount;

    protected override bool CarriesItems(RoundCreature creature) => creature.Character.Items.Count > 0;

    protected override bool HasMemorizedSpell(RoundCreature creature) =>
        creature.Character.Spells is { } spells && spells.Memorized.Any(m => m.Spell > 0);

    protected override bool UsableInCombat(byte spell) => (SpellTable.Get(spell) ?? default).CombatOk != 0;

    protected override bool CastsAtOnce(byte spell) => (SpellTable.Get(spell) ?? default).CastingTime / 3 == 0;

    protected override void SpendSpell(RoundCreature creature, byte spell) => CharacterRules.RemoveSpell(creature.Character, spell);

    protected override bool HasTurnUndead(RoundCreature creature) => Krynn.Core.Combat.TurnUndeadRules.CanTurn(creature.Character);

    protected override bool TurnUndeadNow(RoundCreature creature)
    {
        // The caller shows the manual Turn's messages, so the cues of the computer's are held back.
        var cues = fight.Special.Message;
        fight.Special.Message = null;
        fight.Special.CombatTurnUndead(creature);
        fight.Special.Message = cues;
        return fight.Special.AttackDone;
    }

    protected override void YellTaunt(RoundCreature yeller) => fight.Effects.YellTaunt(yeller);

    /// <summary><see cref="Krynn.Core.Combat.ManualActions{TCreature}.CanCastInCombat"/>, from the spell table alone.</summary>
    public static bool CastInCombat(byte spell) => (SpellTable.Get(spell) ?? default).CombatOk != 0;

    /// <summary>ViewChar.SpellMenu: the spells the creature has memorized and not yet cast, each once.</summary>
    public IReadOnlyList<byte> CastableSpells(RoundCreature creature) =>
        creature.Character.Spells is { } block
            ? [.. block.Memorized.Where(m => !m.Pending && m.Spell > 0).Select(m => m.Spell).Distinct()]
            : [];

    /// <summary>magic.pas:CalcSpellRange for the creature casting the spell: how far the aim menu lets the spell reach.</summary>
    public byte SpellRange(RoundCreature creature, byte spell)
    {
        fight.Effects.State.CurrentCreature = creature;
        return SpellRules.CalcSpellRange(spell, fight.CasterLevel(spell), false);
    }

    protected override AiProbe Probe(RoundCreature creature, int direction) => fight.Probe(creature, direction);

    protected override void BeginStep(RoundCreature creature, int direction) => fight.BeginStep(creature, direction, false);

    protected override void MoveOwnStep(RoundCreature creature)
    {
        fight.ShowTurn = false;
        fight.MoveCreature(creature);
    }

    protected override void ConsiderTerrainEffects(RoundCreature creature) => fight.ConsiderTerrainEffectsAfterStep(creature);

    protected override bool IsHelpless(RoundCreature creature) => fight.IsHelpless(creature);

    protected override bool AttemptFlee(RoundCreature creature) => fight.AttemptFlee(creature);

    protected override bool HasRangedWeapon(RoundCreature creature) => fight.HasRangedWeapon(creature);

    protected override bool HasThrowableWeapon(RoundCreature creature) => fight.HasThrowableWeapon(creature);

    protected override bool FindDamagingRangedWeapon(RoundCreature creature) => fight.FindDamagingRangedWeapon(creature);

    protected override byte WeaponRange(RoundCreature creature) => fight.WeaponRange(creature);

    protected override bool SweepAttack(RoundCreature attacker, RoundCreature foe) => fight.SweepAttack(attacker, foe);

    protected override void NoteAttackDirection(RoundCreature attacker, RoundCreature foe) => fight.NoteAttackDirection(attacker, foe);

    protected override bool MakeManualAttack(RoundCreature attacker, RoundCreature foe) => fight.MakeManualAttack(attacker, foe);

    protected override IEnumerable<RoundCreature> BuildTargetList(RoundCreature creature, byte range) => ((Krynn.Core.Combat.Effects.IKrynnEffectHost<RoundCreature>)fight).BuildTargetList(creature, range);

    protected override bool CanTarget(RoundCreature creature, RoundCreature target) => fight.CanTarget(creature, target);

    protected override bool CanTargetAllowingAllies(RoundCreature creature, RoundCreature target) =>
        fight.CanTargetAllowingAllies(creature, target);

    // cbtacts.pas:1415-1424 AimTargetMenu: WalkLine from the aimer's cell to the target's with terrain ignored (distMode 1); the doubled distance.
    protected override int HalfSquares(RoundCreature creature, RoundCreature target) =>
        GridLineWalker.Walk(new GridPoint(creature.X, creature.Y), new GridPoint(target.X, target.Y), 255, 0, _ => 0).DoubledDistance;

    protected override int CountTargets(RoundCreature creature, byte range) => fight.CountTargets(creature, range);

    protected override bool WalkLine(RoundCreature creature, int x, int y, ref ushort walked) => fight.WalkLine(creature, x, y, ref walked);

    protected override (byte Creature, byte Terrain) ArenaContents(int x, int y) => fight.Map.GetArenaContents(x, y);

    protected override RoundCreature? LyingAt(int x, int y) => fight.Downed.FirstOrDefault(body => body.X == x && body.Y == y)?.Creature;

    protected override bool IsQuickFighting(RoundCreature creature) => creature.Character.Combat.QuickFight != 0;

    protected override void SetQuickFighting(RoundCreature creature, bool quick) =>
        creature.Character.Combat.QuickFight = (byte)(quick ? 1 : 0);

    protected override bool IsPlayerCharacter(RoundCreature creature) => creature.Character.Identity.Npc < 128;

    protected override void NoteAllyAttacked() => fight.Effects.Combat.AttackedAlly = true;

    protected override bool GuardCreature(RoundCreature creature) => CombatAi.Guard(creature, fight);

    protected override bool BandageDying(bool bandage) => fight.Map.BandageDying(bandage);

    protected override void PlayByComputer(RoundCreature creature) => fight.Ai?.Control(creature);
}
