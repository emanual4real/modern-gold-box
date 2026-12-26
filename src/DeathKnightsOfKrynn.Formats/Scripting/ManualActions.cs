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
public sealed class ManualActions : ModernGoldBox.Core.Combat.ManualActions<RoundCreature>
{
    private readonly FightAiServices fight;
    private readonly IReadOnlyList<RoundCreature> creatures;

    internal ManualActions(FightAiServices fight, CombatLoop loop, IReadOnlyList<RoundCreature> creatures)
        : base(loop, creatures, new DeathKnightsCombatPolicy())
    {
        this.fight = fight;
        this.creatures = creatures;
    }

    /// <summary>
    /// combat.pas:CombatMenu (330-372): the indices of the commands the creature can use now, of "Move Aim Use Cast Turn Guard Quick Delay
    /// Bandage Yell View Speed End" (0 to 12).
    /// </summary>
    // Unimplemented: the anti-magic flag (zone0^.antiMagic) the Cast command also checks (FightAiServices.AntiMagic).
    public IReadOnlyList<int> CommandChoices(RoundCreature creature)
    {
        var character = creature.Character;
        var choices = new List<int>();
        if (creature.Movement > 0)
        {
            choices.Add(0);
        }
        choices.Add(1);
        if (character.Items.Count > 0)
        {
            choices.Add(2);
        }
        if (character.Spells is { } spells && spells.Memorized.Any(m => m.Spell > 0) && creature.CanCast && !fight.AntiMagic)
        {
            choices.Add(3);
        }
        if (character.Progression.ClassLevels[0] > 0 || character.Progression.ClassLevels[3] > 2)
        {
            if (creature.TurnAttempts < fight.UndeadCount)
            {
                choices.Add(4);
            }
        }
        if (!fight.HasRangedWeapon(creature) || fight.HasThrowableWeapon(creature))
        {
            choices.Add(5);
        }
        choices.Add(6);
        choices.Add(7);
        if (BandageDying(false))
        {
            choices.Add(8);
        }
        if (character.Identity.Race == Race.Kender && fight.Effects.State.YellTarget is null)
        {
            choices.Add(9);
        }
        choices.AddRange([10, 11, 12]);
        return choices;
    }

    /// <summary>The name of the readied weapon (equipped[0]), or null when there is none (charhlp.pas:CombatPrintCreatureInfo, 665-671), as PrintItemString builds it from the name ids (the stored Name field is not kept current).</summary>
    public string? WeaponName(RoundCreature creature) => fight.ReadiedWeapon(creature) is { } weapon ? Core.Items.ItemNames.Build(weapon, false, false) : null;

    private const byte FireShieldSpell = 85;

    /// <summary>
    /// Whether Fire Shield's hot or cold menu must be answered before the cast starts (magic.pas:SpellFireShield asks it when the character is not
    /// quick-fighting). Asked first and as one answer, because the cast runs again from its start for each answer and would otherwise lose the spell and
    /// repeat its messages each time.
    /// </summary>
    // PORT DEFECT: the menu is asked before the cast message (magic.pas:1023, then 2415-2418 in SpellFireShield); the player sees the menu first.
    // An item casts at once, so UseItem passes true. A spell with a casting time of 3 or more is only begun when it is picked (cbtacts.pas:1223-1235 CastSpellCombat) and resolves later, from the
    // pending spell, so the menu is asked then and not at the pick.
    private static bool NeedsFlame(RoundCreature creature, byte spell, bool pending, IReadOnlyList<CastAnswer> answers) =>
        spell == FireShieldSpell && creature.Character.Combat.QuickFight == 0 && answers.Count == 0
        && (pending || (SpellTable.Get(spell) ?? default).CastingTime / 3 == 0);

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
    public readonly record struct CastStep(CastStatus Status, bool GroundOk);

    /// <summary>One answer to a cast's questions: an aim (null when given up) or a yes/no.</summary>
    public readonly record struct CastAnswer(AimResult? Aim, bool Yes, int Flame = -1);

    private sealed class NeedAnswer(CastStep step) : Exception
    {
        public CastStep Step { get; } = step;
    }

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

    /// <summary>cbtacts.pas:1203-1206: a spell that cannot be cast in combat is refused ("Camp Only Spell").</summary>
    public static bool CastInCombat(byte spell) => (SpellTable.Get(spell) ?? default).CombatOk != 0;

    /// <summary>
    /// cbtacts.pas:CastSpellCombat (1187-1245) for a spell the player picked (the pending one, combat.pas:283-287, when
    /// <paramref name="spell"/> is 0 and the creature has begun one). The aims and the abort question the cast asks are answered from
    /// <paramref name="answers"/>, in order; when one is missing the cast stops before it changes anything and says what it needs, so the
    /// caller asks the player and tries again with the answer added.
    /// </summary>
    // PORT DEFECT: the cast runs again from its start with the answers so far, since a cast cannot wait inside the player's menus here (the
    // random numbers a selection draws are drawn again; the outcome of the spell itself is drawn once, when every answer is known).
    public CastStep Cast(RoundCreature creature, byte spell, IReadOnlyList<CastAnswer> answers)
    {
        var next = 0;
        var spells = fight.Spells;
        fight.Effects.State.CurrentCreature = creature;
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
        var pending = spell == 0 ? creature.SpellCast : (byte)0;
        if (NeedsFlame(creature, spell == 0 ? creature.SpellCast : spell, pending > 0, answers))
        {
            return new CastStep(CastStatus.NeedFlame, false);
        }
        try
        {
            if (pending > 0)
            {
                creature.SpellCast = 0;
                fight.Caster.CastSpell(
                    pending, true, false, () => spells.SelectCombatTargets(pending, false), () => spells.ConfirmAbort(),
                    () => CharacterRules.RemoveSpell(creature.Character, pending), () => false);
                TurnOver = CombatAi.EndActions(creature);
            }
            else
            {
                TurnOver = spells.CastSpellCombat(spell, false);
            }
        }
        catch (NeedAnswer need)
        {
            creature.SpellCast = pending;
            return need.Step;
        }
        finally
        {
            spells.ManualAim = null;
            spells.ConfirmAbort = null;
        }
        return new CastStep(CastStatus.Done, false);
    }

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
    public bool MayCastFromItem(RoundCreature creature, int itemIndex)
    {
        fight.Effects.State.CurrentCreature = creature;
        return ItemUseRules.MayCast(creature.Character, creature.Character.Items[itemIndex], () => fight.Effects.Roll(1, 100));
    }

    /// <summary>
    /// viewchar.pas:UseItem (781-830) once the spell is picked and the creature may cast: the spell is cast through the item (which is
    /// not spent while the cast is only asking), the turn ends after a combat spell, and a used item is spent. Answers as in <see cref="Cast"/>.
    /// </summary>
    // Unimplemented: the Ready, Drop, Halve and Join choices of UseItemMenu in combat (viewchar.pas:417-567).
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

    /// <summary>One creature a turn affected: it ran away, or was destroyed.</summary>
    public readonly record struct TurnedCreature(RoundCreature Creature, bool Destroyed);

    /// <summary>
    /// combat.pas:ManualControl, Turn (#4, 312-319): the Turn command is for a cleric or a paladin above level 2, while the party has
    /// turned fewer times than there are undead.
    /// </summary>
    public bool CanTurnUndead(RoundCreature creature) =>
        Krynn.Core.Combat.TurnUndeadRules.CanTurn(creature.Character)
        && creature.TurnAttempts < fight.UndeadCount;

    /// <summary>cbtacts.pas:CombatTurnUndead (681-745) and the EndActions after it: the creatures it turned or destroyed.</summary>
    // PORT DEFECT: cbtacts.pas:727-736 show each creature's own message ("is turned", "is destroyed") as it is affected; here the caller
    // shows them all afterwards, in the arena's order.
    public IReadOnlyList<TurnedCreature> TurnUndead(RoundCreature creature)
    {
        fight.Effects.State.CurrentCreature = creature;
        var before = creatures.Select(c => c.Character.Status).ToList();
        // The caller shows the manual Turn's messages (above), so the cues of the computer's are held back.
        var cues = fight.Special.Message;
        fight.Special.Message = null;
        fight.Special.CombatTurnUndead(creature);
        fight.Special.Message = cues;
        TurnOver = fight.Special.AttackDone;
        var affected = new List<TurnedCreature>();
        for (var index = 0; index < creatures.Count; index++)
        {
            var status = creatures[index].Character.Status;
            if (status != before[index] && status is CreatureStatus.Running or CreatureStatus.Gone)
            {
                affected.Add(new TurnedCreature(creatures[index], status == CreatureStatus.Gone));
            }
        }
        return affected;
    }

    /// <summary>
    /// combat.pas:ManualControl, Yell (#9, 330): FxEngine.YellTaunt and the end of the creature's actions. The creatures that now want to kill
    /// the yeller are returned.
    /// </summary>
    // PORT DEFECT: fxengine.pas:201-202 print each "wants to kill" message as the effect is added; here the caller shows them afterwards.
    public IReadOnlyList<RoundCreature> Yell(RoundCreature creature)
    {
        fight.Effects.State.CurrentCreature = creature;
        var before = creatures.Where(c => c.Character.Effects.Any(effect => effect.Id == 91)).ToHashSet();
        fight.Effects.YellTaunt(creature);
        TurnOver = CombatAi.EndActions(creature);
        return [.. creatures.Where(c => !before.Contains(c) && c.Character.Effects.Any(effect => effect.Id == 91))];
    }

    /// <summary>combat.pas:ManualControl, View (#10, 333-336): after the character sheet, CbtActs.RecalcAttacksLeft(cr).</summary>
    public void AfterView(RoundCreature creature) => fight.RecalcAttacksLeft(creature);

    /// <summary>cbtacts.pas:VictoryCheat (1890-1913) once the password is right: every enemy is dead and off the map, and every creature's actions end.</summary>
    public void VictoryCheat() => CombatRules.VictoryCheat(creatures, true);

    /// <summary>combat.pas:ClearTarget for a creature of a fight, with no player's turn under way.</summary>
    public static void SetQuickFight(RoundCreature creature) => CombatRules.ClearTarget(creature);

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

    protected override IEnumerable<RoundCreature> BuildTargetList(RoundCreature creature, byte range) => fight.BuildTargetList(creature, range);

    protected override bool CanTarget(RoundCreature creature, RoundCreature target) => fight.CanTarget(creature, target);

    protected override bool CanTargetAllowingAllies(RoundCreature creature, RoundCreature target) =>
        fight.CanTargetAllowingAllies(creature, target);

    protected override int HalfSquares(RoundCreature creature, RoundCreature target) => fight.Distance(creature, target);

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
