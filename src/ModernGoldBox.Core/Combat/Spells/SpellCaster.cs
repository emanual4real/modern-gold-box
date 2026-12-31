using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Combat.Spells;

/// <summary>What the shared casting reads of a spell's row (gdconsts.pas spellTable).</summary>
public readonly record struct CastSpellRow(byte Range, byte SaveEffect, byte SaveType, byte EffectId, byte CampTarget);

/// <summary>
/// magic.pas (DKK line numbers): the casting core and the protection, healing, damage, disabling, area and changing spells. <see cref="ResolveSpell"/>,
/// <see cref="ApplyEffectToTargets"/>, <see cref="CastOneSide"/> and <see cref="HasteSlowLogic"/> work on the spell's targets
/// (<see cref="EffectState{TCreature}.SpellTargets"/>, where a null entry is the source's nil), and <see cref="CastSpell"/> runs the
/// handler of the spell once its targets are chosen. The caster is <see cref="EffectState{TCreature}.CurrentCreature"/>
/// (GDVars.currentCharacter). A game derives from it, answers what it asks of its spell table and screens, and registers the
/// spells not shared yet in <see cref="RegisterGameSpells"/>.
/// </summary>
// Unimplemented: the messages every effect prints (the message arguments are not used), the missile animation and sound of
// ApplyEffectToTargets, and the screens of CastSpell (PrintCastSpellMsg, the "cannot cast here" and abort questions, the facing,
// sound, icon animation and scatter of the combat cast, ClearMessageWindow, ClearBox) and NoncombatCastTargetMenu.
public abstract partial class SpellCaster<TCreature>(GoldBoxEffectEngine<TCreature> engine)
    where TCreature : CombatCreature, IGoldBoxEffectSubject
{
    private const byte Hasted = 39;
    private const byte Slowed = 42;
    private const byte Defender = 11;
    private const byte MoveAttackRate = 18;
    private const byte FaerieFire = 79;
    private const byte CharmMonsters = 81;
    protected const byte HoldPersonCleric = 23;
    protected const byte HoldPersonMage = 49;

    private readonly Dictionary<byte, Action> handlers = [];

    /// <summary>Hasted, the effect Slow removes (c_effect.pas).</summary>
    public const byte HastedEffect = Hasted;

    /// <summary>Slowed, the effect Haste removes (c_effect.pas).</summary>
    public const byte SlowedEffect = Slowed;

    private const byte FireShieldHot = 50;
    private const byte FireShieldCold = 54;
    private const byte ShockAttacker = 112;
    private const byte FireShield = 85;

    protected EffectState<TCreature> State => engine.State;

    protected TCreature Caster => State.CurrentCreature ?? throw new InvalidOperationException("No creature is casting.");

    // What the game answers.

    /// <summary>The spell's row; all zero for a number outside the table.</summary>
    protected abstract CastSpellRow Row(byte spell);

    /// <summary>magic.pas:CalcSpellDuration.</summary>
    protected abstract ushort Duration(byte spell, byte casterLevel);

    /// <summary>FxEngine.AttackRoll(attacker, defender, defender's armor class): the roll Fireball-like spells (range 255) make.</summary>
    protected abstract bool AttackRoll(TCreature attacker, TCreature defender);

    /// <summary>CharHlp.CountTargets(creature, 1, False) > 0: an enemy is adjacent.</summary>
    protected abstract bool IsNextToEnemy(TCreature creature);

    /// <summary>A spell goes out in a fight: the message, the caster's pose and the bolt.</summary>
    protected abstract void AnnounceCast(byte spell);

    /// <summary>The screen already said "casts a spell", before the player picked the targets.</summary>
    public bool CastAnnounced { get; set; }

    /// <summary>
    /// Whether "casts a spell" is still to be said: never for an item (magic.pas:942-943 CoK, 1013-1014 DKK).
    /// </summary>
    protected bool SaysCast => !State.UsingItem && !CastAnnounced;

    /// <summary>The bolt to a target after the first.</summary>
    protected abstract void ShowNextBolt(byte spell, TCreature caster, TCreature target);

    /// <summary>Remove Curse on a creature with no Bestow Curse: un-equips its first cursed item; false when it has none.</summary>
    protected abstract bool UncurseItem(TCreature target);

    /// <summary>A creature Hold Person cannot take, which saves against it however it rolls; a monster unless a game says otherwise.</summary>
    protected virtual bool ResistsHold(TCreature creature) => creature.IsMonster;

    /// <summary>Whether the cast fails before it is aimed, keeping the spell; a game with no such rule never does.</summary>
    protected virtual bool Miscasts(byte spellId) => false;

    /// <summary>Registers what a setting's games add to the shared spells.</summary>
    protected virtual void RegisterSettingSpells()
    {
    }

    /// <summary>Registers the spells the game still holds.</summary>
    protected abstract void RegisterGameSpells();

    /// <summary>
    /// magic.pas:InitSpellFns (75-, 2826-): installs the handler of a spell (GDVars.spellServices.handlers[spell]); the spells are
    /// registered as they are ported. <see cref="SpellNoEffect"/> is the handler of the unused slots.
    /// </summary>
    // Audited 2026-12-23: every spell id of magic.pas:InitSpellFns that does something has a handler (spell 36 is SpellNoEffect there);
    // Remove Curse (43 and 89) was missing and is registered now. Unimplemented: the camp target selector.
    public void Register(byte spell, Action handler) => handlers[spell] = handler;

    public bool Handles(byte spell) => handlers.ContainsKey(spell);

    /// <summary>False for a caster outside a fight, which has no arena cells or clouds.</summary>
    protected virtual bool InArena => true;

    /// <summary>Runs a spell's handler, when it has one (a monster's effect casting that spell).</summary>
    protected void RunHandler(byte spell)
    {
        if (handlers.TryGetValue(spell, out var handler))
        {
            handler();
        }
    }

    /// <summary>magic.pas:InitSpellFns: the handlers this port has so far (the unused slot's, which does nothing).</summary>
    public void InitSpellFns()
    {
        Register(0, SpellNoEffect);
        RegisterProtection();
        RegisterHealing();
        RegisterDamage();
        RegisterDisabling();
        RegisterArea();
        RegisterChanging();
        RegisterSettingSpells();
        RegisterGameSpells();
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
        var row = Row(spellId);
        var current = Row(State.CurrentSpellIndex);
        var value = strength == 0 ? engine.Host.CasterLevel(spellId) : strength;
        var caster = Caster;
        for (var index = 0; index < State.SpellTargets.Count; index++)
        {
            if (State.SpellTargets[index] is not { } target)
            {
                continue;
            }

            var saved = row.SaveEffect != 0 && engine.Host.RollSavingThrow(target, row.SaveType, 0);
            if (current.Range == 255)
            {
                engine.Host.RecalcStats(target);
                engine.Trigger(Defender, target);
                if (!AttackRoll(caster, target))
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
                    target, row.EffectId, Duration(spellId, engine.Host.CasterLevel(spellId)),
                    value, onRemove, row.SaveEffect == 1, saved, message);
            }
        }

        State.ElementMask = 0;
    }

    /// <summary>
    /// magic.pas:ApplyEffectToTargets (427-, 1245-): gives each target, last to first, the spell's effect unless it saves: a
    /// pick past the selection budget is unaffected, a monster always saves against Hold Person, and Charm Monsters
    /// records the caster's side in bit 7 of the strength.
    /// </summary>
    /// <param name="saveModifier">Bonus to the targets' saves.</param>
    public void ApplyEffectToTargets(byte saveModifier, string message = "")
    {
        var spell = State.CurrentSpellIndex;
        var row = Row(spell);
        var caster = Caster;
        var count = State.SpellTargets.Count;
        for (var index = count; index >= 1; index--)
        {
            if (State.SpellTargets[index - 1] is not { } target)
            {
                continue;
            }

            // DECIDED (user, 2026-12-25): the source gives the last target of Faerie Fire and Charm Monsters a made, negating save
            // (magic.pas:1264-1268, DKK) however the picks ended. That is meant for the pick that passed the selection budget, so
            // only that one gets it.
            bool result;
            byte predicate;
            if ((spell == FaerieFire || spell == CharmMonsters) && ReferenceEquals(target, State.OverBudgetPick))
            {
                result = true;
                predicate = 1;
            }
            else
            {
                result = engine.Host.RollSavingThrow(target, row.SaveType, saveModifier);
                predicate = row.SaveEffect;
            }

            if ((spell == HoldPersonCleric || spell == HoldPersonMage) && ResistsHold(target))
            {
                result = true;
            }

            if (index < count)
            {
                // magic.pas:1259-1264: each target after the first gets a bolt of its own.
                ShowNextBolt(spell, caster, target);
            }

            var level = engine.Host.CasterLevel(spell);
            var action = spell == CharmMonsters ? unchecked((byte)(level + (int)caster.Side * 128)) : level;
            engine.AddEffectWithMessage(
                target, row.EffectId, Duration(spell, level), action, false, predicate == 1, result, message);
        }
    }

    /// <summary>
    /// magic.pas:CastOneSide (432-, 1272-): resolves the spell on the targets of one side only (in combat, those with no enemy beside
    /// them); the rest are dropped.
    /// </summary>
    /// <param name="side">The side the spell is meant for.</param>
    /// <param name="inCombat">GDVars.interfaceState = IN_COMBAT.</param>
    public void CastOneSide(CombatSide side, bool inCombat, string message = "")
    {
        State.AreaSpellActive = 1;
        for (var index = 0; index < State.SpellTargets.Count; index++)
        {
            if (State.SpellTargets[index] is { } target
                && (target.Side != side || (inCombat && IsNextToEnemy(target))))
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
    public void HasteSlowLogic(byte counterEffect, CombatSide side, string message = "")
    {
        State.AreaSpellActive = 1;
        var left = engine.Host.CasterLevel(State.CurrentSpellIndex);
        for (var index = 0; index < State.SpellTargets.Count; index++)
        {
            if (State.SpellTargets[index] is not { } target)
            {
                continue;
            }

            if (target.Side == side && left > 0)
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
        foreach (var target in State.SpellTargets.OfType<TCreature>())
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
    // or using the item, ClearMessageWindow and ClearBox; the bolt and the burst are queued for the screen); only the rules are ported, with
    // the questions as the callbacks.
    public bool CastSpell(
        byte spellId, bool inCombat, bool noPrompt, Func<bool> selectTargets, Func<bool> confirmAbort, Action loseSpell, Func<bool> itemCastOutside)
    {
        var cast = false;
        var active = true;
        var row = Row(spellId);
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

        if (active && Miscasts(spellId))
        {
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
                    FaceAim();
                    AnnounceCast(spellId);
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

        // magic.pas:CastSpell ends by clearing the message window and, in a fight, the "Spell:" line.
        engine.Messages.ClearWindow();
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

        if (!UncurseItem(target))
        {
            return false;
        }

        engine.Messages.NameAnimation(target, true, ItemUncursedText);
        return true;
    }

    /// <summary>gdconsts.pas:851 uncursedText.</summary>
    public const string UncursedText = "is uncursed";

    /// <summary>gdconsts.pas:853 itemUncursedText.</summary>
    public const string ItemUncursedText = "has an item un-cursed";
    /// <summary>
    /// The Fire Shield menu (GDConsts.flameTypeMenu): 0 for the hot shield, 1 for the cold one, anything else (the player left the menu)
    /// asks <see cref="ConfirmFlameAbort"/>. With no menu set, the spell is abandoned.
    /// </summary>
    public Func<int>? FlameChoice { get; set; }

    /// <summary>The "abort the spell" question of the Fire Shield menu; true ends the loop.</summary>
    public Func<bool>? ConfirmFlameAbort { get; set; }

    private void RegisterProtection()
    {
        foreach (var spell in new byte[] { 1 })
        {
            Register(spell, SpellBless);
        }

        Register(2, SpellBarkskin);
        foreach (var spell in new byte[] { 6, 16, 52, 54, 69, 112 })
        {
            Register(spell, SpellProtection);
        }

        Register(8, SpellResistCold);
        Register(19, SpellShield);
        Register(24, SpellResistFire);
        Register(32, SpellMirrorImage);
        Register(42, SpellPrayer);
        Register(45, SpellBlink);
        Register(63, SpellGlobeOfInvulnerability);
        Register(85, SpellFireShield);
        Register(88, SpellMinorGlobeOfInvulnerability);
        Register(90, SpellIronSkin);
        Register(95, SpellImmuneBreath);
    }

    protected void ResolveCurrent(byte strength = 0, string message = "") => ResolveSpell(State.CurrentSpellIndex, strength, false, 0, 0, message);

    /// <summary>magic.pas:SpellBless: the caster's own side only.</summary>
    public void SpellBless() => CastOneSide(Caster.Side, engine.InCombat, SpellTexts.Blessed);

    /// <summary>magic.pas:SpellBarkskin.</summary>
    public void SpellBarkskin() => ResolveCurrent(0, SpellTexts.Barkskin);

    /// <summary>magic.pas:SpellProtection (the protection from evil, good and the like).</summary>
    public void SpellProtection() => ResolveCurrent(0, SpellTexts.IsProtected);

    /// <summary>magic.pas:SpellShield.</summary>
    public void SpellShield() => ResolveCurrent(0, SpellTexts.Shielded);

    /// <summary>magic.pas:SpellIronSkin.</summary>
    public void SpellIronSkin() => ResolveCurrent(0, SpellTexts.IsProtected);

    /// <summary>magic.pas:SpellResistCold.</summary>
    public void SpellResistCold() => ResolveCurrent(0, SpellTexts.ColdResistant);

    /// <summary>magic.pas:SpellResistFire.</summary>
    public void SpellResistFire() => ResolveCurrent(0, SpellTexts.FireResistant);

    /// <summary>magic.pas:SpellGlobeOfInvulnerability.</summary>
    public void SpellGlobeOfInvulnerability() => ResolveCurrent(0, SpellTexts.IsProtected);

    /// <summary>magic.pas:SpellMinorGlobeOfInvulnerability.</summary>
    public void SpellMinorGlobeOfInvulnerability() => ResolveCurrent(0, SpellTexts.IsProtected);

    /// <summary>magic.pas:SpellBlink.</summary>
    public void SpellBlink() => ResolveCurrent(0, SpellTexts.Blinking);

    /// <summary>magic.pas:SpellImmuneBreath: resolved with no message.</summary>
    public void SpellImmuneBreath() => ResolveCurrent();

    /// <summary>magic.pas:SpellMirrorImage: 1d4 images in the high nibble of the strength and the casting level in the low one.</summary>
    public void SpellMirrorImage()
    {
        var value = unchecked((byte)(engine.Roll(1, 4) << 4));
        value |= engine.Host.CasterLevel(State.CurrentSpellIndex);
        ResolveCurrent(value, SpellTexts.Duplicated);
    }

    /// <summary>magic.pas:SpellPrayer: the casting level plus 16 for the caster's side (bit 4).</summary>
    public void SpellPrayer() =>
        ResolveCurrent(
            unchecked((byte)(engine.Host.CasterLevel(State.CurrentSpellIndex) + (int)Caster.Side * 16)), SpellTexts.Praying);

    /// <summary>
    /// magic.pas:SpellFireShield: the caster picks a hot or a cold shield (a quick-fight character rolls 1d2 - 1), and gets the shield's
    /// effect and Shock attacker for the spell's duration; any other choice asks whether to abort, and asks again until the player does.
    /// </summary>
    // SOURCE DEFECT (C# requirement): magic.pas loops until the player picks a shield or answers yes to the abort question; with no menu
    // set (the screens are not ported) the spell is abandoned instead of waiting for an answer that cannot come.
    public void SpellFireShield()
    {
        var caster = Caster;
        var done = false;
        while (!done)
        {
            var choice = caster.QuickFight
                ? engine.Roll(1, 2) - 1
                : FlameChoice?.Invoke() ?? -1;
            if (choice is 0 or 1)
            {
                var duration = Duration(FireShield, engine.Host.CasterLevel(FireShield));
                engine.AddEffectWithMessage(caster, choice == 0 ? FireShieldHot : FireShieldCold, duration, 0, false, false, false,
                    // magic.pas (DKK) SpellFireShield: hot and cold both say "is protected"; only the shock effect is silent.
                    SpellTexts.IsProtected);
                engine.AddEffectWithMessage(caster, ShockAttacker, duration, 0, false, false, false);
                done = true;
            }
            else
            {
                done = ConfirmFlameAbort?.Invoke() ?? true;
            }
        }
    }
}
