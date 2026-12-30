using ModernGoldBox.Core.Combat.Spells;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Effects;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Combat.Spells;
using Krynn.Core.Deities;
using Krynn.Core.Moons;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>
/// What CoK answers of the shared casting core both in a fight and in camp: its spell table, its characters, and Cure Disease,
/// which only CoK has.
/// </summary>
public abstract class ChampionsSpellCasterBase(ChampionsEffectEngine effects) : KrynnSpellCaster<CombatantState>(effects)
{
    private const byte Diseased = (byte)EffectKind.Disease;
    private const byte DiseaseStrength = (byte)EffectKind.DiseaseStrengthLoss;
    private const byte DiseaseHitPoints = (byte)EffectKind.DiseaseHitPointLoss;
    private const byte Helpless = (byte)EffectKind.Helpless;

    protected ChampionsEffectEngine Effects { get; } = effects;

    /// <summary>The dice of a spell's duration.</summary>
    protected abstract IRandom DurationDice { get; }

    protected abstract IRobeMoonSource? Moon { get; }

    protected abstract bool InFight { get; }

    // CoK's table has no camp target column: CampCastCommand decides what may be cast in camp.
    protected override CastSpellRow Row(byte spell) => ChampionsFight.Definition(spell) is { } row
        ? new(row.RangeBase, row.SaveEffect, row.SaveType, (byte)row.Effect, 0)
        : default;

    protected override ushort Duration(byte spell, byte casterLevel) => ChampionsFight.Definition(spell) is { } row
        ? MagicSpellRules.CalculateSpellDuration(
            Caster.Character, row, DurationDice, InFight, Moon, State.UsingItem)
        : (ushort)0;

    protected override bool UncurseItem(CombatantState target) => RemoveCurseService.UnequipCursedItem(target.Character);

    // The Strength spells.
    protected override byte? NewStrength(CombatantState creature, byte strength, byte exceptional) =>
        StrengthRules.Improves(strength, exceptional, creature.Character.Abilities[Ability.Strength].Base,
                creature.Character.Progression.BaseExceptionalStrength)
            ? StrengthRules.ToEffectStrength(strength, exceptional)
            : null;

    protected override byte Strength(CombatantState creature) => creature.Character.Abilities[Ability.Strength].Current;

    protected override byte ExceptionalStrength(CombatantState creature) => creature.Character.Progression.ExceptionalStrength;

    protected override CharacterClass ClassOf(CombatantState creature) => creature.Character.Identity.CharacterClass;

    protected override byte SaveAgainstSpells(CombatantState creature) => creature.Character.SavingThrows.Get(4);

    protected override void SetSaveAgainstSpells(CombatantState creature, byte value) => creature.Character.SavingThrows.Set(4, value);

    // Healing and raising.
    protected override bool HealsBonus(CombatantState caster) => DeityRules.HealsBonus(caster.Character.Identity.Deity);

    protected override int BaseConstitution(CombatantState target) => target.Character.Abilities[Ability.Constitution].Base;

    protected override void ReturnFromStone(CombatantState target)
    {
        target.Character.InPlay = true;
        target.HitPoints = 1;
    }

    protected override void BringBackAtFullHitPoints(CombatantState target)
    {
        target.Character.InPlay = true;
        target.HitPoints = target.Character.MaximumHitPoints;
    }

    protected override void RaiseWithOneHitPoint(CombatantState target)
    {
        var constitution = target.Character.Abilities[Ability.Constitution];
        target.Character.Abilities[Ability.Constitution] = constitution.With(edit => edit.Base--);
        target.Status = CreatureStatus.Okay;
        target.Character.InPlay = true;
        Effects.RecalcAbility(target, (int)Ability.Constitution);
        target.HitPoints = 1;
    }

    protected override void GiveAHitPointIfNone(CombatantState target)
    {
        if (target.HitPoints == 0)
        {
            target.HitPoints = 1;
        }
    }

    protected override void PutBackInPlay(CombatantState target) => target.Character.InPlay = true;

    /// <summary>The spells CoK answers for itself wherever they are cast; registered over the shared ones.</summary>
    // DKK has no disease, so its Cure Disease (spell 39) does nothing; CoK's cures (magic.pas:1574-1595, CoK).
    protected void RegisterChampionsSpells()
    {
        Register((byte)SpellKind.CureDisease, SpellCureChampionsDisease);
        Register((byte)SpellKind.ReflectSpellItem, SpellDustOfDisappearance);

        // CoK's numbers for Protection from Good, which DKK does not register.
        foreach (var spell in new[] { SpellKind.ProtectionFromGoodCleric, SpellKind.ProtectionFromGoodMage, SpellKind.ProtectionFromGoodRadius })
        {
            Register((byte)spell, SpellProtection);
        }

        // CoK's 96 is Immune to Paralysis; the shared number is DKK's Youth.
        Register((byte)SpellKind.Spell96, SpellImmuneBreath);

        // magic.pas:SpellAnimateDead (1556, CoK) is empty.
        Register((byte)SpellKind.AnimateDead, SpellNoEffect);
        Register((byte)SpellKind.AnimateDeadDruid, SpellNoEffect);
    }

    /// <summary>magic.pas:SpellDustOfDisappearance (1984, CoK).</summary>
    public void SpellDustOfDisappearance() => ResolveCurrent(0, SpellTexts.Invisible);

    /// <summary>
    /// magic.pas:SpellCureDisease and RemoveDiseaseEffects (1574-1595, CoK): with the effect lock set, the first target loses
    /// Diseased, and the Strength-draining disease with its hit-point and helpless effects.
    /// </summary>
    // SOURCE DEFECT (C# requirement): magic.pas:1578 reads the first target without checking it exists; with none, nothing happens.
    public void SpellCureChampionsDisease()
    {
        if (First is not { } target)
        {
            return;
        }

        State.EffectLock = 1;
        Effects.RemoveEffectWithMessage(target, Diseased);
        if (Effects.RemoveEffectWithMessage(target, DiseaseStrength))
        {
            Effects.RemoveEffect(target, DiseaseHitPoints);
            Effects.RemoveEffect(target, Helpless);
            Effects.RecalcAbility(target, (int)Ability.Strength);
        }

        State.EffectLock = 0;
    }
}
