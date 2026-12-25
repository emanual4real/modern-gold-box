using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclDamageService
{
    private readonly IRandom random;
    private readonly SavingThrowService savingThrows;
    private readonly CombatAttackCommand attack;

    public EclDamageService(IRandom random)
    {
        this.random =
            random ?? throw new ArgumentNullException(nameof(random));
        savingThrows = new(random);
        attack = new(random);
    }

    public IReadOnlyList<EclDamageApplication> Apply(
        Party party,
        IReadOnlyList<ushort> values)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != 5)
        {
            throw new ArgumentException(
                "ECL DAMAGE requires five values.",
                nameof(values));
        }
        if (party.Members.Count == 0)
        {
            return [];
        }
        var attackFlags = RequireByte(
            values[0]);
        var diceCount = RequireByte(
            values[1]);
        var diceSides = RequireByte(
            values[2]);
        var bonus = RequireByte(
            values[3]);
        var saveFlags = RequireByte(
            values[4]);
        var results =
            new List<EclDamageApplication>();
        var damage = RollDamage(
            diceCount,
            diceSides,
            bonus);
        var savedCurrent =
            party.Current ?? party.Members[0];
        var targetIndex = (attackFlags & 0x40) != 0
            ? 0
            : random.Next(1, party.Members.Count) - 1;

        if ((attackFlags & 0x80) != 0)
        {
            var saveType =
                saveFlags & 0x07;
            var saveModifier =
                attackFlags & 0x1F;
            if ((attackFlags & 0x40) != 0)
            {
                foreach (var member in party.Members)
                {
                    ApplySaveDamage(
                        member,
                        damage,
                        saveType,
                        saveModifier,
                        savedCurrent,
                        skipSaves:
                            (attackFlags & 0x20) != 0,
                        damageOnSave:
                            (attackFlags & 0x10) != 0,
                        results);
                }
            }
            else if ((saveFlags & 0x80) != 0)
            {
                if (saveType == 0)
                {
                    ApplyDamage(
                        savedCurrent,
                        damage,
                        saved: false,
                        hit: true,
                        results);
                }
                else
                {
                    ApplySaveDamage(
                        savedCurrent,
                        damage,
                        saveType - 1,
                        saveModifier,
                        savedCurrent,
                        skipSaves: false,
                        damageOnSave:
                            (attackFlags & 0x10) != 0,
                        results);
                }
            }
            else
            {
                var target = party.Members[targetIndex];
                ApplySaveDamage(
                    target,
                    damage,
                    saveType,
                    saveModifier,
                    savedCurrent,
                    skipSaves: false,
                    damageOnSave:
                        (attackFlags & 0x10) != 0,
                    results);
            }
        }
        else
        {
            for (var attempt = 0;
                 attempt < attackFlags;
                 attempt++)
            {
                var target =
                    party.Members[
                        random.Next(
                            1,
                            party.Members.Count) -
                        1];
                var combatant = new CombatantState(
                    target,
                    CombatSide.Player,
                    new(0, 0),
                    isPartyMember: true);
                var hit = attack.RollNoAttacker(
                    combatant,
                    saveFlags);
                ApplyDamage(
                    target,
                    damage,
                    saved: false,
                    hit,
                    results);
                damage = RollDamage(
                    diceCount,
                    diceSides,
                    bonus);
            }
        }
        return results;
    }

    private void ApplySaveDamage(
        Character target,
        int damage,
        int saveType,
        int modifier,
        Character current,
        bool skipSaves,
        bool damageOnSave,
        List<EclDamageApplication> results)
    {
        // eclvm.pas:1528, 1535 and 1541: RollSavingThrow reads curChar, the
        // party's current character, as the opposing creature for effects
        // 8/9/45/46 (effhndlr.pas:809-825).
        var saved = !skipSaves &&
            savingThrows.Roll(
                target,
                saveType,
                modifier,
                current).Saved;
        ApplyDamage(
            target,
            damage,
            saved,
            hit: !saved || damageOnSave,
            results);
    }

    private static void ApplyDamage(
        Character target,
        int damage,
        bool saved,
        bool hit,
        List<EclDamageApplication> results)
    {
        var applied = 0;
        string? message = null;
        if (hit)
        {
            if (target.Status != CreatureStatus.Dead)
            {
                message = target.CurrentHitPoints + 10 < damage
                    ? $"{target.Identity.Name} dies."
                    : $"{target.Identity.Name} is hit FOR {damage} points of Damage.";
            }
            var combatant =
                new CombatantState(
                    target,
                    CombatSide.Player,
                    new(0, 0),
                    isPartyMember: true);
            applied =
                CombatDamageService.Apply(
                    combatant,
                    damage).Applied;
        }
        results.Add(
            new(
                target.Identity.Id,
                damage,
                applied,
                saved,
                hit,
                message));
    }

    private int RollDamage(
        byte count,
        byte sides,
        byte bonus)
    {
        var rolled = 0;
        for (var die = 0;
             die < count;
             die++)
        {
            rolled += sides == 0
                ? 0
                : random.Next(
                    1,
                    sides);
        }
        return rolled + bonus;
    }

    private static byte RequireByte(
        ushort value) =>
        value <= byte.MaxValue
            ? (byte)value
            : throw new InvalidOperationException(
                $"ECL DAMAGE value {value} is not a byte.");
}
