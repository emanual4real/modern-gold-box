using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using Krynn.Core.SavingThrows;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Effects;

/// <summary>
/// The shared <see cref="KrynnEffectEngine{TCreature}"/> with CoK's effect lists (<see cref="ChampionsEffectTables"/>) and the handlers
/// only CoK has, for one fight.
/// </summary>
// Unimplemented: effect 74, EffRandomDispelMagic (effhndlr.pas:1632-1635), and the rest of condition 14 are run by
// CombatAiSpecialEffectService, with the monster's choice of target.
public sealed class ChampionsEffectEngine : KrynnEffectEngine<CombatantState>
{
    private readonly IChampionsFight fight;

    internal ChampionsEffectEngine(CombatSession session, IRandom random, EffectState<CombatantState> state)
        : this(session, new ChampionsEffectHost(session, random, state), new SessionCombatMessages(session), random, state)
    {
    }

    internal ChampionsEffectEngine(
        IChampionsFight fight,
        IKrynnEffectHost<CombatantState> host,
        ICombatMessages<CombatantState> messages,
        IRandom random,
        EffectState<CombatantState> state)
        : base(
            host,
            ChampionsEffectTables.Tables,
            ChampionsEffectTables.HandlerTexts,
            random,
            state)
    {
        this.fight = fight;
        Random = random;
        Messages = messages;
        ChampionsRollEffects.Register(this);
        ChampionsDamageEffects.Register(this);
        ChampionsStatusEffects.Register(this);
        ChampionsArenaEffects.Register(this);
        // effhndlr.pas:1590-1594: the icon flight after the shared handler's 'reflects the spell'.
        // PORT DEFECT: the flight ends at spellTargets[1]. The port reflects one target at a time, so it always ends at the caster;
        // the source ends it at another creature when the reflecting one was not the first target of an area spell.
        RegisterAfterShared(EffectKind.ReflectSpell, call =>
        {
            if (State.Redirect is { } caster)
            {
                fight.ShowReflection(call.Creature, caster);
            }
        });
    }

    /// <summary>
    /// Sets the globals the condition handlers read while a spell is resolved (curChar, currentSpell, elementMask, usingItem and
    /// multiTarget); disposing puts back what was there.
    /// </summary>
    internal IDisposable Casting(
        CombatantState caster, SpellDefinition spell, byte elementMask, bool usedItem = false, bool areaSpell = false)
    {
        var scope = new SpellScope(State);
        State.CurrentCreature = caster;
        State.CurrentSpellIndex = (byte)spell.Id.Kind;
        State.ElementMask = elementMask;
        State.UsingItem = usedItem;
        State.AreaSpellActive = (byte)(areaSpell ? 1 : 0);
        return scope;
    }

    /// <summary>
    /// fxengine.pas:589-616 RollSavingThrow, with the condition 12 effects. <paramref name="opposing"/> is curChar, whose
    /// alignment protection from evil and good read; with no <paramref name="elementMask"/> the current one stands.
    /// </summary>
    internal SavingThrowResult RollSave(
        CombatantState target, int saveType, int modifier, CombatantState? opposing, byte? elementMask = null)
    {
        var previous = (State.CurrentCreature, State.ElementMask);
        State.CurrentCreature = opposing;
        State.ElementMask = elementMask ?? State.ElementMask;
        var result = EffectSavingThrows.Resolve(
            this, target, target.Character, (byte)saveType, unchecked((byte)modifier), fight.RobeMoon);
        (State.CurrentCreature, State.ElementMask) = previous;
        return result;
    }

    private sealed class SpellScope(EffectState<CombatantState> state) : IDisposable
    {
        private readonly (CombatantState?, byte, byte, bool, byte) previous = (
            state.CurrentCreature, state.CurrentSpellIndex, state.ElementMask, state.UsingItem, state.AreaSpellActive);

        public void Dispose() =>
            (state.CurrentCreature, state.CurrentSpellIndex, state.ElementMask, state.UsingItem, state.AreaSpellActive) = previous;
    }

    /// <summary>The fight the handlers work in.</summary>
    internal IChampionsFight Fight => fight;

    /// <summary>The dice of this engine, for the services of the game that roll their own.</summary>
    internal IRandom Random { get; }

    /// <summary>The weapon the last creature that turned to stone took from its attacker.</summary>
    internal ItemId? DisarmedItem { get; set; }

    public override bool InCombat => true;

    /// <summary>GDVars.gAttackRoll.</summary>
    public override int CurrentAttackRoll
    {
        get => fight.EffectAttackRoll;
        set => fight.EffectAttackRoll = value;
    }

    public override int RoundNumber => Math.Max(0, fight.Round - 1);

    /// <summary>EffHalfPierceBash (effhndlr.pas:1899-1905): a weapon with bit $01 or $80 of its item type's flags.</summary>
    public override bool IsHalvedByWeaponClass(DamagingWeaponInfo weapon) => (weapon.WeaponClass & 0x81) != 0;

    protected override byte PoisonResistance => (byte)EffectKind.PoisonResistance;

    /// <summary>The creature's morale after its condition 17 effects (combatai.pas:681, 687); a Byte.</summary>
    public byte AdjustMorale(CombatantState creature, byte morale)
    {
        State.MoraleValue = morale;
        Trigger(EffectCondition.MoraleCheck, creature);
        return State.MoraleValue;
    }

    /// <summary>The creature's attack rate after its condition 18 effects.</summary>
    public byte AdjustAttackRate(CombatantState creature, byte rate)
    {
        State.AdjustedAttackRate = rate;
        Trigger(EffectCondition.MoveAttackRate, creature);
        return State.AdjustedAttackRate;
    }

    /// <summary>cbtacts.pas:654-674 CanTarget: whether an effect of the target keeps the attacker from choosing it.</summary>
    // The source leaves gAttackRoll changed; the next attack rolls it afresh, so the port puts it back.
    // PORT DEFECT: Invisible reads GDVars.curChar, the creature whose turn it is; the port asks for the attacker given. They are the
    // same except in the free attacks of other creatures.
    public bool RefusesTarget(CombatantState attacker, CombatantState target)
    {
        var (creature, roll) = (State.CurrentCreature, CurrentAttackRoll);
        State.CurrentCreature = attacker;
        State.TargetRefused = false;
        Trigger(EffectCondition.TargetVeto, target);
        State.CurrentCreature = creature;
        CurrentAttackRoll = roll;
        return State.TargetRefused;
    }

    public override void RecalcAbility(CombatantState creature, int ability) =>
        new AbilityRecalculationService().Recalculate(creature.Character, (Ability)ability);

    internal void Register(EffectKind effect, Action<ChampionsEffectEngine, EffectCall<CombatantState>> handler) =>
        Register((byte)effect, (KrynnEffectHandler<CombatantState>)((_, call) => handler(this, call)));

    /// <summary>Runs <paramref name="then"/> after the shared handler of an effect.</summary>
    internal void RegisterAfterShared(EffectKind effect, Action<EffectCall<CombatantState>> then)
    {
        var shared = HandlerOf((byte)effect);
        Register((byte)effect, (KrynnEffectHandler<CombatantState>)((engine, call) =>
        {
            shared?.Invoke(engine, call);
            then(call);
        }));
    }

    internal static bool Has(CombatantState creature, EffectKind effect) => Find(creature, (byte)effect) is not null;

    internal static void Add(CombatantState creature, EffectKind effect, ushort minutes, byte strength, bool onRemove = false) =>
        AddEffect(creature, (byte)effect, minutes, strength, onRemove);

    internal void Remove(CombatantState creature, EffectKind effect) => RemoveEffect(creature, (byte)effect);
}

/// <summary>The messages of the rules as the events a <see cref="CombatSession"/> records for the screen.</summary>
internal sealed class SessionCombatMessages(CombatSession session) : ICombatMessages<CombatantState>
{
    public void CreatureMessage(CombatantState creature, string text, bool pause) =>
        session.RecordEvent(new CombatCreatureMessageEvent(IdOf(creature), text, pause));

    public void NameAnimation(CombatantState creature, bool effect, string text) =>
        session.RecordEvent(new CombatEffectMessageEvent(IdOf(creature), text));

    public void SpellLine(string text) => session.RecordEvent(new CombatBottomLineEvent(text));

    public void Pause() => session.RecordEvent(new CombatPauseEvent());

    public void ClearWindow() => session.RecordEvent(new CombatMessageWindowClearedEvent());

    public void DamageTaken(CombatantState creature, byte damage, byte elementMask, string text) =>
        session.RecordEvent(new CombatNonWeaponDamageEvent(IdOf(creature), damage, elementMask));

    public void GoesDown(CombatantState creature, string text) =>
        session.RecordEvent(new CombatNonWeaponGoesDownEvent(IdOf(creature), creature.Character.Status));

    public void SpellLost(CombatantState creature, string text) =>
        session.RecordEvent(new CombatSpellLostEvent(IdOf(creature)));

    private static CharacterId IdOf(CombatantState creature) => creature.Character.Identity.Id;
}
