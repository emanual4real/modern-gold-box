using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterModificationService
{
    private static readonly int[] StartingExperience =
        [1251, 1500, 2000, 2001, 2251, 2500, 5000];

    private readonly CharacterDerivedStatCalculator derivedStats;
    private readonly BaseItemCatalog? baseItems;

    public CharacterModificationService(
        CharacterDerivedStatCalculator? derivedStats = null,
        BaseItemCatalog? baseItems = null)
    {
        this.derivedStats = derivedStats ?? new();
        this.baseItems = baseItems;
    }

    public bool CanModify(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        // PORT DEFECT (user decision 2026-12-23): chargen.pas:927 also requires dualClassThreshold = 0, which always holds.
        return StartingExperience.Contains(
                character.Progression.Experience);
    }

    public CharacterModificationSnapshot Capture(
        Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var abilities = Enum.GetValues<Ability>()
            .Select(ability => character.Abilities[ability])
            .ToArray();
        return new(
            abilities,
            character.Progression.ExceptionalStrength,
            character.MaximumHitPoints,
            character.Identity.Name);
    }

    public void Cancel(
        Character character,
        CharacterModificationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Abilities.Length != 6)
        {
            throw new ArgumentException(
                "A modification snapshot must contain six abilities.",
                nameof(snapshot));
        }

        for (var index = 0; index < snapshot.Abilities.Length; index++)
        {
            character.Abilities[(Ability)index] =
                snapshot.Abilities[index].With(_w => {
                    _w.Current = snapshot.Abilities[index].Current;
                 });
        }

        character.Progression.ExceptionalStrength =
            snapshot.ExceptionalStrength;
        character.MaximumHitPoints = snapshot.MaximumHitPoints;
        character.CurrentHitPoints = snapshot.MaximumHitPoints;
        character.Identity.Rename(snapshot.Name);
        derivedStats.Recalculate(character);
        RecalculateEquipment(character);
    }

    public byte SetMaximumHitPoints(
        Character character,
        int requested)
    {
        ArgumentNullException.ThrowIfNull(character);
        var minimum = CharacterHitPointRules.Minimum(character);
        var maximum = CharacterHitPointRules.Maximum(character);
        var value = checked((byte)Math.Clamp(
            requested,
            minimum,
            maximum));
        character.MaximumHitPoints = value;
        character.CurrentHitPoints = value;
        return value;
    }

    public byte AdjustAbility(
        Character character,
        Ability ability,
        bool increase)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!CanModify(character))
        {
            throw new InvalidOperationException(
                "The character is no longer eligible for modification.");
        }

        var current = character.Abilities[ability].Current;
        var minimum = StartingAbilityRules.Minimum(
            character,
            character.Identity.CharacterClass,
            ability);
        var maximum = StartingAbilityRules.Maximum(
            character,
            ability);
        if (ability == Ability.Strength &&
            !increase &&
            character.Progression.ExceptionalStrength > 0)
        {
            character.Progression.ExceptionalStrength--;
        }
        else if (increase)
        {
            var adjusted = current + 1;
            if (adjusted > maximum &&
                ability == Ability.Strength &&
                adjusted > 18 &&
                IsMartial(character) &&
                character.Progression.ExceptionalStrength <
                    StartingAbilityRules.ExceptionalStrengthMaximum(
                        character))
            {
                character.Progression.ExceptionalStrength++;
            }

            current = checked((byte)Math.Min(adjusted, maximum));
        }
        else
        {
            current = checked((byte)Math.Max(current - 1, minimum));
        }

        character.Abilities[ability] =
            character.Abilities[ability].With(_w => { _w.Current = current; });
        derivedStats.Recalculate(character);
        RecalculateEquipment(character);
        if (ability == Ability.Constitution)
        {
            SetMaximumHitPoints(
                character,
                character.MaximumHitPoints);
        }

        return current;
    }

    public void Finalize(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!CanModify(character))
        {
            throw new InvalidOperationException(
                "The character is no longer eligible for modification.");
        }

        derivedStats.Recalculate(character);
        RecalculateEquipment(character);
        CharacterHitPointRules.RecalculateRolledHitPoints(character);
        character.Abilities.CommitCurrentToBase();
        character.Progression.BaseExceptionalStrength =
            character.Progression.ExceptionalStrength;
        character.Runtime.Modified = 1;
    }

    private void RecalculateEquipment(Character character)
    {
        if (baseItems is not null)
        {
            new EquipmentRecalculationService(baseItems).Recalculate(character);
        }
    }

    private static bool IsMartial(Character character) =>
        character.Progression.ClassLevels[2] > 0 ||
        character.Progression.ClassLevels[4] > 0 ||
        character.Progression.ClassLevels[7] > 0;
}
