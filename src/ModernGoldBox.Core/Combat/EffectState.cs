using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Combat;

/// <summary>An item that grants an effect while it is readied; each game's item type implements it.</summary>
public interface IEffectItem
{
    /// <summary>The effect the item grants.</summary>
    byte Effect { get; }

    /// <summary>What readying the item does.</summary>
    byte Special { get; }
}

/// <summary>The effect fields of GDVars the handlers read and write (DKK gdvars.pas:411-443; CoK keeps the same ones under other names).</summary>
public sealed class EffectState<TCreature>
    where TCreature : CombatCreature
{
    /// <summary>GDVars.currentEffectId: the effect being added; an effect that refuses it sets 0.</summary>
    public byte CurrentEffectId { get; set; }

    /// <summary>GDVars.currentDamage.</summary>
    public byte CurrentDamage { get; set; }

    /// <summary>GDVars.elementMask: bit $08 is a magical attack.</summary>
    public byte ElementMask { get; set; }

    /// <summary>GDVars.currentSpellIndex.</summary>
    public byte CurrentSpellIndex { get; set; }

    /// <summary>GDVars.areaSpellActive: an area spell is being resolved (it never strikes a mirror image).</summary>
    public byte AreaSpellActive { get; set; }

    /// <summary>GDVars.spellTargetState.targets: the creatures the spell being cast is aimed at.</summary>
    public List<TCreature?> SpellTargets { get; } = [];

    /// <summary>The pick that took a weighted target selection past its budget; the spell does not affect it. Null when none did.</summary>
    public TCreature? OverBudgetPick { get; set; }

    /// <summary>GDVars.targetX: the column of the cell a spell or attack is aimed at.</summary>
    public int TargetX { get; set; }

    /// <summary>GDVars.targetY: the row of the cell a spell or attack is aimed at.</summary>
    public int TargetY { get; set; }

    /// <summary>
    /// What a handler's <c>var character</c> assignment becomes (Reflect spell, effhndlr.pas:1420): the creature the rest of the
    /// condition's effects, and the caller, act on instead. Trigger takes it and clears it.
    /// </summary>
    public TCreature? Redirect { get; set; }

    /// <summary>GDVars.targetRefused: set by a veto effect.</summary>
    public bool TargetRefused { get; set; }

    /// <summary>GDVars.currentSaveRoll.</summary>
    public byte CurrentSaveRoll { get; set; }

    /// <summary>GDVars.currentCharacter: the creature whose action the effects are being asked about.</summary>
    public TCreature? CurrentCreature { get; set; }

    /// <summary>GDVars.currentSaveType: the kind of saving throw being rolled.</summary>
    public byte CurrentSaveType { get; set; }

    /// <summary>GDVars.currentSaveResult: true while a throw is rolled, then whether the last throw was made.</summary>
    public bool CurrentSaveResult { get; set; }

    /// <summary>GDVars.recentlySaved: the game-saved flag, which Fire Shield (cold) tests where it means a saving throw.</summary>
    public bool RecentlySaved { get; set; }

    /// <summary>GDVars.effectLock: while set, AddEffectIfNoLock adds nothing (a slow poison being ended removes its own hit effect).</summary>
    public byte EffectLock { get; set; }

    /// <summary>GDVars.currentDiceCount: the dice count of the last RollDamageDice (fxengine.pas:679), which Shock heals fire slows reads.</summary>
    public byte CurrentDiceCount { get; set; }

    /// <summary>GDVars.adjustedAttackRate: the rate the MOVE_ATTACK_RATE effects (condition 18) change.</summary>
    public byte AdjustedAttackRate { get; set; }

    /// <summary>GDVars.movementRate: the movement the MOVE_ATTACK_RATE effects change.</summary>
    public byte MovementRate { get; set; }

    /// <summary>GDVars.agePassFlag: set when Haste ages a creature a year.</summary>
    public byte AgePassFlag { get; set; }

    /// <summary>
    /// GDVars.handlerOverrideActive: while set, the next handler call goes to the item handler (EffGrantItemEffect) with the item
    /// in <see cref="OverrideItem"/>; the item handler clears it.
    /// </summary>
    public bool HandlerOverrideActive { get; set; }

    /// <summary>The item the override call passes as its resource (the effect node's place in CallEffectHandler's arguments).</summary>
    public IEffectItem? OverrideItem { get; set; }

    /// <summary>GDVars.usingItem: the spell being cast comes from an item.</summary>
    public bool UsingItem { get; set; }

    /// <summary>GDVars.yellTarget: the creature whose yell taunted the others.</summary>
    public TCreature? YellTarget { get; set; }

    /// <summary>GDVars.spellCost: what the last spell charged for a target, or an effect's strength (Dispel Magic); CloudDispelled reads what is left in it.</summary>
    public byte SpellCost { get; set; }

    /// <summary>GDVars.spellBudget: the pool Sleep and Death Spell spend, and the chance Dispel Magic ends an effect or cloud.</summary>
    public byte SpellBudget { get; set; }

    /// <summary>GDVars.moraleValue.</summary>
    public byte MoraleValue { get; set; }
}

/// <summary>One call of an effect handler (effhndlr.pas: character, resource, removed).</summary>
/// <param name="Creature">The creature the effect acts on.</param>
/// <param name="Node">The effect node (the creature's own, or an aura carrier's); null when there is none.</param>
/// <param name="Removed">True when the effect is being removed.</param>
public sealed record EffectCall<TCreature>(TCreature Creature, Effect? Node, bool Removed)
    where TCreature : CombatCreature;
