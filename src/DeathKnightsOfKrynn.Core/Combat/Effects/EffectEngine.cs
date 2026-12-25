using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Moons;
using ModernGoldBox.Core.Magic;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

public delegate void EffectHandler(EffectEngine engine, EffectCall call);

/// <summary>The item FindDamagingWeapon returns: its magical plus and its weapon class (0 slashing, 1 piercing, $80 bashing).</summary>
public readonly record struct DamagingWeaponInfo(int Plus, byte WeaponClass);

/// <summary>What DKK's effects ask of the rest of the game, beyond what the shared engine asks.</summary>
/// <remarks>As an <see cref="IRobeMoonSource"/> it gives the moon phase of a mage's robe order (GDVars.zone0^.ecl[robeOrder + $4CF8]).</remarks>
public interface IEffectServices : IEffectHost<RoundCreature>, IRobeMoonSource
{
    void IEffectHost<RoundCreature>.EndActions(RoundCreature creature) => CombatAi.EndActions(creature);

    /// <summary>Everyone in the fight, party and monsters, in the order of the character chain (GDVars.partyHead and its next links).</summary>
    IEnumerable<RoundCreature> Creatures { get; }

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

    /// <summary>FxEngine.RollSavingThrow(creature, saveType, modifier): a saving throw of the given type, true when made.</summary>
    bool RollSavingThrow(RoundCreature creature, byte saveType, byte modifier);

    /// <summary>CharHlp.CalcDistance(creature, target).</summary>
    byte Distance(RoundCreature creature, RoundCreature? target);
}

/// <summary>
/// The shared <see cref="EffectEngine{TCreature}"/> with DKK's effect lists (<see cref="DeathKnightsEffectTables"/>), its handlers, and
/// the routines that read DKK's own character: RecalcAbility, ToggleItemEffect and YellTaunt.
/// </summary>
// Audited 2026-12-23: the handlers are registered by BasicEffectHandlers, StatusEffectHandlers, DamageEffectHandlers and the other
// *EffectHandlers. Of the 113 numbered slots of effhndlr.pas:InitEffectHandlers, 24 have no registration here: EffNone (5, 12, 14, 16, 19, 38, 43,
// 44, 46, 51, 61, 82, 102, 116, 119, 120), EffNoneB (40), EffNoneC (56) or empty procedures (55 EffPoisoned, 91 EffWantsToKill, 109 EffLayOnHandsUsed,
// 113 Frost Giant Strength, 9 EffMagicalBoots), so there is nothing to port; effect 6 (EffEndActions) was missing and is registered now.
// Unimplemented: the callers of CallItemHandler (Magic's curse removal).
public sealed class EffectEngine : EffectEngine<RoundCreature>
{
    private const byte SpiritualHammerEffect = (byte)EffectKind.SpiritualHammer;
    private const byte WantsToKill = (byte)EffectKind.Effect91;

    private readonly IEffectServices services;
    private readonly CombatState combat;

    public EffectEngine(IEffectServices services, CombatState combat, IRandom random, EffectState? state = null)
        : base(services, DeathKnightsEffectTables.Tables, random, state)
    {
        this.services = services;
        this.combat = combat;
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

    /// <summary>The fight, for the handlers that read its attack roll.</summary>
    public CombatState Combat => combat;

    public override bool InCombat => combat.InCombat;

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
