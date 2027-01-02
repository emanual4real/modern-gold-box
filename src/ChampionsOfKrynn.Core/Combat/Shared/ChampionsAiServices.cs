using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>What the zone and the game set for a fight's computer turns.</summary>
public sealed record ChampionsAiSettings
{
    /// <summary>GDVars.undeadCount.</summary>
    public int UndeadCount { get; init; }

    /// <summary>zone0^.castLock.</summary>
    public bool AntiMagic { get; init; }

    /// <summary>zone1^.moraleBase.</summary>
    public byte MoraleBase { get; init; }

    /// <summary>The way the party faces on the map: 0, 2, 4 or 6.</summary>
    public int MapFacing { get; init; }

    /// <summary>zone0^.columnOffset, off the turning table's column.</summary>
    public byte ColumnOffset { get; init; }

    /// <summary>Quick-fight magic, kept from fight to fight.</summary>
    public QuickFightMagic Magic { get; init; } = new();
}

/// <summary>
/// combatai.pas (CoK): what the shared computer turn (<see cref="CombatAi{TCreature}"/>) asks of a CoK fight, and the moves around a
/// step. The turn runs DKK's rules (decisions CB-2 to CB-15, docs/dev/krynn/dkk/compare/cbtacts.md).
/// </summary>
// Unimplemented: the keys pressed while the computer plays other than the space bar.
public sealed class ChampionsAiServices : ICombatAiServices<CombatantState>, IMoveReactionServices<CombatantState>
{
    private const int MonsterSpecial = 14;

    private readonly ChampionsFight fight;
    private readonly ChampionsAiSettings settings;
    private readonly IRandom random;
    private readonly ItemUseService itemUse;

    public ChampionsAiServices(ChampionsFight fight, ChampionsCombatSpellActions spells, ChampionsAiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(spells);
        ArgumentNullException.ThrowIfNull(settings);
        this.fight = fight;
        this.settings = settings;
        Spells = spells;
        random = fight.Dice;
        itemUse = new(new ItemInventoryService(new CharacterInventoryCalculator(fight.Items.BaseItems)));
        Reactions = new(fight.Creatures, fight.Targets, fight.Movement, this, random);
        Special = new(fight)
        {
            ColumnOffset = settings.ColumnOffset,
            PutOutOfPlay = (creature, status) => PutOutOfPlay(creature, status, string.Empty),
            CreatureDowned = creature => fight.Report.Fall(creature, fight.Map),
            Message = TurnMessage,
            Center = creature => fight.Cues.Focus(creature.X, creature.Y),
            ShowPanel = creature => fight.Cues.Panel(creature),
        };
        Ai = new(this, fight.State.Arena.Policy, random);
    }

    /// <summary>The computer turn these services serve.</summary>
    public CombatAi<CombatantState> Ai { get; }

    public ChampionsCombatSpellActions Spells { get; }

    /// <summary>The free attacks, the guards, the step and the flight, for the computer and the player.</summary>
    public CombatMoveReactions<CombatantState> Reactions { get; }

    public ChampionsSpecialActions Special { get; }

    /// <summary>The steps made, and to be shown (GDVars.showTurn), since the screen last asked.</summary>
    public List<MoveStep<CombatantState>> Steps { get; } = [];

    /// <summary>GDVars.showTurn: the creature moving can be seen, so its steps are shown.</summary>
    public bool ShowTurn { get; set; }

    public bool HasEffect(CombatantState creature, EffectKind kind) => creature.Character.HasEffect(new EffectId(kind));

    public byte NpcByte(CombatantState creature) => creature.Character.Identity.Npc;

    public bool IsMage(CombatantState creature) => creature.Character.Identity.CharacterClass == CharacterClass.Mage;

    public int HighestLevel(CombatantState creature) => creature.Character.Progression.HighestLevel;

    public int Intelligence(CombatantState creature) => creature.Character.Abilities[Ability.Intelligence].Current;

    public bool CanTurnUndead(CombatantState creature) => TurnUndeadRules.CanTurn(creature.Character);

    // combatai.pas:221-226: an equipped item that is not a scroll, has a special below $80 and an effect.
    public IReadOnlyList<byte> ItemSpells(CombatantState creature) =>
        creature.Character.Inventory
            .Select(item => item.Equipped && item.Type.Value is not (39 or 40) &&
                item.Variant is StandardItemData { Special: < 0x80, Effect: > 0 } data
                    ? (byte)SpellId.FromChampions((byte)(data.Effect & 0x7F)).Kind
                    : (byte)0)
            .ToArray();

    // The rule is in CoK's own numbers (combatai.pas:228-230).
    byte ICombatAiServices<CombatantState>.JudgedItemSpell(byte spell)
    {
        var number = ChampionsMagicIds.SpellNumber((SpellKind)spell) ?? spell;
        return number > 56 ? (byte)SpellId.FromChampions((byte)(number - 23)).Kind : spell;
    }

    public bool HasSpells(CombatantState creature) => true;

    public bool ComputerCasts(CombatantState creature, byte spell, IRandom random) =>
        ComputerSpells.Casts(creature, spell, SpellAiPriority(spell), random);

    public int UndeadCount => settings.UndeadCount;

    public bool AntiMagic => settings.AntiMagic;

    public bool MagicOn => settings.Magic.IsOn;

    /// <summary>Quick-fight magic, which Alt-M changes.</summary>
    public QuickFightMagic Magic => settings.Magic;

    public byte HostileHpPercent => fight.State.HostileHpPercent;

    public byte MoraleBase => settings.MoraleBase;

    public int EnemyTeamCount(CombatantState creature) =>
        fight.Creatures.Count(other => other.Character.InPlay && other.Side != creature.Side);

    public bool AcquireTarget(CombatantState creature, byte range, bool anyReachable, bool dropCurrent, bool allies) =>
        fight.Targets.AcquireTarget(creature, range, anyReachable, dropCurrent, allies);

    public bool CheckKeystroke(CombatantState creature) => TakeRelease() && QuickFightRelease.CutsTurnShort(creature);

    /// <summary>Takes a recorded space bar, if there is one: every player character is the player's again.</summary>
    public bool TakeRelease()
    {
        if (!fight.State.ReleaseRequested)
        {
            return false;
        }

        fight.State.ReleaseRequested = false;
        QuickFightRelease.Apply(fight.Creatures);
        return true;
    }

    public void ClearMessages() => fight.Cues.ClearWindow();

    public void PrintPanic(CombatantState creature) => fight.Cues.CreatureMessage(creature, "flees in panic", true);

    public void PrintForcedToFlee(CombatantState creature) => fight.Cues.CreatureMessage(creature, "is forced to flee", true);

    // DECIDED (user, 2026-12-26): DKK's lowercase wording (DKK gdconsts.pas:1055); CoK writes 'Guarding' (charhlp.pas:1453).
    public void PrintGuarding() =>
        fight.Cues.Add(new CombatCue<CombatantState>(null, "guarding", false, false, true, BottomLine: true));

    public void CastSpell(CombatantState creature) => Spells.CastBegun(creature);

    public bool FindTurnUndeadTarget(CombatantState creature, sbyte best)
    {
        int levelCap = best;
        return Special.FindTurnUndeadTarget(creature, ref levelCap) is not null;
    }

    public void TurnUndead(CombatantState creature) => Special.CombatTurnUndead(creature);

    public bool AcceptsItemSpell(CombatantState creature, byte spell, byte minimumPriority) =>
        SpellAiPriority(spell) >= minimumPriority && ComputerSpells.WorthCasting(Spells.Rating, creature, spell);

    // viewchar.pas:UseItem: the item is spent when its spell is cast.
    public void UseItem(CombatantState creature, int itemIndex)
    {
        var item = creature.Character.Inventory[itemIndex];
        var spell = (byte)SpellId.FromChampions((byte)(((StandardItemData)item.Variant).Effect & 0x7F)).Kind;
        // viewchar.pas:782-791, also for a creature the computer runs.
        fight.Cues.CreatureMessage(creature, "uses an item", false);
        if (ItemName?.Invoke(creature, itemIndex) is { } name)
        {
            fight.Cues.BottomLine("Item: " + name);
        }

        Spells.UseItem(creature, spell, () => itemUse.CompleteSuccessfulUse(creature.Character, item, new SpellId((SpellKind)spell)));
    }

    public byte PickCastableSpell(CombatantState creature)
    {
        var slots = creature.Character.Spells.Memorized
            .Select(entry => entry is null ? (byte)0 : (byte)((byte)entry.Spell.Kind | (entry.Pending ? 0x80 : 0)))
            .ToArray();
        return ComputerSpells.Pick(slots, Spells.Rating.Spell, spell => ComputerSpells.WorthCasting(Spells.Rating, creature, spell));
    }

    public byte SpellAiPriority(byte spell) => ChampionsFight.Definition(spell)?.AiPriority ?? 0;

    // cbtacts.pas:1290: 'Begins Casting' over a creature whose spell takes time.
    public bool CastSpellCombat(CombatantState creature, byte spell)
    {
        var cast = Spells.CastSpellCombat(spell, true);
        if (cast && creature.SpellCast > 0)
        {
            fight.Cues.CreatureMessage(creature, "Begins Casting", true);
        }

        return cast;
    }

    /// <summary>The name "uses an item" gives, which the screen supplies; without it the item line is left out.</summary>
    public Func<CombatantState, int, string>? ItemName { get; set; }

    public void EquipWeaponAndArmor(CombatantState creature)
    {
        ChampionsEquipmentServices.EquipWeaponAndArmor(
            creature,
            fight.Items.BaseItems,
            () => fight.Targets.CountTargets(creature, 1, false),
            () => fight.RecalcAttacksLeft(creature));
    }

    public bool AiMoveAttack(CombatantState creature) => Ai.AiMoveAttack(creature);

    public bool IsHelpless(CombatantState creature) => CombatActionPolicy.IsHelpless(creature);

    public bool HasRangedWeapon(CombatantState creature) => fight.Items.HasRangedWeapon(creature.Character);

    public bool HasThrowableWeapon(CombatantState creature) => fight.Items.HasThrowableWeapon(creature.Character);

    public bool FindDamagingRangedWeapon(CombatantState creature) => fight.Items.CanDamageAtRange(creature.Character);

    // DECIDED (user, 2026-12-24, CB-12): DKK's rule, whose RemoveAiEffects (fxengine.pas:744-749, DKK) is empty: flight ends no effects.
    public void RemoveAiEffects(CombatantState creature)
    {
    }

    public byte AdjustMorale(CombatantState creature, byte morale) => fight.Effects.AdjustMorale(creature, morale);

    public byte HighestEnemyMovement(CombatantState creature) => Reactions.HighestEnemyMovement(creature);

    public byte RecalcMovement(CombatantState creature) => creature.CalculateMovementRate(fight.PartyMovementModifier);

    // DECIDED (user, 2026-12-26): DKK's lowercase wording (DKK gdconsts.pas:1023-1095) in both games; CoK writes 'Got Away',
    // 'Escape is blocked' (cbtacts.pas:550-552), 'Surrenders' (combatai.pas:701), 'Is destroyed' and 'Nothing Happens...'
    // (cbtacts.pas:713, 730).
    public void Surrender(CombatantState creature, CreatureStatus status) =>
        PutOutOfPlay(creature, status, status == CreatureStatus.Running ? "got away" : "surrenders");

    public int MapFacing => settings.MapFacing;

    public AiProbe Probe(CombatantState creature, int direction) => fight.Movement.Probe(creature, direction);

    public bool RollSavingThrow(CombatantState creature) => fight.Effects.Host.RollSavingThrow(creature, 0, 0);

    // combatai.pas:380-383: 'Move/Attack, Move Left = n' stands while the computer's step is shown.
    private int? moveLine;

    public void ShowMovePrompt(int steps) => moveLine = steps;

    public bool HasEquipped(CombatantState creature, int slot) => creature.Character.Runtime.Equipped[slot] is not null;

    public byte DirectionToward(CombatantState creature, CombatantState? target) => (byte)(target is null
        ? CombatGeometry.DirectionToward(creature.X, creature.Y, 0, 0)
        : AttackFacing.Toward(creature, target));

    public bool AttemptFlee(CombatantState creature) => Reactions.AttemptFlee(creature);

    public void BeginStep(CombatantState creature, int direction, bool movementOption)
    {
        ShowTurn = movementOption || creature.Side == CombatSide.Player || fight.Map.CombatIconVisible(creature, false);
        creature.Facing = (GridDirection)direction;
        Reactions.AttacksOfOpportunity(creature, direction);
    }

    public void MoveCreature(CombatantState creature) => Reactions.MoveCreature(creature);

    public void ConsiderTerrainEffectsAfterStep(CombatantState creature) => fight.Terrain.Consider(creature, 1);

    public void TriggerMonsterSpecial(CombatantState creature) => fight.Effects.Trigger(MonsterSpecial, creature);

    public bool BandageDyingForAi() => fight.Map.BandageDying(true);

    public byte WeaponRange(CombatantState creature) => fight.Attacks.WeaponRange(creature);

    public bool CanTarget(CombatantState creature, CombatantState target) => fight.Targets.CanTarget(creature, target, false);

    public bool WalkLine(CombatantState creature, CombatantState target, ref ushort distance) =>
        fight.Movement.WalkLine(creature, target, ref distance);

    public int CountTargets(CombatantState creature, byte range) => fight.Targets.CountTargets(creature, range, false);

    public CombatantState TargetAt(int pick) =>
        fight.Targets.TargetIndices[pick - 1] ?? throw new InvalidOperationException("The target was struck out of the list.");

    public byte Distance(CombatantState creature, CombatantState target) => fight.Targets.Distance(creature, target);

    // CoK combatai.pas:559-561: the view is kept within two cells of the attacker's cell toward the target.
    public void ScrollViewToward(CombatantState creature, CombatantState target)
    {
        var toward = CombatGeometry.DirectionToward(creature.X, creature.Y, target.X, target.Y);
        var (x, y) = CombatScroll.Beside(creature.X, creature.Y, toward);
        fight.Cues.Focus(x, y, 2, 2);
    }

    public bool SweepAttack(CombatantState creature, CombatantState target) => Special.SweepAttack(creature, target);

    public void NoteAttackDirection(CombatantState creature, CombatantState target) => AttackFacing.Note(creature, target);

    public bool MakeAttack(CombatantState creature, CombatantState target, bool ranged) =>
        fight.Attacks.MakeComputerAttack(creature, target, ranged);

    // IMoveReactionServices.
    bool IMoveReactionServices<CombatantState>.IsEntangled(CombatantState creature) => HasEffect(creature, EffectKind.Entangled);

    bool IMoveReactionServices<CombatantState>.HasNoFirstAttack(CombatantState creature) => (creature.Character.Runtime.Attacks ?? 2) == 0;

    void IMoveReactionServices<CombatantState>.MeleeAttack(CombatantState attacker, CombatantState defender, bool fromBehind) =>
        fight.Attacks.MakeAttack(attacker, defender, fromBehind, null);

    void IMoveReactionServices<CombatantState>.ReactionAttack(CombatantState attacker)
    {
        ShowTurn = true;
        fight.Cues.Panel(attacker);
    }

    void IMoveReactionServices<CombatantState>.ReactionDone(CombatantState mover) => fight.Cues.Panel(mover);

    void IMoveReactionServices<CombatantState>.EscapeBlocked() =>
        fight.Cues.Add(new CombatCue<CombatantState>(null, "escape is blocked", false, false, true, BottomLine: true));

    void IMoveReactionServices<CombatantState>.GetAway(CombatantState creature) => Surrender(creature, CreatureStatus.Running);

    void IMoveReactionServices<CombatantState>.Stepped(CombatantState creature, int fromX, int fromY)
    {
        // A step that is not drawn is still heard, so it is kept too.
        Steps.Add(new(creature, fromX, fromY, creature.X, creature.Y, creature.Character.Runtime.QuickFight != 0, ShowTurn) { MovesLeft = moveLine });
        moveLine = null;
        fight.Present?.Invoke();
    }

    // fxengine.pas:658-677 PutOutOfPlayWithStatus.
    private void PutOutOfPlay(CombatantState creature, CreatureStatus status, string message)
    {
        if (!creature.Character.InPlay)
        {
            return;
        }

        // fxengine.pas:663: DisplayMapViewCentered.
        fight.Cues.Focus(creature.X, creature.Y);
        if (message.Length > 0)
        {
            fight.Cues.CreatureMessage(creature, message, true);
        }

        creature.IconSize = 0;
        creature.Character.InPlay = false;
        creature.Character.Status = status;
        if (status != CreatureStatus.Running)
        {
            creature.Character.CurrentHitPoints = 0;
        }

        creature.EndActions();
        fight.Effects.RemoveEffectsAtZeroHitPoints(creature);
    }

    private void TurnMessage(CombatantState? creature, string text, bool pause)
    {
        if (creature is null)
        {
            fight.Cues.Add(new CombatCue<CombatantState>(
                null, text, false, false, pause, BottomLine: true));
        }
        else
        {
            fight.Cues.CreatureMessage(creature, text, pause);
        }
    }
}
