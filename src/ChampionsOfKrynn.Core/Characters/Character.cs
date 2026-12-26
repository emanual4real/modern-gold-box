using ModernGoldBox.Core;
using ChampionsOfKrynn.Core.Camp;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class Character : Krynn.Core.SavingThrows.ISavingThrower, Krynn.Core.Combat.ILeadershipSubject, ModernGoldBox.Core.Combat.ICombatCharacter, ModernGoldBox.Core.Combat.IHealable
{
    /// <summary>
    /// Haste aged this character a year since the last fight (DKK GDVars.agePassFlag, effhndlr.pas:1057): the next fight ends with the
    /// aging deaths. Not saved, as the source clears its flag on load (gameinit.pas:212, 322).
    /// </summary>
    public bool AgedSinceFight { get; set; }

    // ICombatCharacter: what shared combat rules read.
    string ModernGoldBox.Core.Combat.ICombatCharacter.Name => Identity.Name;
    int ModernGoldBox.Core.Combat.ICombatCharacter.CurrentHitPoints => CurrentHitPoints;
    int ModernGoldBox.Core.Combat.ICombatCharacter.MaximumHitPoints => MaximumHitPoints;
    byte ModernGoldBox.Core.Combat.IHealable.HitPoints { get => CurrentHitPoints; set => CurrentHitPoints = value; }
    byte ModernGoldBox.Core.Combat.ICombatCharacter.Dexterity => Abilities[Ability.Dexterity].Current;
    byte ModernGoldBox.Core.Combat.ICombatCharacter.SecondaryAttackRate => Runtime.SecondaryAttacks;
    byte ModernGoldBox.Core.Combat.ICombatCharacter.AttackLevel => Runtime.AttackLevel;
    byte ModernGoldBox.Core.Combat.ICombatCharacter.IconDimensions => Appearance.IconDimensions;

    private static readonly byte[] HitPointZeroEffectIds =
    [
        3, 11, 21, 23, 27, 30, 31, 51,
        52, 53, 91, 106, 107, 111, 118, 119,
    ];
    // DECIDED (user, 2026-12-24, PC-8): DKK's list (DKK gdconsts.pas:1553 clearEffects, in its order) and then CoK's two extras, its
    // effects 40 (the caster's stinking cloud) and 51 (Snake Charmed); CoK's own list (postcbt.pas) lacks Entangled, Highlighted,
    // Stinking Cough, Dancing, Berserk, 40, 107, Blinded by Smoke, Fear and Evil Stench Penalty.
    private static readonly EffectId[] PostCombatEffectIds =
    [
        new(EffectKind.Snakes), new(EffectKind.Entangled), new(EffectKind.Charm), new(EffectKind.Highlighted),
        EffectId.FromChampions(21), EffectId.FromChampions(23), EffectId.FromChampions(27), new(EffectKind.StinkingCough),
        EffectId.FromChampions(35), new(EffectKind.Effect40), EffectId.FromChampions(52), EffectId.FromChampions(53),
        new(EffectKind.Dancing), EffectId.FromChampions(31), new(EffectKind.Berserk), new(EffectKind.Effect107),
        new(EffectKind.BlindedBySmoke), new(EffectKind.Fear), new(EffectKind.EvilStenchPenalty),
        EffectId.FromChampions(40), EffectId.FromChampions(51),
    ];

    private readonly List<Item> inventory = [];
    private readonly List<ActiveEffect> effects = [];

    public Character(CharacterIdentity identity, AbilityScores abilities, SpellbookState spells)
    {
        Identity = identity;
        Abilities = abilities;
        Spells = spells;
    }

    public CharacterIdentity Identity { get; }
    public AbilityScores Abilities { get; }
    public SpellbookState Spells { get; }
    public Money Money { get; set; } = Money.Empty;
    public CharacterProgression Progression { get; set; } = new();
    public CharacterAppearance Appearance { get; set; } = new();
    public SpellSlotState SpellSlots { get; set; } = new();
    public SavingThrowState SavingThrows { get; } = new();

    int Krynn.Core.Magic.ICasterLevelSubject.ClassLevel(int classId) => Progression.ClassLevels[classId];

    byte Krynn.Core.Magic.ICasterLevelSubject.RobeOrder => Identity.RobeOrder;

    // ILeadershipSubject: what a knight's leadership reads (DKK cbtacts.pas:2179-2246).
    bool Krynn.Core.Combat.ILeadershipSubject.IsOkay => Status == CreatureStatus.Okay;
    bool Krynn.Core.Combat.ILeadershipSubject.IsNpc => Identity.Npc > 0x7F;
    byte Krynn.Core.Combat.ILeadershipSubject.KnightOrder => (byte)Identity.KnightOrder;
    byte Krynn.Core.Combat.ILeadershipSubject.Charisma => Abilities[Ability.Charisma].Current;
    byte Krynn.Core.Combat.ILeadershipSubject.Intelligence => Abilities[Ability.Intelligence].Current;
    bool Krynn.Core.Combat.ILeadershipSubject.QuickFight
    {
        get => Runtime.QuickFight != 0;
        set => Runtime.QuickFight = value ? (byte)1 : (byte)0;
    }

    sbyte Krynn.Core.SavingThrows.ISavingThrower.SaveBonus => SavingThrows.Bonus;

    byte Krynn.Core.SavingThrows.ISavingThrower.RobeOrder => Identity.RobeOrder;

    bool Krynn.Core.SavingThrows.ISavingThrower.HasMageLevels => Progression.ClassLevels[5] > 0;

    byte Krynn.Core.SavingThrows.ISavingThrower.SaveValue(int saveType) => SavingThrows.Get(saveType);
    public CharacterRuntimeState Runtime { get; } = new();
    public CreatureStatus Status { get; set; }
    public bool InPlay { get; set; } = true;
    public Func<Character, EffectId, ActiveEffect?, bool, bool>? EffectHandlerOverride { get; set; }

    /// <summary>
    /// Where TriggerEffect looks for an aura carrier (fxengine.pas:322-338):
    /// set by <see cref="Party"/> outside combat and by the combat session
    /// while it runs. Null means no other creature is searched.
    /// </summary>
    public IEffectAuraScope? AuraScope { get; set; }

    /// <summary>
    /// Runs the handler of an effect that is being taken away while the character still has it (fxengine.pas:285-286). A combat
    /// session sets it to its effect engine; without one <see cref="Camp.CampEffects"/> runs the engine over the character alone.
    /// </summary>
    /// <returns>The node to take out, which a handler may have replaced with a changed copy.</returns>
    internal Func<ActiveEffect, ActiveEffect>? CombatRemovalHandler { get; set; }
    public byte CurrentHitPoints { get; set; }
    public byte MaximumHitPoints { get; set; }
    public IReadOnlyList<Item> Inventory => inventory;
    public IReadOnlyList<ActiveEffect> Effects => effects;

    public void AddItem(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (inventory.Any(existing => existing.Id == item.Id))
        {
            throw new InvalidOperationException($"Item {item.Id.Value} is already in the inventory.");
        }

        inventory.Add(item);
    }

    public void InsertItemAfter(ItemId existingId, Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var existingIndex = inventory.FindIndex(
            candidate => candidate.Id == existingId);
        if (existingIndex < 0)
        {
            throw new ArgumentException(
                $"Item {existingId.Value} is not in the inventory.",
                nameof(existingId));
        }

        if (inventory.Any(existing => existing.Id == item.Id))
        {
            throw new InvalidOperationException(
                $"Item {item.Id.Value} is already in the inventory.");
        }

        inventory.Insert(existingIndex + 1, item);
    }

    public bool RemoveItem(ItemId id)
    {
        var item = inventory.SingleOrDefault(item => item.Id == id);
        if (item is null)
        {
            return false;
        }

        return inventory.Remove(item);
    }

    private int effectBusyCount;

    public IDisposable LockEffects()
    {
        effectBusyCount++;
        return new EffectLockScope(this);
    }

    public bool AddEffectIfNoLock(ActiveEffect effect, bool effectLocked = false)
    {
        ArgumentNullException.ThrowIfNull(effect);
        if (effectLocked || effectBusyCount > 0)
        {
            return false;
        }

        AddEffect(effect);
        return true;
    }

    internal void UnlockEffects()
    {
        effectBusyCount = Math.Max(0, effectBusyCount - 1);
    }

    private sealed class EffectLockScope(Character owner) : IDisposable
    {
        private bool disposed;

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            owner.UnlockEffects();
        }
    }

    public void AddEffect(ActiveEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        // Each added effect represents a distinct source list node.
        if (effects.Any(existing => ReferenceEquals(existing, effect)))
            effect = effect with { };
        effects.Add(effect);
    }

    public bool AddEffectWithLifecycle(ActiveEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        AddEffect(effect);
        return CallEffectHandler(effect.Id, effect, false);
    }

    /// <summary>The dice the handlers of effects removed by an action roll (FxEngine.RollDice); null leaves their die unrolled.</summary>
    public IRandom? EffectDice { get; set; }

    /// <summary>GDVars.effectLock: see <see cref="LockEffects"/>.</summary>
    internal bool EffectsLocked => effectBusyCount > 0;

    /// <summary>Puts a new list in the place of the effects; it holds each node once.</summary>
    internal void ReplaceEffects(IReadOnlyList<ActiveEffect> replacement)
    {
        effects.Clear();
        effects.AddRange(replacement);
    }

    private int IndexOfNode(ActiveEffect node) =>
        effects.FindIndex(effect => ReferenceEquals(effect, node));

    public void ReplaceEffectNode(
        ActiveEffect original,
        ActiveEffect replacement)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(replacement);
        var index = effects.FindIndex(effect => ReferenceEquals(effect, original));
        if (index < 0)
        {
            throw new InvalidOperationException(
                "The effect node is not owned by this character.");
        }

        effects[index] = replacement;
    }

    internal bool TryConsumeEffectStrength(EffectId id, byte amount)
    {
        var index = effects.FindIndex(effect => effect.Id == id);
        if (index < 0)
        {
            return false;
        }

        var effect = effects[index];
        if (effect.Strength > amount)
        {
            effects[index] = effect with
            {
                Strength = unchecked((byte)(effect.Strength - amount)),
            };
            return true;
        }

        effects.RemoveAt(index);
        return true;
    }

    internal bool TryDecrementEffectStrength(EffectId id)
    {
        var index = effects.FindIndex(effect => effect.Id == id);
        if (index < 0)
        {
            return false;
        }

        var effect = effects[index];
        if (effect.Strength == 0)
        {
            effects.RemoveAt(index);
            return true;
        }

        var remaining = checked((byte)(effect.Strength - 1));
        if (remaining == 0)
        {
            effects.RemoveAt(index);
        }
        else
        {
            effects[index] = effect with { Strength = remaining };
        }

        return true;
    }

    internal bool TryMarkEffectStrengthBit(EffectId id, byte bit)
    {
        var index = effects.FindIndex(effect => effect.Id == id);
        if (index < 0)
        {
            return false;
        }

        var effect = effects[index];
        if ((effect.Strength & bit) != 0)
        {
            return false;
        }

        effects[index] = effect with { Strength = (byte)(effect.Strength | bit) };
        return true;
    }

    public bool ClearEffectStrengthBit(EffectId id, byte bit)
    {
        var index = effects.FindIndex(effect => effect.Id == id);
        if (index < 0)
        {
            return false;
        }

        var effect = effects[index];
        if ((effect.Strength & bit) == 0)
        {
            return false;
        }

        effects[index] = effect with
        {
            Strength = (byte)(effect.Strength & (byte)~bit),
        };
        return true;
    }

    /// <summary>
    /// The per-creature walk of gametime.pas:85-159 TimeOutEffects for one
    /// step: from the head to the tail found at the start, a permanent
    /// effect (duration 0) is skipped, a longer one loses the step, and one
    /// that runs out is passed to <paramref name="onExpire"/> while it is
    /// still on the list (RemoveEffect calls the handler before unlinking,
    /// fxengine.pas:285-294) and is then removed. Effects added by a
    /// handler are past the tail and are not aged in this step.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: when the second effect runs out, the walk resumes at
    /// the head (lines 140-141), which loses the step again.
    /// </remarks>
    /// <param name="hasTimedEffects">
    /// The source's effFlags entry: whether a timed effect remains.
    /// </param>
    internal IReadOnlyList<AgedEffect> TimeOutEffects(
        int minutes,
        Func<ActiveEffect, AgedEffect, AgedEffect> onExpire,
        out bool hasTimedEffects)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        ArgumentNullException.ThrowIfNull(onExpire);
        var original = effects.ToArray();
        var expired = new List<AgedEffect>();
        hasTimedEffects = false;
        var cursor = 0;
        while (cursor < original.Length)
        {
            var effect = original[cursor];
            var index = effects.FindIndex(candidate => ReferenceEquals(candidate, effect));
            if (index < 0)
            {
                cursor++;
                continue;
            }

            var wasTail = cursor == original.Length - 1;
            ActiveEffect? next;
            if (effect.Duration == 0)
            {
                next = index + 1 < effects.Count ? effects[index + 1] : null;
                cursor++;
            }
            else if (effect.Duration > minutes)
            {
                var updated = effect with { Duration = checked((ushort)(effect.Duration - minutes)) };
                effects[index] = updated;
                original[cursor] = updated;
                hasTimedEffects = true;
                next = index + 1 < effects.Count ? effects[index + 1] : null;
                cursor++;
            }
            else
            {
                var previous = effects[index == 0 ? 0 : index - 1];
                var savedNext = index + 1 < effects.Count ? effects[index + 1] : null;
                var aged = new AgedEffect(Identity.Id, effect.Id, effect.Strength, effect.OnRemove);
                AgedEffect result;
                if (effect.OnRemove != 0 && CombatRemovalHandler is { } runHandler)
                {
                    effect = runHandler(effect);
                    result = aged with { HandlerApplied = true };
                }
                else
                {
                    result = onExpire(effect, aged);
                }

                index = IndexOfNode(effect);
                // SOURCE DEFECT (C# requirement): a handler may take away its own node (effhndlr.pas:872), which RemoveEffect then
                // unlinks and frees again. It is simply gone here.
                if (index >= 0)
                    effects.RemoveAt(index);
                RecalculateAfterRemoval(effect.Id);
                expired.Add(result);
                // TimeOutEffects revisits the head when the second node expires.
                var restart = effects.Count > 0 && ReferenceEquals(previous, effects[0]);
                cursor = restart ? 0 : cursor + 1;
                next = restart ? effects[0] : savedNext;
            }

            if (wasTail)
            {
                var nextIndex = effects.FindIndex(candidate => ReferenceEquals(candidate, next));
                if (nextIndex >= 0 && effects.Skip(nextIndex).Any(candidate => candidate.Duration > 0))
                    hasTimedEffects = true;
                break;
            }
        }

        return expired;
    }

    public bool RemoveEffect(EffectId id)
    {
        return RemoveEffectWithResult(id, null).Removed;
    }

    public bool RemoveEffect(EffectId id, ActiveEffect? node)
    {
        return RemoveEffectWithResult(id, node).Removed;
    }

    /// <summary>
    /// fxengine.pas:1046-1048, AddEffectWithMessage's step before it adds
    /// the effect: HasEffect finds the first node with the id
    /// (charhlp.pas:1293-1306), and that node is removed only when its
    /// duration is positive. A timed copy behind a duration-0 copy stays.
    /// </summary>
    /// <returns>True when a copy was removed.</returns>
    public bool RemoveFirstCopyIfTimed(EffectId id)
    {
        var first = effects.FirstOrDefault(effect => effect.Id == id);
        return first is { Duration: > 0 } && RemoveEffect(id, first);
    }

    public EffectRemovalResult RemoveEffectWithResult(
        EffectId id,
        ActiveEffect? node)
    {
        // A node the caller copied stands for the first equal one.
        var selected = node is null
            ? effects.FirstOrDefault(effect => effect.Id == id)
            : node.Id != id ? null
            : IndexOfNode(node) >= 0 ? node
            : effects.FirstOrDefault(effect => effect == node);
        if (selected is null)
        {
            return new(false, null, false, false, []);
        }

        var handlerApplied = false;
        var current = selected;
        IReadOnlyList<CreatureMessage> messages = [];
        var incomplete = false;
        var inCombat = CombatRemovalHandler is not null && EffectHandlerOverride is null;
        if (selected.OnRemove != 0 && inCombat)
        {
            current = CombatRemovalHandler!(selected);
            handlerApplied = true;
        }
        else if (selected.OnRemove != 0 && EffectHandlerOverride is { } overrideHandler)
        {
            handlerApplied = overrideHandler(this, id, selected, true);
        }
        else if (selected.OnRemove != 0)
        {
            (current, messages, handlerApplied, incomplete) = CampEffects.Remove(this, selected, EffectDice);
        }

        if (IndexOfNode(current) is >= 0 and var index)
        {
            effects.RemoveAt(index);
        }

        RecalculateAfterRemoval(id);

        return new(
            true,
            selected,
            handlerApplied,
            incomplete || (selected.OnRemove != 0 && !handlerApplied),
            messages);
    }

    /// <summary>
    /// fxengine.pas:297-300, the end of RemoveEffect once the node is
    /// unlinked: effect 14 recalculates Charisma, effects 12 and 38
    /// Strength.
    /// </summary>
    private void RecalculateAfterRemoval(EffectId id)
    {
        if (id == KnownEffectIds.Friends)
        {
            new AbilityRecalculationService()
                .Recalculate(this, Ability.Charisma);
        }
        else if (id == KnownEffectIds.StrengthBonus ||
                 id == KnownEffectIds.StrengthBonusTwelve)
        {
            new AbilityRecalculationService()
                .Recalculate(this, Ability.Strength);
        }
    }

    public bool CallEffectHandler(
        EffectId id,
        ActiveEffect? node,
        bool removed)
    {
        if (EffectHandlerOverride is { } overrideHandler)
        {
            return overrideHandler(this, id, node, removed);
        }

        if (node is null)
        {
            return false;
        }

        if (removed)
        {
            CampEffects.Remove(this, node, EffectDice);
        }
        else
        {
            EffectAddition.Apply(this, id, node);
        }

        return true;
    }

    public bool RemoveEffectNode(ActiveEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        return effects.Remove(effect);
    }

    public IReadOnlyList<EffectId> RemoveHitPointZeroEffects() =>
        RemoveHitPointZeroEffects(null);

    internal IReadOnlyList<EffectId> RemoveHitPointZeroEffects(Action<ActiveEffect>? onRemoving)
    {
        var removed = RemoveEffects(HitPointZeroEffectIds.Select(EffectId.FromChampions), applySideCallbacks: true, onRemoving);
        if (HasEffect(KnownEffectIds.Berserk) && Identity.Npc == 0xB3)
            Runtime.Hostile = 0;
        return removed;
    }

    public IReadOnlyList<EffectId> RemovePostCombatEffects() =>
        RemovePostCombatEffects(null);

    public IReadOnlyList<EffectId> RemovePostCombatEffects(
        Action<ActiveEffect>? onRemoving)
    {
        return RemoveEffects(
            PostCombatEffectIds,
            applySideCallbacks: true,
            onRemoving);
    }

    private IReadOnlyList<EffectId> RemoveEffects(
        IEnumerable<EffectId> effectIds,
        bool applySideCallbacks = false,
        Action<ActiveEffect>? onRemoving = null)
    {
        var removed = new List<EffectId>();
        foreach (var effectId in effectIds)
        {
            var effect = effects.FirstOrDefault(candidate => candidate.Id == effectId);
            if (effect is not null)
            {
                if (effect.OnRemove != 0 && CombatRemovalHandler is null)
                {
                    onRemoving?.Invoke(effect);
                }
                RemoveEffectWithResult(effectId, effect);
                removed.Add(effectId);
            }
        }

        return removed;
    }

    public bool HasEffect(EffectId id) =>
        effects.Any(effect => effect.Id == id);

    /// <summary>
    /// The effects TriggerEffect also applies as an aura from a nearby
    /// carrier (fxengine.pas:322): Silence 15' (21), Protection from Evil
    /// 10' (45), Protection from Good 10' (46) and Prayer (49).
    /// </summary>
    public static bool IsAuraEffect(EffectId id) =>
        id.ChampionsNumber is 21 or 45 or 46 or 49;

    /// <summary>
    /// fxengine.pas:309-342 TriggerEffect: the node whose handler runs for
    /// <paramref name="id"/> on this creature. The creature's own first node
    /// (CharHlp.HasEffect), otherwise for an aura effect the carrier's first
    /// node from <see cref="AuraScope"/>; null when the handler does not run.
    /// </summary>
    public ActiveEffect? FindTriggerNode(EffectId id) =>
        effects.FirstOrDefault(effect => effect.Id == id) ??
        (IsAuraEffect(id)
            ? AuraScope?.FindAuraCarrierNode(this, id)
            : null);

    public bool IsHelpless() =>
        effects.Any(effect => ModernGoldBox.Core.Combat.HelplessRules.IsHelplessEffect(effect.Id.Kind));
}
