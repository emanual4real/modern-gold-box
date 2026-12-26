using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Combat;

public delegate void EffectHandler<TCreature>(EffectEngine<TCreature> engine, EffectCall<TCreature> call)
    where TCreature : CombatCreature, IEffectSubject;

/// <summary>
/// fxengine.pas, the part both Pascal sources agree on: TriggerEffectsWithCondition, TriggerEffect, CheckSpellResistance,
/// CallEffectHandler, AddEffect, RemoveEffect, AddEffectWithMessage, RemoveEffectWithMessage, RollDamageDice, InflictNonWeaponDamage,
/// RestoreHitPoints, KillCreature and RemoveEffectsHp0 (CoK 245-473, 620-740, 976-1083; DKK 208-514, 677-760, 1004-1111), with
/// NullifyAttack, AddEffectIfNoLock and EffGrantItemEffect of effhndlr.pas. Which effects answer to a condition is the game's
/// <see cref="EffectTables"/>; what each does is a handler, registered by id. Line numbers below are DKK's unless they say CoK.
/// </summary>
/// <remarks>Decided (docs/krynn/dkk/compare/effhndlr.md): EH-6, a creature that only goes down is never "dying" or "killed".</remarks>
// Unimplemented: DisplayParty outside combat (the host redraws the party).
public abstract class EffectEngine<TCreature>
    where TCreature : CombatCreature, IEffectSubject
{
    private const byte Berserk = (byte)EffectKind.Berserk;
    private const byte Invisible = (byte)EffectKind.Invisible;

    private readonly Dictionary<byte, EffectHandler<TCreature>> handlers = [];
    // The nodes whose removal handler is running, each with the node that stands in the list for it now.
    private readonly Dictionary<Effect, Effect> ending = new(ReferenceEqualityComparer.Instance);
    private readonly EffectTables tables;
    private readonly DiceRoller dice;

    protected EffectEngine(
        IEffectHost<TCreature> host, EffectTables tables, IRandom random, EffectState<TCreature>? state = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(tables);
        Host = host;
        this.tables = tables;
        dice = new DiceRoller(random);
        State = state ?? new EffectState<TCreature>();
    }

    public IEffectHost<TCreature> Host { get; }

    public EffectState<TCreature> State { get; }

    /// <summary>GDVars.interfaceState = IN_COMBAT.</summary>
    public abstract bool InCombat { get; }

    /// <summary>Where the rules print their messages; nothing until a screen is attached.</summary>
    public ICombatMessages<TCreature> Messages { get; set; } = NullCombatMessages<TCreature>.Instance;

    /// <summary>fxengine.pas:RollDice, for the handlers that roll.</summary>
    public byte Roll(byte count, byte sides) => dice.Roll(count, sides);

    /// <summary>fxengine.pas:RecalcAbility: works one ability (0 Strength .. 5 Charisma) out again from its base, items and effects.</summary>
    public abstract void RecalcAbility(TCreature creature, int ability);

    /// <summary>
    /// EffHndlr.NullifyAttack (effhndlr.pas:646-652): when the effect is 0 or is the effect being added, the damage and the
    /// pending effect are cancelled.
    /// </summary>
    public void NullifyAttack(byte effectId)
    {
        if (effectId == 0 || State.CurrentEffectId == effectId)
        {
            State.CurrentDamage = 0;
            State.CurrentEffectId = 0;
        }
    }

    /// <summary>
    /// EffHndlr.AddEffectIfNoLock (effhndlr.pas:660-667): adds an effect that runs its handler on removal, unless the effect lock
    /// is set. True when it was added.
    /// </summary>
    public bool AddEffectIfNoLock(TCreature creature, byte effectId, byte strength, ushort minutes)
    {
        if (State.EffectLock != 0)
        {
            return false;
        }

        AddEffect(creature, effectId, minutes, strength, true);
        return true;
    }

    /// <summary>GDVars.effectServices.handlers[effectId] := handler.</summary>
    public void Register(byte effectId, EffectHandler<TCreature> handler) => handlers[effectId] = handler;

    /// <summary>The handler registered for an effect, for a game that adds to a shared one.</summary>
    protected EffectHandler<TCreature>? HandlerOf(byte effectId) => handlers.GetValueOrDefault(effectId);

    /// <summary>CharHlp.HasEffect: the creature's first node of the effect.</summary>
    public static Effect? Find(TCreature creature, byte effectId) =>
        creature.Effects.FirstOrDefault(effect => effect.Id == effectId);

    /// <summary>
    /// The morale after the MORALE_CHECK effects (condition 17: Bless adds 5, Charm makes it 100) ran on it (combatai.pas:555-562,
    /// DKK).
    /// </summary>
    public byte AdjustMorale(TCreature creature, byte morale)
    {
        State.MoraleValue = morale;
        Trigger(17, creature);
        return State.MoraleValue;
    }

    /// <summary>The attack rate after the MOVE_ATTACK_RATE effects (condition 18) ran on it (cbtacts.pas:565-598, DKK).</summary>
    public byte AdjustMoveAttackRate(TCreature creature, byte rate)
    {
        State.AdjustedAttackRate = rate;
        Trigger(18, creature);
        return State.AdjustedAttackRate;
    }

    /// <summary>fxengine.pas:TriggerEffectsWithCondition.</summary>
    /// <returns>The creature the caller goes on with: <paramref name="creature"/>, or the one a handler put in its place.</returns>
    // SOURCE DEFECT: none; but a condition the table does not list (22 to 24, or anything above) fires nothing, as the case
    // statement's empty arms and missing else do.
    public TCreature Trigger(int condition, TCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (condition is EffectCondition.DamageTaken or EffectCondition.EffectAdded)
        {
            CheckSpellResistance(creature);
        }

        if (tables.Conditions.TryGetValue((byte)condition, out var effects))
        {
            foreach (var effect in effects)
            {
                TriggerEffect(creature, effect);

                // fxengine.pas:TriggerEffectsWithCondition takes character as a var parameter: a handler that replaces it
                // (Reflect spell) changes the creature the effects after it act on.
                if (State.Redirect is { } redirected)
                {
                    creature = redirected;
                    State.Redirect = null;
                }
            }
        }

        return creature;
    }

    /// <summary>
    /// The first half of fxengine.pas:AddEffectWithMessage (CoK 1041-1042, DKK 1070-1071): asks the creature's effects (condition 9)
    /// whether it takes the effect.
    /// </summary>
    /// <returns>The creature the effect now acts on, which reflection changes, and whether the effect is still to be added.</returns>
    public (TCreature Creature, bool Accepted) OfferEffect(TCreature creature, byte effectId)
    {
        State.CurrentEffectId = effectId;
        creature = Trigger(EffectCondition.EffectAdded, creature);
        return (creature, State.CurrentEffectId != 0);
    }

    /// <summary>
    /// fxengine.pas:TriggerEffect: fires one effect on a creature when it has it, or, for an aura effect, when a party member
    /// carrying it has the creature in range (a range of the game's own; outside combat any carrier counts). The handler gets
    /// the node found: the creature's own, or the carrier's.
    /// </summary>
    public void TriggerEffect(TCreature creature, byte effectId)
    {
        var node = Find(creature, effectId);
        var found = node is not null;
        if (!found && tables.AuraRanges.TryGetValue(effectId, out var range))
        {
            foreach (var candidate in Host.Party)
            {
                var carried = Find(candidate, effectId);
                if (carried is null)
                {
                    continue;
                }

                if (!InCombat || Host.InRange(candidate, range, creature))
                {
                    found = true;
                    node = carried;
                    break;
                }
            }
        }

        if (found)
        {
            CallHandler(effectId, creature, node, false);
        }
    }

    /// <summary>
    /// ViewChar.ToggleItemEffect (viewchar.pas:592-596) and Magic (magic.pas:1855-1856) for an item whose special is an effect to
    /// grant: sets the handler override and calls the handler, which adds the item's effect to the creature, or on
    /// <paramref name="removed"/> takes it away.
    /// </summary>
    public void CallItemHandler(TCreature creature, IEffectItem item, bool removed)
    {
        State.HandlerOverrideActive = true;
        State.OverrideItem = item;
        CallHandler(item.Special, creature, null, removed);
    }

    /// <summary>
    /// EffHndlr.EffGrantItemEffect (effhndlr.pas:1828-1837): clears the override, then adds the item's effect (strength 255, no
    /// end, run again on removal) or, when the item is unreadied, removes it.
    /// </summary>
    // SOURCE DEFECT (C# requirement): the resource is the item the caller passed; effhndlr.pas:1832-1836 read it without a nil
    // check. With no item the override is cleared and nothing else happens.
    private void GrantItemEffect(TCreature creature, bool removed)
    {
        State.HandlerOverrideActive = false;
        var item = State.OverrideItem;
        State.OverrideItem = null;
        if (item is null)
        {
            return;
        }

        if (removed)
        {
            RemoveEffect(creature, item.Effect);
        }
        else
        {
            AddEffect(creature, item.Effect, 0, 255, true);
        }
    }

    /// <summary>fxengine.pas:CallEffectHandler: the item handler while the override is set, else the effect's own.</summary>
    public void CallHandler(byte effectId, TCreature creature, Effect? node, bool removed)
    {
        if (State.HandlerOverrideActive)
        {
            GrantItemEffect(creature, removed);
            return;
        }

        if (handlers.TryGetValue(effectId, out var handler))
        {
            handler(this, new EffectCall<TCreature>(creature, node, removed));
        }
    }

    /// <summary>
    /// fxengine.pas:CheckSpellResistance: against a magical attack, a creature with spell resistance resists on d100 at most
    /// its resistance plus (11 - caster level) x 5, which zeroes the damage and, but for the effects it does not stop, the effect.
    /// </summary>
    // DECIDED (user, 2026-12-25, EH-10): both games use DKK's rule (311-329), which also resists magical damage alone. CoK's source
    // (347-370) resists only while an effect id is set, so a damage-only spell depended on the id an earlier effect had left.
    // SOURCE DEFECT: an effect that is not magical damage is resisted only while currentDamage is 0 (CoK fxengine.pas:355, DKK 317).
    // Nothing clears it before a spell, so after a hit that did damage, resistance does not stop such an effect.
    public void CheckSpellResistance(TCreature creature)
    {
        var resistance = creature.SpellResistance;
        if (resistance == 0 || (State.CurrentEffectId == 0 && (State.ElementMask & 0x08) == 0))
        {
            return;
        }

        if (State.CurrentDamage != 0 && (State.ElementMask & 0x08) == 0)
        {
            return;
        }

        var level = Host.CasterLevel(State.CurrentSpellIndex);
        var chance = unchecked((byte)(resistance + (11 - level) * 5));
        if (dice.Roll(1, 100) <= chance)
        {
            State.CurrentDamage = 0;
            if (!tables.NotStoppedByResistance.Contains(State.CurrentEffectId))
            {
                State.CurrentEffectId = 0;
            }
        }
    }

    /// <summary>Puts a changed copy of an effect node in the place of the creature's node (a handler changed its strength).</summary>
    public static void ReplaceNode(TCreature creature, Effect node, Effect replacement) =>
        creature.Effects = [.. creature.Effects.Select(effect => ReferenceEquals(effect, node) ? replacement : effect)];

    /// <summary>
    /// <see cref="ReplaceNode"/> for a handler: when the node is being removed, the changed copy is what the removal takes out.
    /// </summary>
    public void ChangeNode(TCreature creature, Effect node, Effect replacement)
    {
        ReplaceNode(creature, node, replacement);
        foreach (var (removed, current) in ending)
        {
            if (ReferenceEquals(current, node))
            {
                ending[removed] = replacement;
                break;
            }
        }
    }

    /// <summary>fxengine.pas:AddEffect: a new node at the end of the creature's list.</summary>
    public static void AddEffect(TCreature creature, byte effectId, ushort minutes, byte strength, bool onRemove) =>
        creature.Effects = [.. creature.Effects, new Effect(effectId, minutes, strength, (byte)(onRemove ? 1 : 0))];

    /// <summary>
    /// fxengine.pas:RemoveEffect: takes out the given node, or the creature's first of the effect; the node's handler runs first
    /// when it asks for that on removal.
    /// </summary>
    public void RemoveEffect(TCreature creature, byte effectId, Effect? node = null)
    {
        node ??= Find(creature, effectId);
        if (node is null)
        {
            return;
        }

        node = RunRemovalHandler(creature, node);
        var effects = creature.Effects.ToList();
        var index = effects.FindIndex(effect => ReferenceEquals(effect, node));
        if (index >= 0)
        {
            effects.RemoveAt(index);
            creature.Effects = effects;
        }

        // fxengine.pas: CoK 299-302, DKK 257-260.
        if (tables.AbilityAfterRemoval.TryGetValue(effectId, out var abilities))
        {
            foreach (var ability in abilities)
            {
                RecalcAbility(creature, ability);
            }
        }
    }

    /// <summary>
    /// The first half of RemoveEffect: a node that asks for it has its handler run, while the creature still has the node.
    /// </summary>
    // SOURCE DEFECT (C# requirement): some handlers end by removing their own effect (CoK effhndlr.pas:777, 872, 1721). The node being
    // removed is still in the list, so in both sources (CoK fxengine.pas:285-286) its handler is called again, without end when nothing
    // it tests has changed. A node whose handler is running is not given to it again.
    /// <returns>The node to take out: the one given, or the copy the handler put in its place.</returns>
    public Effect RunRemovalHandler(TCreature creature, Effect node)
    {
        if (node.OnRemove == 0 || ending.Any(entry => ReferenceEquals(entry.Key, node) || ReferenceEquals(entry.Value, node)))
        {
            return node;
        }

        ending.Add(node, node);
        try
        {
            CallHandler(node.Id, creature, node, true);
            return ending[node];
        }
        finally
        {
            ending.Remove(node);
        }
    }

    /// <summary>FxEngine.RemoveInvisibility (724-730): removes each Invisible node.</summary>
    public void RemoveInvisibility(TCreature creature)
    {
        while (Find(creature, Invisible) is { } node)
        {
            RemoveEffect(creature, Invisible, node);
        }
    }

    /// <summary>FxEngine.RemoveEffectWithMessage (751-760): cures the creature of an effect it has; true when it had it.</summary>
    public bool RemoveEffectWithMessage(TCreature creature, byte effectId)
    {
        if (Find(creature, effectId) is not { } node)
        {
            return false;
        }

        Messages.CreatureMessage(creature, tables.Texts.Cured, true);
        RemoveEffect(creature, effectId, node);
        return true;
    }

    /// <summary>
    /// fxengine.pas:AddEffectWithMessage: asks the creature's effects (condition 9) whether it takes the effect, then puts it
    /// on, replacing a copy that lasts. False when it is unaffected.
    /// </summary>
    // Unimplemented: the messages of the callers that pass none are not yet wired.
    public bool AddEffectWithMessage(
        TCreature creature,
        byte effectId,
        ushort minutes,
        byte strength,
        bool onRemove,
        bool saveNegates,
        bool saved,
        string message = "")
    {
        (creature, var accepted) = OfferEffect(creature, effectId);
        if (!accepted || (saved && saveNegates))
        {
            Messages.CreatureMessage(creature, tables.Texts.Unaffected, true);
            return false;
        }

        if (Find(creature, effectId) is { Duration: > 0 } existing)
        {
            RemoveEffect(creature, effectId, existing);
        }

        AddEffect(creature, effectId, minutes, strength, onRemove);
        if (message.Length > 0)
        {
            Messages.NameAnimation(creature, true, message);
            Messages.ClearWindow();
        }

        return true;
    }

    /// <summary>fxengine.pas:RollDamageDice (677-681): RollDice that keeps the dice count in GDVars.currentDiceCount.</summary>
    public byte RollDamageDice(byte count, byte sides)
    {
        State.CurrentDiceCount = count;
        return Roll(count, sides);
    }

    /// <summary>
    /// fxengine.pas:InflictNonWeaponDamage (CoK 976-1032, DKK 1004-1064): damage from a spell or an effect, which the creature's
    /// effects may change (condition 6, and 20 when it did not save). A made save takes all of it (reduction 1) or half of it
    /// (reduction 2). A hit that takes hit points breaks a spell being cast; a creature that goes down has its hit point effects run
    /// and leaves the arena.
    /// </summary>
    /// <returns>The creature damaged, which reflection changes, and the hit points taken from it.</returns>
    public (TCreature Creature, byte Dealt) InflictNonWeaponDamage(TCreature creature, byte damage, byte reduction, bool saved)
    {
        ArgumentNullException.ThrowIfNull(creature);
        State.CurrentDamage = damage;
        creature = Trigger(EffectCondition.DamageTaken, creature);
        if (!saved)
        {
            creature = Trigger(EffectCondition.DamageNotSaved, creature);
        }
        else if (reduction == 1)
        {
            State.CurrentDamage = 0;
        }
        else if (reduction == 2)
        {
            State.CurrentDamage /= 2;
        }

        if (State.CurrentDamage == 0 || !creature.InPlay)
        {
            return (creature, 0);
        }

        var dealt = (byte)Math.Min(State.CurrentDamage, (int)creature.HitPoints);
        Messages.DamageTaken(
            creature,
            State.CurrentDamage,
            State.ElementMask,
            tables.Texts.DamageMessage(State.CurrentDamage, State.ElementMask));
        Host.InflictDamage(creature, State.CurrentDamage);
        if (InCombat)
        {
            creature.CanCast = false;
            if (creature.SpellCast > 0)
            {
                Messages.SpellLost(creature, tables.Texts.LostSpell);
                Host.RemoveSpell(creature, creature.SpellCast);
                Host.EndActions(creature);
            }
        }

        if (creature.InPlay)
        {
            Messages.ClearWindow();
            return (creature, dealt);
        }

        Messages.GoesDown(creature, DownMessage(creature));
        if (!InCombat)
        {
            Messages.Pause();
            Messages.ClearWindow();
            return (creature, dealt);
        }

        RemoveEffectsAtZeroHitPoints(creature);
        Trigger(EffectCondition.HitPointsZero, creature);
        if (!creature.InPlay && creature.Status != CreatureStatus.Exploded)
        {
            Host.CreatureDowned(creature);
        }
        else
        {
            Messages.Pause();
        }

        Messages.ClearWindow();
        return (creature, dealt);
    }

    // CoK 1014-1018, DKK 1041-1050.
    // DECIDED (user, 2026-12-25, EH-6): DKK's rule for both games; CoK's source does not test the flag, and no CoK monster has it.
    private string DownMessage(TCreature creature)
    {
        if (creature.OnlyGoesDown)
        {
            return tables.Texts.GoesDown;
        }

        return creature.Status switch
        {
            CreatureStatus.Dying => tables.Texts.GoesDown + tables.Texts.DyingSuffix,
            CreatureStatus.Dead or CreatureStatus.Stoned or CreatureStatus.Gone => tables.Texts.Killed,
            _ => tables.Texts.GoesDown,
        };
    }

    /// <summary>
    /// fxengine.pas:RestoreHitPoints (CoK 1055-1083, DKK 1086-1111): a creature that is up, animated, unconscious or dying gets hit
    /// points back, to its maximum; with <paramref name="onlyWhenHurt"/> only when it is hurt. A dying creature becomes unconscious,
    /// and an unconscious one out of a fight gets up. True when it was healed.
    /// </summary>
    // The sum is a Byte in both sources and wraps before the cap (hit points above 127 are not reachable in practice).
    public bool RestoreHitPoints(TCreature creature, byte hitPoints, bool onlyWhenHurt)
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (creature.Status is not (CreatureStatus.Okay or CreatureStatus.Animated or CreatureStatus.Unconscious or CreatureStatus.Dying) ||
            (onlyWhenHurt && creature.HitPoints >= creature.MaximumHitPoints))
        {
            return false;
        }

        creature.HitPoints = Math.Min(unchecked((byte)(creature.HitPoints + hitPoints)), creature.MaximumHitPoints);
        if (!creature.InPlay)
        {
            if (creature.Status == CreatureStatus.Dying)
            {
                creature.Status = CreatureStatus.Unconscious;
            }

            if (creature.Status == CreatureStatus.Unconscious && !InCombat)
            {
                creature.Status = CreatureStatus.Okay;
                creature.InPlay = true;
            }
        }

        return true;
    }

    /// <summary>fxengine.pas:RemoveEffectsHp0: one copy of each effect that ends at 0 hit points goes.</summary>
    public void RemoveEffectsAtZeroHitPoints(TCreature creature)
    {
        foreach (var id in tables.EndAtZeroHitPoints)
        {
            RemoveEffect(creature, id);
        }

        if (creature.IsAnimatedMember && Find(creature, Berserk) is not null)
        {
            creature.Side = CombatSide.Player;
        }
    }

    /// <summary>
    /// fxengine.pas:KillCreature (CoK 245-263, DKK 208-227): a creature that is not already stoned, dead or gone goes out of play with
    /// the status and leaves the arena. The message, "is killed" unless given, is printed even for one already out of play.
    /// </summary>
    public void KillCreature(TCreature creature, CreatureStatus status, string? message = null)
    {
        ArgumentNullException.ThrowIfNull(creature);
        Messages.CreatureMessage(creature, message ?? tables.Texts.Killed, false);
        if (creature.Status is CreatureStatus.Stoned or CreatureStatus.Dead or CreatureStatus.Gone)
        {
            return;
        }

        creature.Status = status;
        creature.InPlay = false;
        creature.HitPoints = 0;
        RemoveEffectsAtZeroHitPoints(creature);
        Trigger(EffectCondition.HitPointsZero, creature);
        if (!creature.InPlay && creature.Status != CreatureStatus.Exploded)
        {
            Host.CreatureDowned(creature);
        }

        Messages.Pause();
        Messages.ClearWindow();
    }
}
