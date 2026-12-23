using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Moons;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The effect fields of GDVars the handlers read and write (gdvars.pas:411-443).</summary>
public sealed class EffectState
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
    public List<RoundCreature?> SpellTargets { get; } = [];

    /// <summary>GDVars.targetX: the column of the cell a spell or attack is aimed at.</summary>
    public int TargetX { get; set; }

    /// <summary>GDVars.targetY: the row of the cell a spell or attack is aimed at.</summary>
    public int TargetY { get; set; }

    /// <summary>
    /// What a handler's <c>var character</c> assignment becomes (Reflect spell, effhndlr.pas:1420): the creature the rest of the
    /// condition's effects, and the caller, act on instead. Trigger takes it and clears it.
    /// </summary>
    public RoundCreature? Redirect { get; set; }

    /// <summary>GDVars.targetRefused: set by a veto effect.</summary>
    public bool TargetRefused { get; set; }

    /// <summary>GDVars.currentSaveRoll.</summary>
    public byte CurrentSaveRoll { get; set; }

    /// <summary>GDVars.currentCharacter: the creature whose action the effects are being asked about.</summary>
    public RoundCreature? CurrentCreature { get; set; }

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
    public Item? OverrideItem { get; set; }

    /// <summary>GDVars.usingItem: the spell being cast comes from an item.</summary>
    public bool UsingItem { get; set; }

    /// <summary>GDVars.yellTarget: the kender whose yell taunted the others.</summary>
    public RoundCreature? YellTarget { get; set; }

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
public sealed record EffectCall(RoundCreature Creature, Effect? Node, bool Removed);

public delegate void EffectHandler(EffectEngine engine, EffectCall call);

/// <summary>The item FindDamagingWeapon returns: its magical plus and its weapon class (0 slashing, 1 piercing, $80 bashing).</summary>
public readonly record struct DamagingWeaponInfo(int Plus, byte WeaponClass);

/// <summary>What the effect engine asks of the rest of the game.</summary>
/// <remarks>As an <see cref="IRobeMoonSource"/> it gives the moon phase of a mage's robe order (GDVars.zone0^.ecl[robeOrder + $4CF8]).</remarks>
public interface IEffectServices : IRobeMoonSource
{
    /// <summary>The party's members (GDVars.partyHead and its chain); an aura may be carried by one of them.</summary>
    IEnumerable<RoundCreature> Party { get; }

    /// <summary>Everyone in the fight, party and monsters, in the order of the character chain (GDVars.partyHead and its next links).</summary>
    IEnumerable<RoundCreature> Creatures { get; }

    /// <summary>CharHlp.GetCasterLevel(spell) for GDVars.currentCharacter.</summary>
    byte CasterLevel(byte spell);

    /// <summary>CharHlp.RecalcStats.</summary>
    void RecalcStats(RoundCreature creature);

    /// <summary>The ITEMS table (GDVars.baseItems), or null when it is not loaded; RecalcClassStats puts away items by it.</summary>
    DeathKnightsOfKrynn.Core.Items.BaseItemTable? ItemTable { get; }

    /// <summary>GDConsts.spellTable[spell].saveType.</summary>
    byte SpellSaveType(byte spell);

    /// <summary>The magical plus of the creature's readied weapon (equipped[0]^.plus); 0 with none.</summary>
    byte WeaponPlus(RoundCreature creature);

    /// <summary>
    /// EffHndlr.FindDamagingWeapon(creature) (effhndlr.pas:1087-1100): the missile the readied weapon fires or throws, else the
    /// readied weapon; null with nothing readied (equipped[0] = nil), which is also how a caller tests for a readied weapon.
    /// </summary>
    DamagingWeaponInfo? FindDamagingWeapon(RoundCreature creature);

    /// <summary>
    /// Pathing.BuildTargetList(cell, range, any direction, ...) for the creature: everything in the arena a line reaches within the
    /// range, the creature itself first (GDVars.targetList[1]) and then the rest nearest first.
    /// </summary>
    IReadOnlyList<RoundCreature> BuildTargetList(RoundCreature seeker, byte range);

    /// <summary>CharHlp.RemoveSpell(creature, spell): the creature loses the memorized spell it was casting.</summary>
    void RemoveSpell(RoundCreature creature, byte spell);

    /// <summary>CharHlp.InflictDamage(creature, damage): takes the hit points off, and in a fight the team count and the initiative.</summary>
    void InflictDamage(RoundCreature creature, byte damage);

    /// <summary>CbtMap.CreatureDowned(creature): takes a creature that went down out of the arena.</summary>
    void CreatureDowned(RoundCreature creature);

    /// <summary>FxEngine.RollSavingThrow(creature, saveType, modifier): a saving throw of the given type, true when made.</summary>
    bool RollSavingThrow(RoundCreature creature, byte saveType, byte modifier);

    /// <summary>CharHlp.CalcDistance(creature, target).</summary>
    byte Distance(RoundCreature creature, RoundCreature? target);

    /// <summary>Whether the creature is within <paramref name="range"/> cells of the carrier (Pathing.BuildTargetList).</summary>
    bool InRange(RoundCreature carrier, byte range, RoundCreature creature);
}

/// <summary>
/// fxengine.pas (DKK): TriggerEffectsWithCondition (331-514), TriggerEffect (272-329), CheckSpellResistance (311-329), CallEffectHandler
/// (229-235), AddEffect (683-702), RemoveEffect (237-270), AddEffectWithMessage (1065-1085), KillCreature (208-227) and
/// RemoveEffectsHp0 (732-742). Which effects answer to a condition is a table; what each does is a handler, registered by id.
/// </summary>
// Audited 2026-12-23: the handlers are registered by BasicEffectHandlers, StatusEffectHandlers, DamageEffectHandlers and the other
// *EffectHandlers. Of the 113 numbered slots of effhndlr.pas:InitEffectHandlers, 24 have no registration here: EffNone (5, 12, 14, 16, 19, 38, 43,
// 44, 46, 51, 61, 82, 102, 116, 119, 120), EffNoneB (40), EffNoneC (56) or empty procedures (55 EffPoisoned, 91 EffWantsToKill, 109 EffLayOnHandsUsed,
// 113 Frost Giant Strength, 9 EffMagicalBoots), so there is nothing to port; effect 6 (EffEndActions) was missing and is registered now.
// Unimplemented: the callers of CallItemHandler (Magic's curse removal), the pauses.
public sealed class EffectEngine
{
    // gdconsts/fxengine.pas:331-514: the effects each condition fires, in order (conditions 0, 13 and 22-24 fire none).
    private static readonly Dictionary<byte, byte[]> ConditionEffects = new()
    {
        [1] = [25, 32, 37],
        [2] = [2, 64, 67, 68, 69, 74, 86, 88],
        [3] = [64, 67, 68, 69, 74, 86],
        [4] = [7, 29, 34, 105, 108, 114, 115, 117],
        [5] = [28, 41, 66, 103, 93, 112],
        [6] = [10, 17, 20, 28, 59, 63, 65, 71, 73, 75, 76, 83, 87, 98, 101],
        [7] = [3, 6, 27, 31, 57, 52, 53],
        [8] = [89],
        [9] = [18, 57, 59, 63, 71, 80, 87, 92, 95, 96, 97, 98, 99, 101, 116],
        [10] = [1, 7, 26, 33, 36, 49, 108, 118],
        [11] = [4, 8, 13, 17, 30, 33, 45, 48, 57, 60],
        [12] = [8, 10, 17, 20, 33, 36, 45, 48, 49, 50, 54, 57, 94, 99],
        [14] = [81, 85, 78, 90, 100, 104, 106],
        [15] = [11, 21, 30, 61, 70, 72, 79, 77, 84],
        [16] = [25, 32, 37, 47, 89],
        [17] = [1, 11],
        [18] = [9, 39, 42],
        [19] = [11, 23],
        [20] = [50, 54],
        [21] = [35],
    };

    private const byte DamageTaken = 6;
    private const byte DamageNotSaved = 20;
    private const byte HitPointsZero = 13;
    private const byte RemovedStatus = 10;
    private const byte EffectAdded = 9;
    private const byte SpellResistanceHolds1 = 91;
    private const byte SpellResistanceHolds2 = 82;
    private const byte Berserk = 77;
    private const byte AnimatedPlayer = 0xB3;

    // The aura effects TriggerEffect finds on another creature: Silence, Protection from Evil radius, 46 and Prayer.
    private static readonly byte[] AuraEffects = [21, 45, 46, 49];

    // gdconsts.pas:274: the effects that end when a creature goes to 0 hit points.
    private static readonly byte[] HitPointEffectIds =
        [3, 6, 11, 21, 23, 27, 30, 31, 35, 52, 53, 77, 106, 107, 111, 118];

    private readonly Dictionary<byte, EffectHandler> handlers = [];
    private readonly IEffectServices services;
    private readonly DiceRoller dice;
    private readonly CombatState combat;

    public EffectEngine(IEffectServices services, CombatState combat, IRandom random, EffectState? state = null)
    {
        this.services = services;
        this.combat = combat;
        dice = new DiceRoller(random);
        State = state ?? new EffectState();
        BasicEffectHandlers.Register(this);
        RollEffectHandlers.Register(this);
        ResistanceEffectHandlers.Register(this);
        DamageEffectHandlers.Register(this);
        PoisonEffectHandlers.Register(this);
        StatusEffectHandlers.Register(this);
        SpellEffectHandlers.Register(this);
        DrainEffectHandlers.Register(this);
        MiscEffectHandlers.Register(this);
    }

    public EffectState State { get; }

    /// <summary>The fight, for the handlers that read its attack roll.</summary>
    public CombatState Combat => combat;

    public IEffectServices Services => services;

    /// <summary>Where the rules print their messages; nothing until a screen is attached.</summary>
    public ICombatMessages Messages { get; set; } = NullCombatMessages.Instance;

    /// <summary>fxengine.pas:RollDice, for the handlers that roll.</summary>
    public byte Roll(byte count, byte sides) => dice.Roll(count, sides);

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
    public bool AddEffectIfNoLock(RoundCreature creature, byte effectId, byte strength, ushort minutes)
    {
        if (State.EffectLock != 0)
        {
            return false;
        }

        AddEffect(creature, effectId, minutes, strength, true);
        return true;
    }

    /// <summary>GDVars.effectServices.handlers[effectId] := handler.</summary>
    public void Register(byte effectId, EffectHandler handler) => handlers[effectId] = handler;

    /// <summary>CharHlp.HasEffect: the creature's first node of the effect.</summary>
    public static Effect? Find(RoundCreature creature, byte effectId) =>
        creature.Character.Effects.FirstOrDefault(effect => effect.Id == effectId);

    /// <summary>fxengine.pas:TriggerEffectsWithCondition.</summary>
    // SOURCE DEFECT: none; but a condition the table does not list (22 to 24, or anything above) fires nothing, as the case
    // statement's empty arms and missing else do.
    public void Trigger(int condition, RoundCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        if (condition is DamageTaken or EffectAdded)
        {
            CheckSpellResistance(creature);
        }

        if (ConditionEffects.TryGetValue((byte)condition, out var effects))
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
    }

    /// <summary>
    /// fxengine.pas:TriggerEffect: fires one effect on a creature when it has it, or, for an aura effect, when a party member
    /// carrying it has the creature in range (6 cells for Prayer, else 1; outside combat any carrier counts). The handler gets
    /// the node found: the creature's own, or the carrier's.
    /// </summary>
    public void TriggerEffect(RoundCreature creature, byte effectId)
    {
        var node = Find(creature, effectId);
        var found = node is not null;
        if (!found && AuraEffects.Contains(effectId))
        {
            foreach (var candidate in services.Party)
            {
                var carried = Find(candidate, effectId);
                if (carried is null)
                {
                    continue;
                }

                if (!combat.InCombat || services.InRange(candidate, effectId == 49 ? (byte)6 : (byte)1, creature))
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
    public void CallItemHandler(RoundCreature creature, Item item, bool removed)
    {
        State.HandlerOverrideActive = true;
        State.OverrideItem = item;
        CallHandler(item.Special, creature, null, removed);
    }

    /// <summary>
    /// ViewChar.ToggleItemEffect (viewchar.pas:569-613): what readying (<paramref name="equipping"/>) or unreadying an item does to the
    /// creature by the item's special: 0 and 2 grant or take away the item's effect (<see cref="CallItemHandler"/>), 3 and 5 work
    /// Strength out again, and 9 takes the Spiritual hammer effect away when unreadied.
    /// </summary>
    // The source acts on GDVars.currentCharacter; the creature is a parameter here.
    public void ToggleItemEffect(RoundCreature creature, Item item, bool equipping)
    {
        switch (item.Special & 0x7F)
        {
            case 0 or 2:
                CallItemHandler(creature, item, !equipping);
                break;
            case 3 or 5:
                RecalcAbility(creature, 0);
                break;
            case 9 when !equipping:
                RemoveEffect(creature, SpiritualHammerEffect);
                break;
        }
    }

    private const byte SpiritualHammerEffect = 23;

    /// <summary>
    /// EffHndlr.EffGrantItemEffect (effhndlr.pas:1828-1837): clears the override, then adds the item's effect (strength 255, no
    /// end, run again on removal) or, when the item is unreadied, removes it.
    /// </summary>
    // SOURCE DEFECT (C# requirement): the resource is the item the caller passed; effhndlr.pas:1832-1836 read it without a nil
    // check. With no item the override is cleared and nothing else happens.
    private void GrantItemEffect(RoundCreature creature, bool removed)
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
    public void CallHandler(byte effectId, RoundCreature creature, Effect? node, bool removed)
    {
        if (State.HandlerOverrideActive)
        {
            GrantItemEffect(creature, removed);
            return;
        }

        if (handlers.TryGetValue(effectId, out var handler))
        {
            handler(this, new EffectCall(creature, node, removed));
        }
    }

    /// <summary>
    /// fxengine.pas:CheckSpellResistance: against a magical attack, a creature with spell resistance resists on d100 at most
    /// its resistance plus (11 - caster level) x 5, which zeroes the damage and, but for effects 91 and 82, the effect.
    /// </summary>
    public void CheckSpellResistance(RoundCreature creature)
    {
        var resistance = creature.Character.Combat.SpellResistance;
        if (resistance == 0 || (State.CurrentEffectId == 0 && (State.ElementMask & 0x08) == 0))
        {
            return;
        }

        if (State.CurrentDamage != 0 && (State.ElementMask & 0x08) == 0)
        {
            return;
        }

        var level = services.CasterLevel(State.CurrentSpellIndex);
        var chance = unchecked((byte)(resistance + (11 - level) * 5));
        if (dice.Roll(1, 100) <= chance)
        {
            State.CurrentDamage = 0;
            if (State.CurrentEffectId is not (SpellResistanceHolds1 or SpellResistanceHolds2))
            {
                State.CurrentEffectId = 0;
            }
        }
    }

    /// <summary>Puts a changed copy of an effect node in the place of the creature's node (a handler changed its strength).</summary>
    public static void ReplaceNode(RoundCreature creature, Effect node, Effect replacement) =>
        creature.Character.Effects = [.. creature.Character.Effects.Select(effect => ReferenceEquals(effect, node) ? replacement : effect)];

    /// <summary>fxengine.pas:AddEffect: a new node at the end of the creature's list.</summary>
    public static void AddEffect(RoundCreature creature, byte effectId, ushort minutes, byte strength, bool onRemove) =>
        creature.Character.Effects = [.. creature.Character.Effects, new Effect(effectId, minutes, strength, (byte)(onRemove ? 1 : 0))];

    /// <summary>
    /// fxengine.pas:RemoveEffect: takes out the given node, or the creature's first of the effect; the node's handler runs first
    /// when it asks for that on removal.
    /// </summary>
    public void RemoveEffect(RoundCreature creature, byte effectId, Effect? node = null)
    {
        node ??= Find(creature, effectId);
        if (node is null)
        {
            return;
        }

        if (node.OnRemove != 0)
        {
            CallHandler(effectId, creature, node, true);
        }

        var effects = creature.Character.Effects.ToList();
        var index = effects.FindIndex(effect => ReferenceEquals(effect, node));
        if (index >= 0)
        {
            effects.RemoveAt(index);
            creature.Character.Effects = effects;
        }

        // fxengine.pas:257-260.
        if (effectId == Friends)
        {
            RecalcAbility(creature, 5);
        }

        if (effectId is Enlarge or StrengthEffect)
        {
            RecalcAbility(creature, 0);
        }
    }

    /// <summary>fxengine.pas:RecalcAbility: works one ability (0 Strength .. 5 Charisma) out again from its base, items and effects.</summary>
    public void RecalcAbility(RoundCreature creature, int ability) => AbilityRecalculator.Recalc(this, creature, ability);

    private const byte Friends = 14;
    private const byte Enlarge = 12;
    private const byte StrengthEffect = 38;

    /// <summary>FxEngine.RemoveInvisibility (724-730): removes each Invisible node.</summary>
    public void RemoveInvisibility(RoundCreature creature)
    {
        while (Find(creature, Invisible) is { } node)
        {
            RemoveEffect(creature, Invisible, node);
        }
    }

    /// <summary>FxEngine.RemoveEffectWithMessage (751-760): cures the creature of an effect it has; true when it had it.</summary>
    public bool RemoveEffectWithMessage(RoundCreature creature, byte effectId)
    {
        if (Find(creature, effectId) is not { } node)
        {
            return false;
        }

        Messages.CreatureMessage(creature, CombatMessageText.Cured, true);
        RemoveEffect(creature, effectId, node);
        return true;
    }

    /// <summary>CharHlp.IsHelpless (684-691): the creature has Held (52), Sleep (53) or the effect 31.</summary>
    public static bool IsHelpless(RoundCreature creature) =>
        creature.Character.Effects.Any(effect => effect.Id is 31 or 52 or 53);

    /// <summary>
    /// FxEngine.YellTaunt (192-206): the yeller becomes the yell target, and every okay creature of Intelligence above 3 on another
    /// side that is not helpless and fails a type 4 saving throw "wants to kill" it (effect 91, no end, strength 255).
    /// </summary>
    // The message is a TString40 (fxengine.pas:152): 'wants to kill ' plus the name, cut at 40 characters.
    public void YellTaunt(RoundCreature yeller)
    {
        State.YellTarget = yeller;
        foreach (var candidate in services.Creatures.ToList())
        {
            if (candidate.Character.Status == CreatureStatus.Okay
                && candidate.Character.Abilities[(int)AbilityIndex.Intelligence].Current > 3
                && candidate.Character.Combat.Side != yeller.Character.Combat.Side
                && !IsHelpless(candidate)
                && !services.RollSavingThrow(candidate, 4, 0))
            {
                var text = CombatMessageText.WantsToKill + yeller.Character.Identity.Name;
                if (text.Length > 40)
                {
                    text = text[..40];
                }

                AddEffectWithMessage(candidate, WantsToKill, 0, 255, false, false, false, text);
            }
        }
    }

    private const byte Invisible = 25;
    private const byte WantsToKill = 91;

    /// <summary>
    /// fxengine.pas:AddEffectWithMessage: asks the creature's effects (condition 9) whether it takes the effect, then puts it
    /// on, replacing a copy that lasts. False when it is unaffected.
    /// </summary>
    // Unimplemented: the pause and ClearMessageWindow after the message; the messages of the callers that pass none are not yet wired.
    public bool AddEffectWithMessage(
        RoundCreature creature,
        byte effectId,
        ushort minutes,
        byte strength,
        bool onRemove,
        bool saveNegates,
        bool saved,
        string message = "")
    {
        State.CurrentEffectId = effectId;
        Trigger(EffectAdded, creature);
        if (State.CurrentEffectId == 0 || (saved && saveNegates))
        {
            Messages.CreatureMessage(creature, CombatMessageText.Unaffected, true);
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
    /// fxengine.pas:InflictNonWeaponDamage (1004-1064): damage from a spell or an effect, which the creature's effects may change
    /// (condition 6, and 20 when it did not save). A made save takes all of it (reduction 1) or half of it (reduction 2). A hit
    /// that takes hit points breaks a spell being cast; a creature that goes down has its hit point effects run and leaves the
    /// arena.
    /// </summary>
    // Unimplemented: CharHlp.RemoveSpell (the spell lists are not ported) and CbtMap.CreatureDowned's record of a body are services that
    // do nothing yet.
    public void InflictNonWeaponDamage(RoundCreature creature, byte damage, byte reduction, bool saved)
    {
        State.CurrentDamage = damage;
        Trigger(DamageTaken, creature);
        if (saved)
        {
            if (reduction == 1)
            {
                State.CurrentDamage = 0;
            }
            else if (reduction == 2)
            {
                State.CurrentDamage /= 2;
            }
        }
        else
        {
            Trigger(DamageNotSaved, creature);
        }

        if (State.CurrentDamage == 0 || !creature.Character.Enabled)
        {
            return;
        }

        Messages.NameAnimation(creature, false, DamageMessage(State.CurrentDamage, State.ElementMask));
        services.InflictDamage(creature, State.CurrentDamage);
        if (combat.InCombat)
        {
            creature.CanCast = false;
            if (creature.SpellCast > 0)
            {
                Messages.CreatureMessage(creature, CombatMessageText.LostSpell, true);
                services.RemoveSpell(creature, creature.SpellCast);
                CombatAi.EndActions(creature);
            }
        }

        if (!creature.Character.Enabled)
        {
            Messages.CreatureMessage(creature, DownMessage(creature), false);
            if (!combat.InCombat)
            {
                Messages.Pause();
            }
        }

        if (!creature.Character.Enabled && combat.InCombat)
        {
            RemoveEffectsAtZeroHitPoints(creature);
            Trigger(HitPointsZero, creature);
            if (!creature.Character.Enabled && (byte)creature.Character.Status != RemovedStatus)
            {
                services.CreatureDowned(creature);
            }
            else
            {
                Messages.Pause();
            }
        }
    }

    /// <summary>
    /// fxengine.pas:1017-1029: "takes N points of damage" (or "takes 1 point of damage "), then the element: fire, cold, electricity or
    /// acid by the mask without its magic bit, and "from magic" when the mask is only the magic bit.
    /// </summary>
    // SOURCE DEFECT: gdconsts.pas:733-747 give the element texts no leading space, so the line reads "damagefrom fire" (and "damage from fire"
    // only for one point, whose text ends in a space); the port keeps the texts as they are.
    public static string DamageMessage(byte damage, byte elementMask)
    {
        var message = damage != 1 ? CombatMessageText.TakesPrefix + damage + CombatMessageText.PointsDamage : CombatMessageText.OnePointDamage;
        message += (elementMask & 0xF7) switch
        {
            0x01 => CombatMessageText.FromFire,
            0x02 => CombatMessageText.FromCold,
            0x04 => CombatMessageText.FromElectricity,
            0x10 => CombatMessageText.FromAcid,
            _ => string.Empty,
        };
        if ((elementMask & 0x08) == elementMask)
        {
            message += CombatMessageText.FromMagic;
        }
        return message;
    }

    // fxengine.pas:1048-1062: "goes down", with ", and is dying" for a dying creature, or "is killed" for a dead, stoned or gone one, unless
    // it is immune to that (immunity flag 8).
    private static string DownMessage(RoundCreature creature)
    {
        var message = CombatMessageText.GoesDown;
        if ((creature.Character.Identity.ImmunityFlags & 0x08) == 0)
        {
            if (creature.Character.Status == CreatureStatus.Dying)
            {
                message += CombatMessageText.DyingSuffix;
            }
            if (creature.Character.Status is CreatureStatus.Dead or CreatureStatus.Stoned or CreatureStatus.Gone)
            {
                message = CombatMessageText.Killed;
            }
        }
        return message;
    }

    /// <summary>
    /// fxengine.pas:RestoreHitPoints (1086-1111): a creature that is up, animated, unconscious or dying gets hit points back, to
    /// its maximum; with <paramref name="showMessage"/> only when it is hurt. A dying creature becomes unconscious, and an
    /// unconscious one out of a fight gets up. True when it was healed.
    /// </summary>
    // The sum is a Byte in the source and wraps before the cap (hit points above 127 are not reachable in practice).
    public bool RestoreHitPoints(RoundCreature creature, byte hitPoints, bool showMessage)
    {
        var character = creature.Character;
        if (character.Status is not (CreatureStatus.Okay or CreatureStatus.Animated or CreatureStatus.Unconscious or CreatureStatus.Dying) ||
            (showMessage && character.HitPoints.Current >= character.HitPoints.Maximum))
        {
            return false;
        }

        var restored = unchecked((byte)(character.HitPoints.Current + hitPoints));
        var status = character.Status;
        var enabled = character.Enabled;
        if (!enabled)
        {
            if (status == CreatureStatus.Dying)
            {
                status = CreatureStatus.Unconscious;
            }

            if (status == CreatureStatus.Unconscious && !combat.InCombat)
            {
                status = CreatureStatus.Okay;
                enabled = true;
            }
        }

        creature.Character.Status = status;
        creature.Character.Enabled = enabled;
        creature.Character.HitPoints = character.HitPoints.With(_w => { _w.Current = restored > character.HitPoints.Maximum ? character.HitPoints.Maximum : restored; });
        return true;
    }

    /// <summary>fxengine.pas:RemoveEffectsHp0: one copy of each effect that ends at 0 hit points goes.</summary>
    public void RemoveEffectsAtZeroHitPoints(RoundCreature creature)
    {
        foreach (var id in HitPointEffectIds)
        {
            RemoveEffect(creature, id);
        }

        if (Find(creature, Berserk) is not null && creature.Character.Identity.Npc == AnimatedPlayer)
        {
            creature.Character.Combat.Side = 0;
        }
    }

    /// <summary>
    /// fxengine.pas:KillCreature: a creature that is not already stoned, dead or gone goes out of play with the status; it
    /// leaves the arena as CbtMap.CreatureDowned makes it.
    /// </summary>
    // Unimplemented: CreatureDowned's record of a party member's body (GDVars.downed, the corpse terrain).
    public void KillCreature(RoundCreature creature, CreatureStatus status, string message = CombatMessageText.Killed)
    {
        // The message is printed even for a creature already out of play (fxengine.pas:210).
        Messages.CreatureMessage(creature, message, false);
        if (creature.Character.Status is CreatureStatus.Stoned or CreatureStatus.Dead or CreatureStatus.Gone)
        {
            return;
        }

        creature.Character.Status = status;
        creature.Character.Enabled = false;
        creature.Character.HitPoints.Current = 0;
        RemoveEffectsAtZeroHitPoints(creature);
        // Condition 13 (HIT_POINTS_ZERO) fires no effect in DKK.
        Trigger(13, creature);
        if (!creature.Character.Enabled && (byte)creature.Character.Status != 10)
        {
            creature.IconSize = 0;
            creature.Initiative = 0;
            creature.Movement = 0;
            creature.Guarding = false;
        }
    }
}
