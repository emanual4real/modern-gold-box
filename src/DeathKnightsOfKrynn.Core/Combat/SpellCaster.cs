using ModernGoldBox.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// magic.pas (DKK): the casting core. <see cref="ResolveSpell"/>, <see cref="ApplyEffectToTargets"/>, <see cref="CastOneSide"/> and
/// <see cref="HasteSlowLogic"/> work on the spell's targets (<see cref="EffectState.SpellTargets"/>, where a null entry is the source's
/// nil), and <see cref="CastSpell"/> runs the handler of the spell once its targets are chosen. The caster is
/// <see cref="EffectState.CurrentCreature"/> (GDVars.currentCharacter).
/// </summary>
/// <param name="engine">The effect engine.</param>
/// <param name="attackRoll">FxEngine.AttackRoll(attacker, defender, defender's armor class): the roll Fireball-like spells (range 255) make.</param>
/// <param name="isNextToEnemy">CharHlp.CountTargets(creature, 1, False) > 0: an enemy is adjacent.</param>
// Unimplemented: the messages every effect prints (the message arguments are not used), the missile animation and sound of
// ApplyEffectToTargets, and the screens of CastSpell (PrintCastSpellMsg, the "cannot cast here" and abort questions, the facing,
// sound, icon animation and scatter of the combat cast, ClearMessageWindow, ClearBox) and NoncombatCastTargetMenu.
public sealed partial class SpellCaster(EffectEngine engine, Func<RoundCreature, RoundCreature, bool> attackRoll, Func<RoundCreature, bool> isNextToEnemy)
{
    private const byte Hasted = 39;
    private const byte Slowed = 42;
    private const byte Defender = 11;
    private const byte MoveAttackRate = 18;
    private const byte FaerieFire = 79;
    private const byte CharmMonsters = 81;
    private const byte HoldPersonCleric = 23;
    private const byte HoldPersonMage = 49;

    private readonly Dictionary<byte, Action> handlers = [];

    /// <summary>Hasted, the effect Slow removes (c_effect.pas).</summary>
    public const byte HastedEffect = Hasted;

    /// <summary>Slowed, the effect Haste removes (c_effect.pas).</summary>
    public const byte SlowedEffect = Slowed;

    /// <summary>
    /// magic.pas:1028-1036: the caster takes its second pose as the spell goes out (SetCreatureFacing(caster, direction, 1, 0)); the screen shows it.
    /// </summary>
    public Action<RoundCreature>? Posed { get; set; }

    /// <summary>The bolt of a spell going from the caster to its target (magic.pas:1033-1062, 1253-1262), for the screen to show.</summary>
    public Action<MissileFlight>? Flew { get; set; }

    private EffectState State => engine.State;

    private RoundCreature Caster => State.CurrentCreature ?? throw new InvalidOperationException("No creature is casting.");

    /// <summary>
    /// magic.pas:InitSpellFns (75-, 2826-): installs the handler of a spell (GDVars.spellServices.handlers[spell]); the spells are
    /// registered as they are ported. <see cref="SpellNoEffect"/> is the handler of the unused slots.
    /// </summary>
    // Audited 2026-12-23: every spell id of magic.pas:InitSpellFns that does something has a handler (spell 36 is SpellNoEffect there);
    // Remove Curse (43 and 89) was missing and is registered now. Unimplemented: the camp target selector.
    public void Register(byte spell, Action handler) => handlers[spell] = handler;

    /// <summary>magic.pas:InitSpellFns: the handlers this port has so far (the unused slot's, which does nothing).</summary>
    public void InitSpellFns()
    {
        Register(0, SpellNoEffect);
        RegisterHealing();
        RegisterProtection();
        RegisterDamage();
        RegisterDisabling();
        RegisterArea();
        RegisterChanging();
        RegisterMonsterAttacks();
    }

    /// <summary>magic.pas:SpellNoEffect (181, 1721): does nothing.</summary>
    public static void SpellNoEffect()
    {
    }

    /// <summary>
    /// magic.pas:ResolveSpell (511, 912-): puts a spell on each of its targets: the damage (halved or spared by a save), then the
    /// spell's effect. A spell with range 255 (the one being cast, GDVars.currentSpellIndex) makes an attack roll against the target
    /// instead, and a miss takes no damage and counts as a save.
    /// </summary>
    /// <param name="strength">The effect's strength; 0 for the casting level.</param>
    /// <param name="onRemove">True to call the effect's handler when it is removed.</param>
    /// <param name="damage">The damage; 0 for none.</param>
    /// <param name="damageElement">The element mask of the damage.</param>
    /// <param name="message">Shown after each target's name that takes the effect (magic.pas:1079-1080); none for "".</param>
    public void ResolveSpell(byte spellId, byte strength, bool onRemove, byte damage, byte damageElement, string message = "")
    {
        State.ElementMask = damage == 0 ? (byte)0 : damageElement;
        if (State.SpellTargets.Count == 0)
        {
            return;
        }

        // SOURCE DEFECT (C# requirement): magic.pas:930-960 index the spell table by spellId, and by currentSpellIndex for the range; a
        // spell outside the table (0) reads memory before it. The row of an unknown spell is all zero here.
        var row = SpellTable.Get(spellId) ?? default;
        var current = SpellTable.Get(State.CurrentSpellIndex) ?? default;
        var value = strength == 0 ? engine.Services.CasterLevel(spellId) : strength;
        var caster = Caster;
        for (var index = 0; index < State.SpellTargets.Count; index++)
        {
            if (State.SpellTargets[index] is not { } target)
            {
                continue;
            }

            var saved = row.SaveEffect != 0 && engine.Services.RollSavingThrow(target, row.SaveType, 0);
            if (current.Range == 255)
            {
                engine.Services.RecalcStats(target);
                engine.Trigger(Defender, target);
                if (!attackRoll(caster, target))
                {
                    damage = 0;
                    saved = true;
                }
            }

            if (damage > 0)
            {
                engine.InflictNonWeaponDamage(target, damage, row.SaveEffect, saved);
            }

            if (row.EffectId > 0)
            {
                engine.AddEffectWithMessage(
                    target, row.EffectId, SpellRules.CalcSpellDuration(spellId, engine.Services.CasterLevel(spellId), engine.Roll),
                    value, onRemove, row.SaveEffect == 1, saved, message);
            }
        }

        State.ElementMask = 0;
    }

    /// <summary>
    /// magic.pas:ApplyEffectToTargets (427-, 1245-): gives each target, last to first, the spell's effect unless it saves: Faerie Fire
    /// and Charm Monsters take their last target without a roll, a monster always saves against Hold Person, and Charm Monsters
    /// records the caster's side in bit 7 of the strength.
    /// </summary>
    /// <param name="saveModifier">Bonus to the targets' saves.</param>
    // SOURCE DEFECT: magic.pas:1253-1257 give Faerie Fire's and Charm Monsters' last target `result` 1 and `predicate` 1, which
    // AddEffectWithMessage reads as "saved" and "a save negates" (fxengine.pas:1065-1085), so that target is unaffected; the header
    // (magic.pas:429-431) says it never saves. Ported as written.
    // magic.pas:1033-1062: the bolt to the aimed cell, then the burst of an area spell. The caster keeps the pose of the cast.
    // PORT DEFECT: magic.pas:1033-1034 (and 1262-1264) show the bolt before the spell's rules run; it is shown after the turn.
    private void ShowBolt(byte spellId)
    {
        if (Flew is null)
        {
            return;
        }
        if (MissileFlight.PlanSpell(spellId, Caster.X, Caster.Y, State.TargetX, State.TargetY, InDungeon) is { } flight)
        {
            Flew(flight);
        }
    }

    public void ApplyEffectToTargets(byte saveModifier, string message = "")
    {
        var spell = State.CurrentSpellIndex;
        var row = SpellTable.Get(spell) ?? default;
        var caster = Caster;
        var count = State.SpellTargets.Count;
        for (var index = count; index >= 1; index--)
        {
            if (State.SpellTargets[index - 1] is not { } target)
            {
                continue;
            }

            bool result;
            byte predicate;
            if ((spell == FaerieFire || spell == CharmMonsters) && index == count)
            {
                result = true;
                predicate = 1;
            }
            else
            {
                result = engine.Services.RollSavingThrow(target, row.SaveType, saveModifier);
                predicate = row.SaveEffect;
            }

            if (target.Character.Identity.Race == Krynn.Core.Characters.Race.Monster && (spell == HoldPersonCleric || spell == HoldPersonMage))
            {
                result = true;
            }

            if (index < count && Flew is not null
                && MissileFlight.PlanSpell(spell, caster.X, caster.Y, target.X, target.Y, InDungeon, withBurst: false) is { } flight)
            {
                // magic.pas:1259-1264: each target after the first gets a bolt of its own.
                Flew(flight);
            }

            var level = engine.Services.CasterLevel(spell);
            var action = spell == CharmMonsters ? unchecked((byte)(level + caster.Character.Combat.Side * 128)) : level;
            engine.AddEffectWithMessage(
                target, row.EffectId, SpellRules.CalcSpellDuration(spell, level, engine.Roll), action, false, predicate == 1, result, message);
        }
    }

    /// <summary>
    /// magic.pas:CastOneSide (432-, 1272-): resolves the spell on the targets of one side only (in combat, those with no enemy beside
    /// them); the rest are dropped.
    /// </summary>
    /// <param name="side">The side the spell is meant for.</param>
    /// <param name="inCombat">GDVars.interfaceState = IN_COMBAT.</param>
    public void CastOneSide(sbyte side, bool inCombat, string message = "")
    {
        State.AreaSpellActive = 1;
        for (var index = 0; index < State.SpellTargets.Count; index++)
        {
            if (State.SpellTargets[index] is { } target
                && (target.Character.Combat.Side != side || (inCombat && isNextToEnemy(target))))
            {
                State.SpellTargets[index] = null;
            }
        }

        ResolveSpell(State.CurrentSpellIndex, 0, false, 0, 0, message);
    }

    /// <summary>
    /// magic.pas:HasteSlowLogic (420-, 1900-): resolves Haste or Slow for the first casting-level targets of one team, dropping the
    /// rest. A kept target with the opposing effect only loses it; the others take the spell's effect and have their movement and
    /// attack-rate effects run again.
    /// </summary>
    /// <param name="counterEffect">The opposing effect, Slowed or Hasted.</param>
    /// <param name="side">The team to keep.</param>
    public void HasteSlowLogic(byte counterEffect, sbyte side, string message = "")
    {
        State.AreaSpellActive = 1;
        var left = engine.Services.CasterLevel(State.CurrentSpellIndex);
        for (var index = 0; index < State.SpellTargets.Count; index++)
        {
            if (State.SpellTargets[index] is not { } target)
            {
                continue;
            }

            if (target.Character.Combat.Side == side && left > 0)
            {
                left--;
                if (engine.RemoveEffectWithMessage(target, counterEffect))
                {
                    State.SpellTargets[index] = null;
                }
            }
            else
            {
                State.SpellTargets[index] = null;
            }
        }

        ResolveSpell(State.CurrentSpellIndex, 0, false, 0, 0, message);
        foreach (var target in State.SpellTargets.OfType<RoundCreature>())
        {
            engine.Trigger(MoveAttackRate, target);
        }
    }

    /// <summary>
    /// magic.pas:CastSpell (47-, 992-): the cast once the player has chosen. Outside combat a spell with no camp target cannot be cast;
    /// otherwise its targets are chosen (<paramref name="selectTargets"/>), the caster turns visible, the memorized spell is spent,
    /// and the handler runs with the spell as the current one. In combat a failed aim may be aborted (the spell is then spent).
    /// </summary>
    /// <param name="selectTargets">spellServices.selectTargets(spell, noPrompt, cast): true when targets were chosen.</param>
    /// <param name="confirmAbort">The "abort the spell" question; asked only in combat, and not when <paramref name="noPrompt"/>.</param>
    /// <param name="loseSpell">CharHlp.RemoveSpell(caster, spell); the spell is spent (nothing when an item is used).</param>
    /// <param name="itemCastOutside">With an item outside combat: the answer to "use the item anyway?"; with a spell, whether to lose it.</param>
    /// <returns>The source's `cast` flag: true when targets were chosen, or an item was used anyway.</returns>
    // PORT DEFECT: magic.pas:992-1085 draw and ask throughout (the "casts a spell" announcement, the question about losing the spell
    // or using the item, the facing, ClearMessageWindow and ClearBox; the bolt and the burst are queued for the screen); only the rules are ported, with
    // the questions as the callbacks.
    // SOURCE DEFECT (C# requirement): magic.pas:1016-1020 search for the direction from 0 upward until Pathing.IsDirToward holds, which
    // never ends when none does; the facing is the caller's.
    public bool CastSpell(
        byte spellId, bool inCombat, bool noPrompt, Func<bool> selectTargets, Func<bool> confirmAbort, Action loseSpell, Func<bool> itemCastOutside)
    {
        var cast = false;
        var active = true;
        var row = SpellTable.Get(spellId) ?? default;
        if (!inCombat && row.CampTarget == 0)
        {
            if (!State.UsingItem)
            {
                if (itemCastOutside())
                {
                    loseSpell();
                }
            }
            else if (itemCastOutside())
            {
                cast = true;
            }

            active = false;
        }

        while (active)
        {
            cast = selectTargets();
            if (cast)
            {
                active = false;
                engine.RemoveInvisibility(Caster);
                if (!State.UsingItem)
                {
                    loseSpell();
                }

                State.CurrentSpellIndex = spellId;
                if (inCombat)
                {
                    CombatMessageRules.PrintCastSpellMessage(engine.Messages, Caster, Magic.SpellNames.Get(spellId));
                    Posed?.Invoke(Caster);
                    ShowBolt(spellId);
                }

                if (handlers.TryGetValue(spellId, out var handler))
                {
                    handler();
                }

                State.CurrentSpellIndex = 0;
                State.AreaSpellActive = 0;
            }
            else if (!inCombat)
            {
                active = false;
            }
            else if (noPrompt || confirmAbort())
            {
                if (!State.UsingItem)
                {
                    loseSpell();
                }

                active = false;
            }
        }

        return cast;
    }

    /// <summary>
    /// magic.pas:SpellRemoveCurse (1840-): lifts Bestow Curse (effect 36) from the first target, or else un-equips its first cursed item
    /// and, when the item's special effect is above $7F, removes that effect through the item handler and works out all six abilities
    /// again.
    /// </summary>
    /// <returns>Whether something was un-cursed: the curse effect, or an item.</returns>
    // The messages (magic.pas:1846 and 1864) go to the engine's message service.
    // DECIDED (user, 2026-12-23, Fix; CA-D4 and T-D1, copying CoK magic.pas:1713): DKK magic.pas:1845 removes the literal effect 43, which nothing applies, so a
    // Bestow Curse (36) stayed on; the port removes C_Effect.CURSED (36) as CoK does.
    // SOURCE DEFECT (C# requirement): magic.pas:1841-1848 read the first target without checking it exists; with none, nothing happens.
    public bool SpellRemoveCurse()
    {
        if (State.SpellTargets.Count == 0 || State.SpellTargets[0] is not { } target)
        {
            return false;
        }

        if (engine.RemoveEffectWithMessage(target, 36))
        {
            engine.Messages.NameAnimation(target, true, UncursedText);
            return true;
        }

        var items = target.Character.Items.ToList();
        var at = items.FindIndex(item => item.Cursed);
        if (at < 0)
        {
            return false;
        }

        items[at] = items[at].With(_w => { _w.Equipped = false; });
        target.Character.Items = items;
        if (items[at].Special > 0x7F)
        {
            engine.CallItemHandler(target, items[at], true);
            for (var ability = 0; ability <= 5; ability++)
            {
                engine.RecalcAbility(target, ability);
            }
        }

        engine.Messages.NameAnimation(target, true, ItemUncursedText);
        return true;
    }

    /// <summary>gdconsts.pas:851 uncursedText.</summary>
    public const string UncursedText = "is uncursed";

    /// <summary>gdconsts.pas:853 itemUncursedText.</summary>
    public const string ItemUncursedText = "has an item un-cursed";
}
