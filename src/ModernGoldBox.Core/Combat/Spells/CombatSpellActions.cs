using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Combat.Spells;

/// <summary>
/// cbtacts.pas (DKK line numbers): casting a spell in combat. SelectSpellTarget (995), SelectCombatTargets (1053), CastSpellCombat
/// (1187), CheckAttackAlly (1382) and AimAreaSpell (2063). A game derives from it to answer what they ask of its spell table and
/// characters.
/// </summary>
// Unimplemented: the messages "Already been targeted" and "Cannot target yourself" when a manual pick is refused (DKK cbtacts.pas:1113,
// 1166-1168). The arena redraws (CbtMap.RedrawArenaCell), "Camp Only Spell" and "Begins Casting" are the combat screen's (CombatControl).
public abstract class CombatSpellActions<TCreature>(
    GoldBoxEffectEngine<TCreature> engine, SpellCaster<TCreature> caster, ISpellShapes shapes)
    where TCreature : CombatCreature, IGoldBoxEffectSubject
{
    // What the game answers.

    protected abstract IEnumerable<TCreature> AllCreatures { get; }

    /// <summary>spellTable[spell].targeting.</summary>
    protected abstract byte Targeting(byte spell);

    /// <summary>spellTable[spell].combatOk.</summary>
    protected abstract bool UsableInCombat(byte spell);

    /// <summary>spellTable[spell].castingTime.</summary>
    protected abstract byte CastingTime(byte spell);

    /// <summary>The computer's creature for a spell.</summary>
    protected abstract TCreature? PickSpellTarget(TCreature creature, byte spell);

    /// <summary>The computer's cell for an area spell.</summary>
    protected abstract (int X, int Y)? AimArea(TCreature creature, byte spell);

    /// <summary>charhlp.pas:RemoveSpell.</summary>
    protected abstract void SpendSpell(TCreature creature, byte spell);

    /// <summary>The party has attacked one of its own.</summary>
    protected abstract void NoteAllyAttacked();

    /// <summary>A spell the caster may not pick itself for: Hold Person, unless a game says otherwise.</summary>
    protected virtual bool RefusesSelf(byte spell) => spell is HoldCleric or HoldMage;

    private const byte FaerieFire = 79;
    private const byte HoldCleric = 23;
    private const byte HoldMage = 49;
    private const byte DimensionDoor = 83;

    /// <summary>The player's aim: ViewChar's aim menu (CbtActs.CombatAimMenu); null when it is abandoned. Ground is whether an empty cell may be chosen.</summary>
    public Func<byte, bool, AimResult<TCreature>?>? ManualAim { get; set; }

    /// <summary>
    /// The bottom line for the player's last pick when it could not be taken (cbtacts.pas:1175-1176 and 1232-1235 CoK, 1112-1113 and
    /// 1165-1168 DKK); null once a pick is taken.
    /// </summary>
    public string? Refusal { get; private set; }

    /// <summary>cbtacts.pas:FindCureTarget (1001-1047, CoK): who the computer's Cure Light Wounds goes to; null for no one.</summary>
    public Func<TCreature, TCreature?>? CureTarget { get; set; }

    /// <summary>ViewChar.SpellMenu: the spell the player picks, 0 for none.</summary>
    public Func<byte>? ChooseSpell { get; set; }

    /// <summary>The "abort the spell" question of a failed aim (see <see cref="SpellCaster.CastSpell"/>).</summary>
    public Func<bool>? ConfirmAbort { get; set; }

    /// <summary>MenuCore.YesNoMenu(attackAllyPrompt): whether the player wants to attack an ally.</summary>
    public Func<bool>? ConfirmAttackAlly { get; set; }

    /// <summary>The combat loop's DelayTurn: moves the caster later in the round.</summary>
    public Action<TCreature>? DelayTurn { get; set; }

        protected TCreature Current => engine.State.CurrentCreature ?? throw new InvalidOperationException("No creature is acting.");

    private TCreature? CreatureOfSlot(byte slot) => AllCreatures.ElementAtOrDefault(slot - 1);

    /// <summary>
    /// cbtacts.pas:SelectSpellTarget: a player aims through the aim menu (a spell other than Dimension Door may pick a creature); the
    /// computer picks the nearest suitable creature, or for an area spell the best cell. Sets the aimed cell; null when none is chosen.
    /// </summary>
    public AimResult<TCreature>? SelectSpellTarget(byte spellId, bool aiControlled, bool groundOk)
    {
        var current = Current;
        AimResult<TCreature>? found;
        if (!aiControlled)
        {
            found = ManualAim?.Invoke(spellId, groundOk);
            current.Target = found?.Target;
        }
        // DECIDED (user, 2026-12-24, CB-8f): the computer's Cure Light Wounds goes where CoK's FindCureTarget says, in both games.
        else if (spellId == (byte)SpellKind.CureLightWounds && CureTarget is not null)
        {
            found = CureTarget(current) is { } hurt ? new AimResult<TCreature>(hurt, hurt.X, hurt.Y) : null;
            current.Target = found?.Target;
        }
        else if (!groundOk || Targeting(spellId) == 8)
        {
            found = PickSpellTarget(current, spellId) is { } target ? new AimResult<TCreature>(target, target.X, target.Y) : null;
        }
        else
        {
            found = AimAreaSpell(spellId);
        }

        if (found is { } result)
        {
            engine.State.TargetX = unchecked((byte)result.X);
            engine.State.TargetY = unchecked((byte)result.Y);
        }

        return found;
    }

    /// <summary>
    /// cbtacts.pas:SelectCombatTargets: chooses the targets of a spell by its targeting kind (its low four bits): 0 the caster, 5 up to
    /// a pool of creatures (Faerie Fire by the caster level and the icon sizes, the others 2d4 against the levels), 8 to 14 an area
    /// round the aimed cell, 15 the one creature aimed at or else an area, and the rest 1 to 4 creatures picked one at a time. Fills the
    /// spell's targets and the aimed cell; false when none was chosen.
    /// </summary>
    public bool SelectCombatTargets(byte spellId, bool aiMode)
    {
        var state = engine.State;
        var current = Current;
        var targeting = Targeting(spellId);
        var outcome = true;
        Refusal = null;
        state.SpellTargets.Clear();
        state.OverBudgetPick = null;
        state.AreaSpellActive = 0;
        state.TargetX = unchecked((byte)current.X);
        state.TargetY = unchecked((byte)current.Y);
        switch (targeting & 0x0F)
        {
            case 0:
                state.SpellTargets.Add(current);
                break;
            case 5:
                SelectPool(spellId, aiMode);
                break;
            case >= 8 and <= 14:
                if (SelectSpellTarget(spellId, aiMode, true) is not null)
                {
                    AddCreaturesNear(targeting & 0x07);
                    state.AreaSpellActive = 1;
                }
                else
                {
                    outcome = false;
                }

                break;
            case 15:
                if (SelectSpellTarget(spellId, aiMode, false) is not null)
                {
                    if ((TCreature?)current.Target is { } aimed)
                    {
                        state.SpellTargets.Add(aimed);
                    }
                    else
                    {
                        AddCreaturesNear(targeting >> 4);
                        state.AreaSpellActive = 1;
                    }
                }
                else
                {
                    outcome = false;
                }

                break;
            default:
                outcome = SelectOneByOne(spellId, aiMode, (targeting & 0x03) + 1);
                break;
        }

        return outcome;
    }

    private const string AlreadyTargeted = "Already been targeted";

    private void AddCreaturesNear(int range)
    {
        foreach (var slot in shapes.CreaturesNear(engine.State.TargetX, engine.State.TargetY, range))
        {
            engine.State.SpellTargets.Add(CreatureOfSlot(slot));
        }
    }

    // SOURCE DEFECT (C# requirement): cbtacts.pas:1086-1103 read the picked creature without a nil check; a manual aim of an empty cell
    // (nil) ends the loop here.
    private void SelectPool(byte spellId, bool aiMode)
    {
        var state = engine.State;
        byte cost = 0;
        var threshold = spellId == FaerieFire ? engine.Host.CasterLevel(FaerieFire) : engine.Roll(2, 4);
        var done = false;
        do
        {
            if (SelectSpellTarget(spellId, aiMode, false) is { Target: { } target })
            {
                if (!state.SpellTargets.Contains(target))
                {
                    Refusal = null;
                    state.SpellTargets.Add(target);
                    state.TargetX = unchecked((byte)target.X);
                    state.TargetY = unchecked((byte)target.Y);
                    unchecked
                    {
                        cost += spellId != FaerieFire
                            ? target.HighestLevel switch { 0 or 1 => (byte)1, 2 => (byte)2, 3 => (byte)4, _ => (byte)8 }
                            : target.IconSize switch { 1 => (byte)1, 2 or 3 => (byte)2, 4 => (byte)4, _ => (byte)0 };
                    }

                    if (state.SpellTargets.Count > 1 && cost > threshold)
                    {
                        state.OverBudgetPick = target;
                        done = true;
                    }
                }
                else if (aiMode)
                {
                    threshold = unchecked((byte)(threshold - 1));
                }
                else
                {
                    Refusal = AlreadyTargeted;
                }
            }
            else
            {
                done = true;
            }
        }
        while (!done && threshold != 0);
    }

    private bool SelectOneByOne(byte spellId, bool aiMode, int total)
    {
        var state = engine.State;
        var current = Current;
        while (total > 0)
        {
            if (SelectSpellTarget(spellId, aiMode, false) is { Target: { } target })
            {
                var duplicate = state.SpellTargets.Contains(target)
                    || (RefusesSelf(spellId) && ReferenceEquals(target, current));
                if (!duplicate)
                {
                    Refusal = null;
                    state.SpellTargets.Add(target);
                    total--;
                    state.TargetX = unchecked((byte)target.X);
                    state.TargetY = unchecked((byte)target.Y);
                }
                else if (aiMode)
                {
                    total--;
                }
                else
                {
                    Refusal = ReferenceEquals(target, current) ? "Cannot target yourself" : AlreadyTargeted;
                }
            }
            else
            {
                total = 0;
            }
        }

        if (state.SpellTargets.Count == 0)
        {
            return false;
        }

        var last = state.SpellTargets[^1]!;
        state.TargetX = unchecked((byte)last.X);
        state.TargetY = unchecked((byte)last.Y);
        return true;
    }

    /// <summary>
    /// viewchar.pas:UseItem (DKK 781-830) for a computer creature: the item's spell is cast through it, and
    /// <paramref name="spend"/> is called when the use is done.
    /// </summary>
    // The "uses an item" message and the "Item:" line (DKK viewchar.pas:783-794) are the caller's.
    public void UseItem(TCreature creature, byte spell, Action spend)
    {
        ArgumentNullException.ThrowIfNull(spend);
        var state = engine.State;
        state.CurrentCreature = creature;
        state.UsingItem = true;
        try
        {
            var done = caster.CastSpell(spell, true, true, () => SelectCombatTargets(spell, true), () => false, () => { }, () => false);
            // viewchar.pas:UseItem (CoK and DKK) and OVL19.PAS:785-805 (PoR): in a fight a combat spell ends the turn and takes its
            // result from that, so the item is spent even when the cast failed.
            if (UsableInCombat(spell))
            {
                done = CombatAi<TCreature>.EndActions(creature);
            }

            if (done)
            {
                spend();
            }
        }
        finally
        {
            state.UsingItem = false;
        }
    }

    /// <summary>
    /// cbtacts.pas:CastSpellCombat: casts a spell in combat (a player picks when <paramref name="spellId"/> is 0, and a camp-only spell
    /// is refused). A spell with casting time under 3 is cast at once and ends the caster's actions; a longer one is begun: the spell is
    /// noted, the initiative drops by a third of the casting time (to 1 at least) and the caster takes a later place in the round's
    /// order. True when a spell was cast or begun.
    /// </summary>
    // Only the rules: the combat interface and the messages of cbtacts.pas:1187-1245 are CombatControl's (CastMenu and RunCast).
    public bool CastSpellCombat(byte spellId, bool aiMode)
    {
        var current = Current;
        var kind = spellId;
        if (kind == 0)
        {
            kind = ChooseSpell?.Invoke() ?? 0;
        }

        if (kind > 0 && !UsableInCombat(kind))
        {
            kind = 0;
        }

        if (kind == 0)
        {
            return false;
        }

        var remainder = (byte)(CastingTime(kind) / 3);
        if (remainder == 0)
        {
            caster.CastSpell(
                kind, true, aiMode, () => SelectCombatTargets(kind, aiMode), () => ConfirmAbort?.Invoke() ?? false,
                () => SpendSpell(current, kind), () => false);
            return CombatAi<TCreature>.EndActions(current);
        }

        current.SpellCast = kind;
        current.Initiative = current.Initiative > remainder ? (sbyte)(current.Initiative - remainder) : (sbyte)1;
        DelayTurn?.Invoke(current);
        return true;
    }

    /// <summary>
    /// combatai.pas CombatAiControl (CoK 108-112, DKK 67-72): the computer's turn casts the spell the creature began in an earlier
    /// round (<c>Magic.CastSpell(spellCast, 1, 1)</c>). The caller ends the creature's actions.
    /// </summary>
    public void CastBegun(TCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var spell = creature.SpellCast;
        if (spell == 0)
        {
            return;
        }

        engine.State.CurrentCreature = creature;
        caster.CastSpell(
            spell, true, true, () => SelectCombatTargets(spell, true), () => false,
            () => SpendSpell(creature, spell), () => false);
    }

    /// <summary>
    /// cbtacts.pas:CheckAttackAlly: attacking a creature of the other side, or any attack by a quick-fight creature, is allowed; an attack on
    /// an ally asks the player, and a yes records that the party attacked an ally.
    /// </summary>
    public bool CheckAttackAlly(TCreature attacker, TCreature defender)
    {
        if (defender.Side != attacker.Side || attacker.QuickFight)
        {
            return true;
        }

        if (!(ConfirmAttackAlly?.Invoke() ?? false))
        {
            return false;
        }

        NoteAllyAttacked();
        return true;
    }

    /// <summary>cbtacts.pas:AimAreaSpell (2063): the computer's cell for an area spell (<see cref="ComputerSpells.AimArea{T}"/>).</summary>
    public AimResult<TCreature>? AimAreaSpell(byte spellId) =>
        AimArea(Current, spellId) is { } cell
            ? new AimResult<TCreature>(null, unchecked((byte)cell.X), unchecked((byte)cell.Y))
            : null;
}
