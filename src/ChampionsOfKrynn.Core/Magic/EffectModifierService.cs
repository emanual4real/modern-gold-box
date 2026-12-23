using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class EffectModifierService
{
    public int GetModifier(
        Character character,
        EffectModifierKind kind,
        int? saveType = null,
        Character? opposingCharacter = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        IEnumerable<ActiveEffect> effects = kind is EffectModifierKind.AttackRoll or
            EffectModifierKind.FrontArmorClass or EffectModifierKind.RearArmorClass or
            EffectModifierKind.SavingThrow or EffectModifierKind.FireSave or
            EffectModifierKind.ColdSave
            ? character.Effects.DistinctBy(effect => effect.Id)
            : character.Effects;
        return effects.Sum(effect =>
            GetModifier(effect.Id, kind, character, saveType, opposingCharacter, null));
    }

    /// <param name="node">
    /// The node TriggerEffect passes the handler (fxengine.pas:341): the
    /// character's own first node, or an aura carrier's
    /// (<see cref="Character.FindTriggerNode"/>). Null reads the
    /// character's own first node. Only Prayer (49) reads it.
    /// </param>
    public int GetEffectModifier(
        Character character,
        EffectId effect,
        EffectModifierKind kind,
        int? saveType = null,
        Character? opposingCharacter = null,
        ActiveEffect? node = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        return GetModifier(
            effect,
            kind,
            character,
            saveType,
            opposingCharacter,
            node);
    }

    private static int GetModifier(
        EffectId effect,
        EffectModifierKind kind,
        Character character,
        int? saveType,
        Character? opposingCharacter,
        ActiveEffect? node) =>
        effect.ChampionsNumber switch
        {
            1 when kind == EffectModifierKind.AttackRoll => 1,
            2 when kind == EffectModifierKind.AttackRoll => -1,
            33 when kind == EffectModifierKind.AttackRoll => -4,
            33 when kind is EffectModifierKind.FrontArmorClass or
                EffectModifierKind.RearArmorClass => 4,
            33 when kind == EffectModifierKind.SavingThrow => -4,
            36 when kind == EffectModifierKind.AttackRoll => -4,
            36 when kind == EffectModifierKind.SavingThrow => -4,
            26 when kind == EffectModifierKind.AttackRoll &&
                opposingCharacter is not null &&
                (opposingCharacter.Identity.CharacterType & 0x80) != 0 => 1,
            17 when kind == EffectModifierKind.SavingThrow => 1,
            // effhndlr.pas:1296-1305 EffPrayer: on the prayer's side
            // AddRollBonus (lines 746-750) adds 1 to gAttackRoll and
            // saveRoll, the per-roll globals; otherwise it takes 1 from each.
            // The side is the handler node's strength bit $10, so an aura
            // node from a carrier (fxengine.pas:322-338) gives its side.
            49 when kind == EffectModifierKind.AttackRoll =>
                PrayerSideMatches(character, node) ? 1 : -1,
            49 when kind == EffectModifierKind.SavingThrow =>
                PrayerSideMatches(character, node) ? 1 : -1,
            57 when kind == EffectModifierKind.AttackRoll => 2,
            57 when kind is EffectModifierKind.FrontArmorClass or
                EffectModifierKind.RearArmorClass => -2,
            75 when kind == EffectModifierKind.AttackRoll &&
                opposingCharacter is not null &&
                (opposingCharacter.Runtime.TargetFlags & 0x01) != 0 => 2,
            94 when kind == EffectModifierKind.SavingThrow &&
                saveType is 0 or 2 or 4 =>
                ConstitutionSaveBonus(character),
            8 when kind == EffectModifierKind.SavingThrow &&
                opposingCharacter is not null &&
                opposingCharacter.Identity.Alignment is 2 or 5 or 8 => 2,
            45 when kind == EffectModifierKind.SavingThrow &&
                opposingCharacter is not null &&
                opposingCharacter.Identity.Alignment is 2 or 5 or 8 => 2,
            9 when kind == EffectModifierKind.SavingThrow &&
                opposingCharacter is not null &&
                opposingCharacter.Identity.Alignment is 0 or 3 or 6 => 2,
            46 when kind == EffectModifierKind.SavingThrow &&
                opposingCharacter is not null &&
                opposingCharacter.Identity.Alignment is 0 or 3 or 6 => 2,
            118 when kind == EffectModifierKind.AttackRoll => -2,
            119 when kind == EffectModifierKind.AttackRoll => -1,
            10 when kind == EffectModifierKind.ColdDamage => -999,
            20 when kind == EffectModifierKind.FireDamage => -999,
            10 when kind == EffectModifierKind.ColdSave => 3,
            20 when kind == EffectModifierKind.FireSave => 3,
            50 when kind == EffectModifierKind.FireDamage => 999,
            50 when kind == EffectModifierKind.ColdSave => 2,
            54 when kind == EffectModifierKind.ColdDamage => 999,
            54 when kind == EffectModifierKind.FireSave => 2,
            61 when kind == EffectModifierKind.FireDamage => -999,
            61 when kind == EffectModifierKind.FireSave => 4,
            _ => 0,
        };

    public int ModifyRingFireDamage(
        Character character,
        int damage,
        int diceCount,
        byte elementMask)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        if (!character.HasEffect(new(EffectKind.RingOfFireResistance)) ||
            (elementMask & 0x01) == 0)
        {
            return damage;
        }

        damage -= diceCount * 2;
        return damage < diceCount ? diceCount : damage;
    }

    public int ModifyBreathDamage(
        Character character,
        int damage,
        byte elementMask)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        return character.HasEffect(KnownEffectIds.ImmuneBreath) &&
            (elementMask & 0x20) != 0
            ? 0
            : damage;
    }

    /// <remarks>
    /// PORT DEFECT (fxengine.pas:394-397, 464-466): this summary walks every
    /// node in effect-list order, so a duplicate resistance halves twice
    /// and the order is the list's, not condition 6's or 20's. No combat
    /// or ECL path calls it: condition 6 is
    /// <see cref="ChampionsOfKrynn.Core.Combat.CombatIncomingDamageEffectService"/>
    /// (source order, first node per ID) and condition 20 is
    /// <see cref="ElementVulnerabilityService"/>.
    /// </remarks>
    public int ModifyDamage(
        Character character,
        int damage,
        int diceCount,
        DamageElement element,
        bool saved)
    {
        if (element == DamageElement.Cold &&
            character.HasEffect(KnownEffectIds.ImmuneCold))
        {
            return 0;
        }
        var modifierKind = element switch
        {
            DamageElement.Fire => EffectModifierKind.FireDamage,
            DamageElement.Cold => EffectModifierKind.ColdDamage,
            _ => (EffectModifierKind?)null,
        };
        if (modifierKind is null)
        {
            return damage;
        }

        foreach (var effect in character.Effects)
        {
            if (effect.Id == KnownEffectIds.FireVulnerable ||
                effect.Id == KnownEffectIds.ColdVulnerable)
            {
                continue;
            }

            var modifier = GetModifier(effect.Id, modifierKind.Value, character, null, null, null);
            if (modifier < 0)
            {
                damage = effect.Id.ChampionsNumber == 61
                    ? Math.Max(diceCount, damage - diceCount * 2)
                    : damage / 2;
            }
        }

        return new ElementVulnerabilityService().Apply(
            character,
            damage,
            element,
            saved);
    }

    public int ModifyWeaponDamage(
        Character character,
        int damage,
        Character? defender = null,
        int? dragonSlayerReplacement = null,
        int? setAttackReplacement = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        // GDVars.currentDamage is a Byte (gdvars.pas:396), so every
        // condition-4 handler (fxengine.pas:387-391) stores a wrapped value
        // the next handler reads.
        damage = unchecked((byte)damage);
        if (setAttackReplacement is { } setReplacement &&
            character.HasEffect(KnownEffectIds.SetAttackDamage))
        {
            damage = unchecked((byte)setReplacement);
        }

        if (character.HasEffect(KnownEffectIds.Enfeebled))
        {
            // effhndlr.pas:1016-1018 subtracts (damage shr 1) shr 1 from
            // the Byte, which cannot go below zero.
            damage -= (damage >> 1) >> 1;
        }

        if (dragonSlayerReplacement is { } replacement &&
            character.HasEffect(KnownEffectIds.DragonSlayer) &&
            defender is not null &&
            (defender.Runtime.TargetFlags & 0x01) != 0)
        {
            damage = unchecked((byte)replacement);
        }

        if (defender is not null &&
            character.HasEffect(KnownEffectIds.RangerDamageBonus) &&
            (defender.Identity.CharacterType & 0x08) != 0)
        {
            // effhndlr.pas:1982-1986 adds the ranger class level.
            damage = unchecked((byte)(damage +
                character.Progression.ClassLevels[(int)CharacterClass.Ranger]));
        }

        if (defender is not null &&
            character.HasEffect(KnownEffectIds.Dragonlance) &&
            (defender.Runtime.TargetFlags & 0x01) != 0)
        {
            // effhndlr.pas:2067-2071 replaces damage with wielder current HP.
            damage = unchecked((byte)character.CurrentHitPoints);
        }

        if (defender is not null &&
            character.HasEffect(KnownEffectIds.TypeDamageBonus) &&
            (defender.Identity.CharacterType & 0x20) != 0)
        {
            // effhndlr.pas:2076-2080 adds 3 to the damage.
            damage = unchecked((byte)(damage + 3));
        }

        if (defender is not null &&
            character.HasEffect(KnownEffectIds.Disruption) &&
            (defender.Identity.CharacterType & 0x02) != 0 &&
            defender.Runtime.LevelUndead == 0)
        {
            // effhndlr.pas:2086-2093 doubles damage for level-zero undead.
            damage = unchecked((byte)(damage * 2));
        }

        return damage;
    }

    public int? GetSetAttackDamageReplacement(
        Character character,
        bool melee,
        int meleeRoll,
        int rangedRoll,
        int itemPlus)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!character.HasEffect(KnownEffectIds.SetAttackDamage))
        {
            return null;
        }

        return melee
            ? checked(meleeRoll +
                CharacterCombatAdjustments.StrengthDamage(character) +
                2 +
                itemPlus)
            : checked(rangedRoll + 1 + itemPlus);
    }

    public int ModifyDefenderWeaponDamage(
        Character defender,
        int damage,
        byte defenseFlags)
    {
        ArgumentNullException.ThrowIfNull(defender);
        ArgumentOutOfRangeException.ThrowIfNegative(damage);
        if (defender.HasEffect(KnownEffectIds.HalfPierceBash) &&
            (defenseFlags & 0x81) != 0)
        {
            damage >>= 1;
        }

        if (defender.HasEffect(KnownEffectIds.HalfSlashPierce) &&
            (defenseFlags == 0 || (defenseFlags & 0x01) != 0))
        {
            damage >>= 1;
        }

        return damage;
    }

    public int ModifyRate(Character character, int rate, EffectModifierKind kind)
        => new RateEffectService().Apply(character, rate, kind);

    public int GetElementalSaveModifier(Character character, DamageElement element) =>
        element switch
        {
            DamageElement.Fire => GetModifier(
                character,
                EffectModifierKind.FireSave),
            DamageElement.Cold => GetModifier(
                character,
                EffectModifierKind.ColdSave),
            _ => 0,
        };

    private static bool PrayerSideMatches(
        Character character,
        ActiveEffect? node)
    {
        var prayer = node ??
            character.Effects.FirstOrDefault(effect => effect.Id.ChampionsNumber == 49);
        return prayer is not null &&
            character.Runtime.Hostile == ((prayer.Strength & 0x10) >> 4);
    }

    private static int ConstitutionSaveBonus(Character character) =>
        character.Abilities[Ability.Constitution].Current switch
        {
            >= 4 and <= 6 => 1,
            >= 7 and <= 10 => 2,
            >= 11 and <= 13 => 3,
            >= 14 and <= 17 => 4,
            >= 18 and <= 20 => 5,
            // SOURCE DEFECT: effhndlr.pas:1907-1919 EffConSpellSave leaves
            // the local `bonus` uninitialized (case has no else) when
            // Constitution is below 4 or above 20. C# requires a defined
            // value, so this returns 0.
            _ => 0,
        };
}
