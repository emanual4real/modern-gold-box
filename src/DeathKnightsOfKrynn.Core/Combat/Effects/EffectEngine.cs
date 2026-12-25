using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Combat.Effects;
using Krynn.Core.Moons;
using ModernGoldBox.Core.Magic;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

public delegate void EffectHandler(EffectEngine engine, EffectCall call);

/// <summary>What DKK's effects ask of the rest of the game, beyond what the shared engines ask.</summary>
/// <remarks>As an <see cref="IRobeMoonSource"/> it gives the moon phase of a mage's robe order (GDVars.zone0^.ecl[robeOrder + $4CF8]).</remarks>
public interface IEffectServices : IKrynnEffectHost<RoundCreature>, IRobeMoonSource
{
    void IEffectHost<RoundCreature>.EndActions(RoundCreature creature) => CombatAi.EndActions(creature);

    /// <summary>Everyone in the fight, party and monsters, in the order of the character chain (GDVars.partyHead and its next links).</summary>
    IEnumerable<RoundCreature> Creatures { get; }

    /// <summary>The ITEMS table (GDVars.baseItems), or null when it is not loaded; RecalcClassStats puts away items by it.</summary>
    DeathKnightsOfKrynn.Core.Items.BaseItemTable? ItemTable { get; }

    /// <summary>GDConsts.spellTable[spell].saveType.</summary>
    byte SpellSaveType(byte spell);

    EffectSpellInfo? IKrynnEffectHost<RoundCreature>.Spell(byte spell) =>
        SpellTable.Get(spell) is { } row ? new EffectSpellInfo(row.Level, row.Targeting) : null;

    bool IKrynnEffectHost<RoundCreature>.HasSpiritualHammer(RoundCreature creature) => creature.Character.Items.Any(IsSpiritualHammer);

    void IKrynnEffectHost<RoundCreature>.RemoveSpiritualHammer(RoundCreature creature)
    {
        if (creature.Character.Items.FirstOrDefault(IsSpiritualHammer) is { } hammer)
        {
            creature.Character.Items = [.. creature.Character.Items.Where(item => !ReferenceEquals(item, hammer))];
        }
    }

    bool IKrynnEffectHost<RoundCreature>.GiveSpiritualHammer(RoundCreature creature)
    {
        if (creature.Character.Items.Count >= 16)
        {
            return false;
        }

        var hammer = new Item("", 6, [0, 6, 121], 1, 0, false, 0, false, 0, 0, 0, 0, (byte)EffectKind.SpiritualHammer, 0x80, null);
        creature.Character.Items = [.. creature.Character.Items, hammer];
        return true;
    }

    private static bool IsSpiritualHammer(Item item) => item.Type == 6 && item.NameIds[2] == 121;
}

/// <summary>
/// The shared <see cref="KrynnEffectEngine{TCreature}"/> with DKK's effect lists (<see cref="DeathKnightsEffectTables"/>), the handlers
/// only DKK has, and the routines that read DKK's own character: RecalcAbility, ToggleItemEffect and YellTaunt.
/// </summary>
// Audited 2026-12-23: the handlers are registered by KrynnEffectEngine (those CoK has too) and the *EffectHandlers of this folder.
// Of the 113 numbered slots of effhndlr.pas:InitEffectHandlers, 24 have no registration here: EffNone (5, 12, 14, 16, 19, 38, 43,
// 44, 46, 51, 61, 82, 102, 116, 119, 120), EffNoneB (40), EffNoneC (56) or empty procedures (55 EffPoisoned, 91 EffWantsToKill, 109 EffLayOnHandsUsed,
// 113 Frost Giant Strength, 9 EffMagicalBoots), so there is nothing to port; effect 6 (EffEndActions) was missing and is registered now.
// Unimplemented: the callers of CallItemHandler (Magic's curse removal).
public sealed class EffectEngine : KrynnEffectEngine<RoundCreature>
{
    private const byte SpiritualHammerEffect = (byte)EffectKind.SpiritualHammer;
    private const byte WantsToKill = (byte)EffectKind.Effect91;

    private readonly IEffectServices services;
    private readonly CombatState combat;

    public EffectEngine(IEffectServices services, CombatState combat, IRandom random, EffectState? state = null)
        : base(services, DeathKnightsEffectTables.Tables, DeathKnightsEffectTables.HandlerTexts, random, state)
    {
        this.services = services;
        this.combat = combat;
        RollEffectHandlers.Register(this);
        ResistanceEffectHandlers.Register(this);
        DamageEffectHandlers.Register(this);
        StatusEffectHandlers.Register(this);
        SpellEffectHandlers.Register(this);
        DrainEffectHandlers.Register(this);
        MiscEffectHandlers.Register(this);
    }

    /// <summary>The fight, for the handlers that read its attack roll.</summary>
    public CombatState Combat => combat;

    public override bool InCombat => combat.InCombat;

    public override int CurrentAttackRoll
    {
        get => combat.CurrentAttackRoll;
        set => combat.CurrentAttackRoll = value;
    }

    public override int RoundNumber => combat.RoundNumber;

    /// <summary>
    /// EffHalfDamageFromWeaponClass (effhndlr.pas:1597-1603): a slashing (0) or piercing (1) weapon, not a bashing one ($80). The source
    /// tests Byte(wpnClass &lt;= 1) &lt;&gt; 0, which is just wpnClass &lt;= 1.
    /// </summary>
    public override bool IsHalvedByWeaponClass(DamagingWeaponInfo weapon) => weapon.WeaponClass <= 1;

    public IEffectServices Services => services;

    public void Register(byte effectId, EffectHandler handler) => base.Register(effectId, (_, call) => handler(this, call));

    public override void RecalcAbility(RoundCreature creature, int ability) => AbilityRecalculator.Recalc(this, creature, ability);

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

    /// <summary>CharHlp.IsHelpless (684-691): the creature has a helpless effect (<see cref="HelplessRules"/>).</summary>
    public static bool IsHelpless(RoundCreature creature) =>
        AttackResolver.IsHelpless(creature.Character);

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
}
