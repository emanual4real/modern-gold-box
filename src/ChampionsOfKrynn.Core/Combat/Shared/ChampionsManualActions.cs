using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using Krynn.Core.Combat.Effects;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>
/// What the player's turn does to a CoK fight, with no screen (combat.pas and cbtacts.pas, CoK): the combat menu's choices, the move
/// menu's steps, the aim menu's targets, casting, items and the attack. The screen asks the player and calls these.
/// </summary>
public sealed class ChampionsManualActions : Krynn.Core.Combat.ManualActions<CombatantState>, ICombatCommands<CombatantState>
{
    private readonly ChampionsFight fight;
    private readonly ChampionsAiServices ai;
    private readonly ChampionsSpellCaster caster;
    private readonly ItemUseService itemUse;
    private readonly ScrollIdentificationService scrolls;

    public ChampionsManualActions(
        ChampionsFight fight, ChampionsAiServices ai, ChampionsSpellCaster caster, CombatLoop<CombatantState> loop)
        : base(loop, fight.Creatures, new ChampionsCombatPolicy())
    {
        this.fight = fight;
        this.ai = ai;
        this.caster = caster;
        itemUse = new(new ItemInventoryService(new CharacterInventoryCalculator(fight.Items.BaseItems)));
        scrolls = new(fight.Items.BaseItems);
    }

    /// <summary>An item's name as the game prints it (the screen's, which knows the name tables).</summary>
    public Func<Item, string> ItemName { get; set; } = item => item.Name;

    public string? WeaponName(CombatantState creature) =>
        fight.Items.GetReadiedWeapon(creature.Character) is { } weapon ? ItemName(weapon) : null;

    /// <summary>viewchar.pas:UseItemMenu's Use choice: the creature is able, no anti-magic, and may use items this turn.</summary>
    public bool MayUseItems(CombatantState creature) => creature.Character.InPlay && !ai.AntiMagic && creature.CanUseItem;

    /// <summary>
    /// viewchar.pas:UseItem: the spells a scroll holds (when the creature can read it), or for another item the one spell its effect
    /// casts (none when it has no usable effect).
    /// </summary>
    public IReadOnlyList<byte> ItemSpells(CombatantState creature, int itemIndex)
    {
        var item = creature.Character.Inventory[itemIndex];
        if (ScrollCastingRules.IsReadable(item))
        {
            return scrolls.CanRead(creature.Character, item) && item.Variant is ScrollData scroll
                ? new[] { scroll.First, scroll.Second, scroll.Third }
                    .Where(entry => entry.Spell.ChampionsNumber > 0)
                    .Select(entry => (byte)entry.Spell.Kind)
                    .ToArray()
                : [];
        }

        return item.Variant is StandardItemData { Special: < 0x80, Effect: > 0 } data
            ? [(byte)SpellId.FromChampions((byte)(data.Effect & 0x7F)).Kind]
            : [];
    }

    /// <summary>viewchar.pas:UseItem: whether the creature may cast from a scroll (a thief's chance is rolled here, once).</summary>
    // DECIDED (user, 2026-12-26): after 'oops!' the source still ends the turn and takes the spell off the scroll when it is a combat spell
    // (viewchar.pas:UseItem, CoK and DKK alike); here, as in the DKK port, nothing is spent.
    public bool MayCastFromItem(CombatantState creature, int itemIndex) =>
        !ScrollCastingRules.IsReadable(creature.Character.Inventory[itemIndex])
        || ScrollCastingRules.CanUse(creature.Character, fight.Dice);

    /// <summary>
    /// viewchar.pas:UseItem once the spell is picked and the creature may cast: the spell is cast through the item, the turn ends
    /// after a combat spell, and a used item is spent. Answers as in <see cref="Krynn.Core.Combat.ManualActions{T}.Cast"/>.
    /// </summary>
    public CastStep UseItem(CombatantState creature, int itemIndex, byte spell, IReadOnlyList<CastAnswer> answers)
    {
        var next = 0;
        var spells = ai.Spells;
        var state = fight.Effects.State;
        var item = creature.Character.Inventory[itemIndex];
        state.CurrentCreature = creature;
        spells.ManualAim = (_, ground) => next < answers.Count
            ? answers[next++].Aim
            : throw new NeedAnswer(new CastStep(CastStatus.NeedAim, ground));
        spells.ConfirmAbort = () => next < answers.Count
            ? answers[next++].Yes
            : throw new NeedAnswer(new CastStep(CastStatus.NeedAbort, false));
        state.UsingItem = true;
        try
        {
            var quick = creature.Character.Runtime.QuickFight != 0;
            var done = caster.CastSpell(
                spell, true, quick, () => spells.SelectCombatTargets(spell, quick), () => spells.ConfirmAbort(), () => { }, () => false);
            if (UsableInCombat(spell))
            {
                done = CombatAi<CombatantState>.EndActions(creature);
            }

            TurnOver = done;
            if (done)
            {
                itemUse.CompleteSuccessfulUse(creature.Character, item, new SpellId((SpellKind)spell));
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

        // combat.pas:ManualControl: CbtActs.RecalcAttacksLeft after the item menu.
        fight.RecalcAttacksLeft(creature);
        return new CastStep(CastStatus.Done, false);
    }

    /// <summary>combat.pas:ManualControl, View: after the character sheet, CbtActs.RecalcAttacksLeft.</summary>
    public void AfterView(CombatantState creature) => fight.RecalcAttacksLeft(creature);

    /// <summary>cbtacts.pas:VictoryCheat once the password is right: every enemy is dead and off the map, and every creature's actions end.</summary>
    // DECIDED (user): cbtacts.pas:1960-1993 kills charmed allies too, who are hostile while charmed. The charm on them ends first,
    // so that they are back on the player's side.
    public void VictoryCheat()
    {
        fight.Cues.BottomLine("The Gods intervene!");
        foreach (var creature in fight.Creatures)
        {
            ReleaseCharmedAlly(creature);
            if (creature.Side == CombatSide.Enemy)
            {
                creature.Character.InPlay = false;
                creature.Character.Status = CreatureStatus.Dead;
                creature.IconSize = 0;
            }

            creature.EndActions();
        }
    }

    /// <summary>ViewChar.SpellMenu: the spells the creature has memorized and not yet cast, each once.</summary>
    public IReadOnlyList<byte> CastableSpells(CombatantState creature) =>
        [.. creature.Character.Spells.Memorized
            .Where(entry => entry is { Pending: false })
            .Select(entry => (byte)entry!.Spell.Kind)
            .Distinct()];

    /// <summary>magic.pas:CalcSpellRange for the creature casting the spell: how far the aim menu lets the spell reach.</summary>
    public byte SpellRange(CombatantState creature, byte spell)
    {
        fight.Effects.State.CurrentCreature = creature;
        return ChampionsFight.Definition(spell) is { } row
            ? (byte)MagicSpellRules.CalculateSpellRange(creature.Character, row, castByItem: false, moon: fight.RobeMoon)
            : (byte)0;
    }

    protected override KrynnEffectEngine<CombatantState> Engine => fight.Effects;

    protected override SpellCaster<CombatantState> Caster => caster;

    protected override CombatSpellActions<CombatantState> Spells => ai.Spells;

    protected override bool AntiMagic => ai.AntiMagic;

    protected override int UndeadCount => ai.UndeadCount;

    protected override bool CarriesItems(CombatantState creature) => creature.Character.Inventory.Count > 0;

    protected override bool HasMemorizedSpell(CombatantState creature) =>
        creature.Character.Spells.Memorized.Any(entry => entry is not null);

    protected override bool UsableInCombat(byte spell) => ChampionsFight.Definition(spell) is { CombatOk: not 0 };

    protected override bool CastsAtOnce(byte spell) => (ChampionsFight.Definition(spell)?.CastTime ?? 0) / 3 == 0;

    protected override void SpendSpell(CombatantState creature, byte spell) => ChampionsFight.Forget(creature, spell);

    protected override bool HasTurnUndead(CombatantState creature) => ai.CanTurnUndead(creature);

    protected override bool TurnUndeadNow(CombatantState creature)
    {
        // The caller shows the manual Turn's messages, so the cues of the computer's are held back.
        var cues = ai.Special.Message;
        ai.Special.Message = null;
        ai.Special.CombatTurnUndead(creature);
        ai.Special.Message = cues;
        return ai.Special.AttackDone;
    }

    protected override void YellTaunt(CombatantState yeller) =>
        KenderTaunt.Yell(
            fight.Effects, fight.Creatures, yeller, yeller.Character.Identity.Name,
            candidate => candidate.Character.Abilities[Ability.Intelligence].Current, CombatActionPolicy.IsHelpless);

    protected override AiProbe Probe(CombatantState creature, int direction) => ai.Probe(creature, direction);

    protected override void BeginStep(CombatantState creature, int direction) => ai.BeginStep(creature, direction, false);

    // The move menu draws the player's own step itself.
    protected override void MoveOwnStep(CombatantState creature)
    {
        ai.ShowTurn = false;
        ai.MoveCreature(creature);
    }

    protected override void ConsiderTerrainEffects(CombatantState creature) => ai.ConsiderTerrainEffectsAfterStep(creature);

    protected override bool IsHelpless(CombatantState creature) => ai.IsHelpless(creature);

    protected override bool AttemptFlee(CombatantState creature) => ai.AttemptFlee(creature);

    protected override bool HasRangedWeapon(CombatantState creature) => ai.HasRangedWeapon(creature);

    protected override bool HasThrowableWeapon(CombatantState creature) => ai.HasThrowableWeapon(creature);

    protected override bool FindDamagingRangedWeapon(CombatantState creature) => ai.FindDamagingRangedWeapon(creature);

    protected override byte WeaponRange(CombatantState creature) => ai.WeaponRange(creature);

    protected override bool SweepAttack(CombatantState attacker, CombatantState foe) => ai.SweepAttack(attacker, foe);

    protected override void NoteAttackDirection(CombatantState attacker, CombatantState foe) => ai.NoteAttackDirection(attacker, foe);

    protected override bool MakeManualAttack(CombatantState attacker, CombatantState foe) =>
        fight.Attacks.MakePlayerAttack(attacker, foe);

    protected override IEnumerable<CombatantState> BuildTargetList(CombatantState creature, byte range) =>
        ((IKrynnEffectHost<CombatantState>)fight).BuildTargetList(creature, range);

    protected override bool CanTarget(CombatantState creature, CombatantState target) => ai.CanTarget(creature, target);

    protected override bool CanTargetAllowingAllies(CombatantState creature, CombatantState target) =>
        fight.Targets.CanTarget(creature, target, true);

    // cbtacts.pas:AimTargetMenu: WalkLine from the aimer's cell to the target's with terrain ignored (distMode 1); the doubled distance.
    protected override int HalfSquares(CombatantState creature, CombatantState target) =>
        GridLineWalker.Walk(new GridPoint(creature.X, creature.Y), new GridPoint(target.X, target.Y), 255, 0, _ => 0).DoubledDistance;

    protected override int CountTargets(CombatantState creature, byte range) => ai.CountTargets(creature, range);

    protected override bool WalkLine(CombatantState creature, int x, int y, ref ushort walked) =>
        fight.Movement.WalkLine(creature, x, y, ref walked);

    protected override (byte Creature, byte Terrain) ArenaContents(int x, int y) => fight.Map.GetArenaContents(x, y);

    protected override CombatantState? LyingAt(int x, int y) =>
        fight.State.Downed.FirstOrDefault(body => body.X == x && body.Y == y)?.Creature;

    protected override bool IsQuickFighting(CombatantState creature) => creature.Character.Runtime.QuickFight != 0;

    protected override void SetQuickFighting(CombatantState creature, bool quick) =>
        creature.Character.Runtime.QuickFight = (byte)(quick ? 1 : 0);

    protected override bool IsPlayerCharacter(CombatantState creature) => creature.Character.Identity.Npc < 128;

    protected override void NoteAllyAttacked() => fight.State.AttackedAlly = true;

    protected override bool GuardCreature(CombatantState creature) => CombatAi<CombatantState>.Guard(creature, ai);

    protected override bool BandageDying(bool bandage) => fight.Map.BandageDying(bandage);

    protected override void PlayByComputer(CombatantState creature) => ai.Ai.Control(creature);

    private void ReleaseCharmedAlly(CombatantState creature)
    {
        var charm = new EffectId(EffectKind.Charm);
        var charms = creature.Character.Effects.Where(effect => effect.Id == charm).ToArray();

        // The first Charm saved the original side (effhndlr.pas:846: bit $20 once run, bit $40 the hostile byte).
        if (creature.Side != CombatSide.Enemy || charms.Length == 0 || (charms[0].Strength & 0x60) != 0x20)
        {
            return;
        }

        // Last first, so that the first one's side is the one restored.
        for (var index = charms.Length - 1; index >= 0; index--)
        {
            fight.Effects.RemoveEffect(creature, (byte)EffectKind.Charm);
        }
    }
}
