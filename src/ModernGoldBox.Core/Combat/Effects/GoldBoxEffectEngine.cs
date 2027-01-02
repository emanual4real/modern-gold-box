using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Combat.Effects;

public delegate void GoldBoxEffectHandler<TCreature>(GoldBoxEffectEngine<TCreature> engine, EffectCall<TCreature> call)
    where TCreature : CombatCreature, IGoldBoxEffectSubject;

/// <summary>
/// The effect engine with the handlers that behave the same in CoK and DKK (effhndlr.pas of both games). A game derives from it, gives
/// it the condition lists and the texts, and registers the handlers only it has; registering an id again replaces the shared handler.
/// </summary>
/// <remarks>
/// Both sources were compared statement by statement (docs/dev/krynn/dkk/compare/effhndlr.md). DKK's handlers also ask whether a fight is
/// on; CoK's do not, because its conditions fire them only in one. Not shared, because the games differ: Disruption (EH-4).
/// </remarks>
public abstract class GoldBoxEffectEngine<TCreature> : EffectEngine<TCreature>
    where TCreature : CombatCreature, IGoldBoxEffectSubject
{
    protected GoldBoxEffectEngine(
        IGoldBoxEffectHost<TCreature> host,
        EffectTables tables,
        EffectHandlerTexts texts,
        IRandom random,
        EffectState<TCreature>? state = null)
        : base(host, tables, random, state)
    {
        ArgumentNullException.ThrowIfNull(texts);
        Host = host;
        Texts = texts;
        RollEffects.Register(this);
        ResistanceEffects.Register(this);
        DamageEffects.Register(this);
        StatusEffects.Register(this);
        SpellEffects.Register(this);
    }

    public new IGoldBoxEffectHost<TCreature> Host { get; }

    public EffectHandlerTexts Texts { get; }

    /// <summary>The attack roll the effects change (CoK gAttackRoll, DKK currentAttackRoll).</summary>
    public abstract int CurrentAttackRoll { get; set; }

    /// <summary>GDVars.roundNumber: 0 before the first round.</summary>
    public abstract int RoundNumber { get; }

    /// <summary>Whether effect 93 halves the damage of the weapon: the games mark the kind of weapon in different bytes.</summary>
    public abstract bool IsHalvedByWeaponClass(DamagingWeaponInfo weapon);

    public void Register(byte effectId, GoldBoxEffectHandler<TCreature> handler) =>
        base.Register(effectId, (_, call) => handler(this, call));

    /// <summary>combat^.target of the creature.</summary>
    public static TCreature? TargetOf(TCreature creature) => creature.Target as TCreature;

    /// <summary>Adds to the saving throw being rolled, a Byte that wraps.</summary>
    public void ChangeSaveRoll(int change) => State.CurrentSaveRoll = unchecked((byte)(State.CurrentSaveRoll + change));

    /// <summary>Changes the shown armor class: a positive change makes it worse.</summary>
    public static void ChangeArmorClass(TCreature creature, int front, int rear)
    {
        creature.FrontArmorClass += front;
        creature.RearArmorClass += rear;
    }

    /// <summary>While a spell is being cast, one below the level does nothing (the globes of invulnerability).</summary>
    // SOURCE DEFECT (C# requirement): effhndlr.pas (CoK 1402-1406, DKK 1181, 1200) indexes the spell table by the current spell, which
    // can be past its end; the Pascal reads whatever follows the table. A spell with no row cancels nothing here.
    public void CancelSpellBelow(int level)
    {
        if (State.CurrentSpellIndex > 0 && Host.Spell(State.CurrentSpellIndex) is { } spell && spell.Level < level)
        {
            NullifyAttack(0);
        }
    }

    /// <summary>
    /// EffHndlr.ParalyzeTarget (CoK 691-698, DKK 633-642): in combat, the creature's target is held for the minutes unless it saves.
    /// </summary>
    public void ParalyzeTarget(TCreature creature, ushort minutes)
    {
        if (InCombat && TargetOf(creature) is { } target && !Host.RollSavingThrow(target, 0, 0))
        {
            Messages.NameAnimation(target, true, Texts.Paralyzed);
            AddEffect(target, (byte)EffectKind.Held, minutes, 12, false);
        }
    }

    /// <summary>
    /// EffHndlr.PoisonTarget (CoK 1412-1428, DKK 1209-1225): in combat, the creature's target saves (type 0) or dies of the poison. A
    /// target with effect 116 saves with its strength added (a negative modifier becomes 0 instead).
    /// </summary>
    // DECIDED (user, 2026-12-24, EH-5): DKK's rule in both games: immunity flag $08 stops it. CoK's source does not ask, and no CoK
    // monster has the flag.
    public void PoisonTarget(TCreature creature, sbyte saveModifier)
    {
        if (!InCombat || TargetOf(creature) is not { } target)
        {
            return;
        }

        if (Find(target, PoisonResistance) is { } bonus)
        {
            saveModifier = saveModifier < 0 ? (sbyte)0 : unchecked((sbyte)(saveModifier + bonus.Strength));
        }

        if (!Host.RollSavingThrow(target, 0, unchecked((byte)saveModifier)) && (target.ImmunityFlags & 0x08) == 0)
        {
            Messages.CreatureMessage(target, Texts.Poisoned, false);
            Messages.Pause();
            AddEffect(target, (byte)EffectKind.Poisoned, 0, 255, false);
            KillCreature(target, CreatureStatus.Dead);
        }
    }

    /// <summary>The effect that helps against poison: 116 in DKK; CoK's own has a number of its own.</summary>
    protected virtual byte PoisonResistance => (byte)EffectKind.Effect116;
}
