using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Effects;

/// <summary>
/// The shared <see cref="KrynnEffectEngine{TCreature}"/> with CoK's effect lists (<see cref="ChampionsEffectTables"/>) and the handlers
/// only CoK has, for one <see cref="CombatSession"/>.
/// </summary>
// Unimplemented: effect 74, EffRandomDispelMagic (effhndlr.pas:1632-1635), and the rest of condition 14 are run by
// CombatAiSpecialEffectService, with the monster's choice of target.
public sealed class ChampionsEffectEngine : KrynnEffectEngine<CombatantState>
{
    private readonly CombatSession session;

    internal ChampionsEffectEngine(CombatSession session, IRandom random, EffectState<CombatantState> state)
        : base(
            new ChampionsEffectHost(session, random, state),
            ChampionsEffectTables.Tables,
            ChampionsEffectTables.HandlerTexts,
            random,
            state)
    {
        this.session = session;
        Random = random;
        Messages = new SessionCombatMessages(session);
        ChampionsRollEffects.Register(this);
        ChampionsDamageEffects.Register(this);
        ChampionsStatusEffects.Register(this);
        ChampionsArenaEffects.Register(this);
    }

    public CombatSession Session => session;

    /// <summary>The dice of this engine, for the services of the game that roll their own.</summary>
    internal IRandom Random { get; }

    /// <summary>The weapon the last creature that turned to stone took from its attacker.</summary>
    internal ItemId? DisarmedItem { get; set; }

    public override bool InCombat => true;

    /// <summary>GDVars.gAttackRoll.</summary>
    public override int CurrentAttackRoll
    {
        get => session.EffectAttackRoll;
        set => session.EffectAttackRoll = value;
    }

    public override int RoundNumber => Math.Max(0, session.Round - 1);

    /// <summary>EffHalfPierceBash (effhndlr.pas:1899-1905): a weapon with bit $01 or $80 of its item type's flags.</summary>
    public override bool IsHalvedByWeaponClass(DamagingWeaponInfo weapon) => (weapon.WeaponClass & 0x81) != 0;

    protected override byte PoisonResistance => (byte)EffectKind.PoisonResistance;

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
