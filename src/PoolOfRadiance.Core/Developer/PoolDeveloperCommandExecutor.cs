// Developer tool: not present in the Pascal source (see ModernGoldBox.Core.Developer.DeveloperCommand).
// Commands here skip the source's rules on purpose: ability limits by race and class, class item masks, the item and
// carrying limits (they only warn), spell slot counts and training requirements.

using System.Globalization;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Developer;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Items;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Core.Developer;

/// <summary><c>templates [name]</c>: lists the game's own items, which <c>give ... template</c> takes.</summary>
public sealed record PoolListTemplatesCommand(string Filter) : DeveloperCommand;

/// <summary><c>give &lt;who&gt; template &lt;n&gt;</c>: an exact copy of one of those items.</summary>
public sealed record PoolGiveTemplateCommand(string Who, int Template) : DeveloperCommand;

/// <summary>What the console needs from the running game.</summary>
public interface IPoolDeveloperContext
{
    IReadOnlyList<PoolCharacter> Party { get; }

    BaseItemTable BaseItems { get; }

    /// <summary>The items of ITEM1.DAX to ITEM8.DAX; <c>templates</c> numbers them from 1.</summary>
    IReadOnlyList<Item> Templates { get; }

    /// <summary>A readied item was put away: its effect ends.</summary>
    void PutAway(PoolCharacter member, Item item);

    /// <summary>Takes an effect away, running its on-remove handler.</summary>
    void EndEffect(PoolCharacter member, Effect effect);
}

public sealed class PoolDeveloperCommandExecutor(IPoolDeveloperContext game)
{
    // The class and ability tables end here (ClassTables).
    private const sbyte MaximumLevel = 9;
    private const byte MinimumScore = 3;
    private const byte MaximumScore = 18;
    private const int MaximumItems = 16;

    private static readonly string[] ClassNames =
        ["cleric", "druid", "fighter", "paladin", "ranger", "magic-user", "thief", "monk"];

    private static readonly string[] CoinNames = [.. Enum.GetNames<CoinKind>().Select(name => name.ToLowerInvariant())];

    private static readonly DeveloperDialect Dialect = new(ClassNames, 128, MaximumLevel, CoinNames, ushort.MaxValue);

    // Pool of Radiance's effect numbers (POOLVARS.PAS, SpellTable byte +$A).
    private static readonly IReadOnlyDictionary<string, byte> EffectAliases =
        new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
        {
            ["blind"] = 0x21,
            ["curse"] = 0x24,
            ["disease"] = 0x22,
            ["held"] = 0x34,
            ["poison"] = 0x37,
        };

    public static IReadOnlyList<string> Usage { get; } =
    [
        .. DeveloperLineParser.Usage(Dialect),
        "templates [name]             the game's items, by template number",
        "give <who> template <n>      one of those items as the game makes it",
    ];

    private readonly IPoolDeveloperContext game = game ?? throw new ArgumentNullException(nameof(game));

    public DeveloperCommandResult Execute(string line)
    {
        var parsed = Parse(line);
        return parsed.Command is null ? DeveloperCommandResult.Failure(parsed.Error!) : Execute(parsed.Command);
    }

    private static DeveloperParseResult Parse(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length > 0 && tokens[0].Equals("templates", StringComparison.OrdinalIgnoreCase))
        {
            return DeveloperParseResult.Ok(new PoolListTemplatesCommand(string.Join(' ', tokens[1..])));
        }

        if (tokens.Length > 2 && tokens[0].Equals("give", StringComparison.OrdinalIgnoreCase) &&
            tokens[2].Equals("template", StringComparison.OrdinalIgnoreCase))
        {
            return tokens.Length == 4 &&
                int.TryParse(tokens[3], NumberStyles.None, CultureInfo.InvariantCulture, out var template)
                ? DeveloperParseResult.Ok(new PoolGiveTemplateCommand(tokens[1], template))
                : DeveloperParseResult.Fail("Usage: give <who> template <n>  (n from templates)");
        }

        return DeveloperLineParser.Parse(line, Dialect);
    }

    private DeveloperCommandResult Execute(DeveloperCommand command)
    {
        switch (command)
        {
            case DeveloperHelpCommand:
                return DeveloperCommandResult.Info(Usage);
            case DeveloperListPartyCommand:
                return DeveloperCommandResult.Info(ListParty());
            case PoolListTemplatesCommand list:
                return DeveloperCommandResult.Info(ListTemplates(list.Filter));
        }

        var who = command switch
        {
            DeveloperShowCommand c => c.Who,
            DeveloperGiveItemCommand c => c.Who,
            PoolGiveTemplateCommand c => c.Who,
            DeveloperTakeItemCommand c => c.Who,
            DeveloperLearnSpellCommand c => c.Who,
            DeveloperMemorizeSpellCommand c => c.Who,
            DeveloperForgetSpellCommand c => c.Who,
            DeveloperSetAbilityCommand c => c.Who,
            DeveloperSetHitPointsCommand c => c.Who,
            DeveloperSetExperienceCommand c => c.Who,
            DeveloperSetLevelCommand c => c.Who,
            DeveloperSetMoneyCommand c => c.Who,
            DeveloperSetStatusCommand c => c.Who,
            DeveloperHealCommand c => c.Who,
            DeveloperAddEffectCommand c => c.Who,
            DeveloperRemoveEffectCommand c => c.Who,
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };
        if (!DeveloperLookup.TryResolveMembers(game.Party, member => member.Name, who, out var members, out var error))
        {
            return DeveloperCommandResult.Failure(error);
        }

        if (command is DeveloperShowCommand)
        {
            return DeveloperCommandResult.Info(members.SelectMany(Show).ToArray());
        }

        // Validate everything that does not depend on the member before changing anyone.
        byte spell = 0;
        var spellName = command switch
        {
            DeveloperLearnSpellCommand c => c.Spell,
            DeveloperMemorizeSpellCommand c => c.Spell,
            DeveloperForgetSpellCommand c => c.Spell,
            _ => null,
        };
        if (spellName is not null && !TryResolveSpell(spellName, out spell, out error))
        {
            return DeveloperCommandResult.Failure(error);
        }

        byte effect = 0;
        var effectName = command switch
        {
            DeveloperAddEffectCommand c => c.Effect,
            DeveloperRemoveEffectCommand c => c.Effect,
            _ => null,
        };
        if (effectName is not null && !TryResolveEffect(effectName, out effect, out error))
        {
            return DeveloperCommandResult.Failure(error);
        }

        if (command is DeveloperSetAbilityCommand { Value: < MinimumScore or > MaximumScore })
        {
            return DeveloperCommandResult.Failure($"Ability scores must be {MinimumScore} to {MaximumScore}.");
        }

        Item? item = null;
        if (command is DeveloperGiveItemCommand give && !TryBuildItem(give, out item, out error))
        {
            return DeveloperCommandResult.Failure(error);
        }

        if (command is PoolGiveTemplateCommand template)
        {
            if (template.Template < 1 || template.Template > game.Templates.Count)
            {
                return DeveloperCommandResult.Failure($"There is no item template {template.Template}.");
            }

            item = game.Templates[template.Template - 1];
        }

        var lines = new List<string>();
        var changed = false;
        var failed = false;
        foreach (var member in members)
        {
            var (ok, message) = command switch
            {
                DeveloperGiveItemCommand or PoolGiveTemplateCommand => Give(member, item!),
                DeveloperTakeItemCommand c => Take(member, c.Position),
                DeveloperLearnSpellCommand c => Learn(member, spell, c.Known),
                DeveloperMemorizeSpellCommand => Memorize(member, spell),
                DeveloperForgetSpellCommand => Forget(member, spell),
                DeveloperSetAbilityCommand c => SetAbility(member, c),
                DeveloperSetHitPointsCommand c => SetHitPoints(member, c),
                DeveloperSetExperienceCommand c => SetExperience(member, c.Value),
                DeveloperSetLevelCommand c => SetLevel(member, c),
                DeveloperSetMoneyCommand c => SetMoney(member, c),
                DeveloperSetStatusCommand c => SetStatus(member, c.Status),
                DeveloperHealCommand => Heal(member),
                DeveloperAddEffectCommand c => AddEffect(member, effect, c),
                DeveloperRemoveEffectCommand c => RemoveEffect(member, effect, c.All),
                _ => throw new ArgumentOutOfRangeException(nameof(command)),
            };
            lines.Add($"{member.Name}: {message}");
            changed |= ok;
            failed |= !ok;
        }

        return new(!failed, changed, lines);
    }

    private void Recalculate(PoolCharacter member) => PoolCombatValues.Recalculate(member, game.BaseItems);

    // The class statistics only raise the highest level, and leave the first level's spell slots to creation.
    private void RecalculateClasses(PoolCharacter member)
    {
        member.HighestLevel = 0;
        ClassStatistics.Recalculate(member);
        Recalculate(member);
    }

    private static string ItemName(Item item) => PoolItemNames.Build(item, readiedColumn: false, detectMagic: false).Trim();

    // An item of a base type is the first template of that type, preferring the plus asked for.
    private bool TryBuildItem(DeveloperGiveItemCommand command, out Item? item, out string error)
    {
        error = string.Empty;
        var source = game.Templates.Where(template => template.Type == command.Type)
            .OrderBy(template => template.Plus == command.Plus ? 0 : 1)
            .ThenBy(template => template.Cursed)
            .FirstOrDefault();
        item = null;
        if (source is null)
        {
            error = $"No item template has type {command.Type}; see templates.";
            return false;
        }

        if (command.Plus != 0 && source.Plus != command.Plus)
        {
            error = $"No item of type {command.Type} has plus {command.Plus}; see templates.";
            return false;
        }

        item = source.Clone();
        item.UnidentifiedMask = 0;
        item.Cursed = command.Cursed;
        item.Quantity = command.Quantity ?? item.Quantity;
        item.Charges = command.Charges != 0 ? command.Charges : item.Charges;
        item.Effect = command.Effect != 0 ? command.Effect : item.Effect;
        item.Special = command.Special != 0 ? command.Special : item.Special;
        return true;
    }

    private (bool, string) Give(PoolCharacter member, Item item)
    {
        if (member.Items.Count >= byte.MaxValue)
        {
            return (false, "cannot hold more items.");
        }

        var copy = item.Clone();
        copy.Equipped = false;
        member.Items.Add(copy);
        Recalculate(member);
        var message = $"received {ItemName(copy)} (type {copy.Type}).";
        if (member.Items.Count > MaximumItems)
        {
            message += $" Warning: {member.Items.Count} items exceeds the limit of {MaximumItems}.";
        }

        if (PoolInventory.CarriedWeight(member) > PoolInventory.Capacity(member))
        {
            message += " Warning: over carrying capacity.";
        }

        return (true, message);
    }

    private (bool, string) Take(PoolCharacter member, int position)
    {
        if (position > member.Items.Count)
        {
            return (false, $"has only {member.Items.Count} items.");
        }

        var item = member.Items[position - 1];
        var name = ItemName(item);
        if (item.Equipped)
        {
            item.Equipped = false;
            game.PutAway(member, item);
        }

        member.Items.Remove(item);
        Recalculate(member);
        return (true, $"lost {name}.");
    }

    private static (bool, string) Learn(PoolCharacter member, byte spell, bool known)
    {
        member.KnownSpells[spell] = known;
        return (true, known ? $"knows {SpellNames.All[spell]}." : $"no longer knows {SpellNames.All[spell]}.");
    }

    // Memorizes at once, in the first free slot, instead of leaving the spell pending until a rest.
    private static (bool, string) Memorize(PoolCharacter member, byte spell)
    {
        var slot = Array.FindIndex(member.MemorizedSpells, held => held.Spell == 0);
        if (slot < 0)
        {
            return (false, "has no empty memorized-spell slot.");
        }

        member.MemorizedSpells[slot] = new(spell, false);
        return (true, $"memorized {SpellNames.All[spell]}.");
    }

    private static (bool, string) Forget(PoolCharacter member, byte spell)
    {
        var slot = Array.FindIndex(member.MemorizedSpells, held => held.Spell == spell);
        if (slot < 0)
        {
            return (false, $"has no {SpellNames.All[spell]} memorized.");
        }

        member.MemorizedSpells[slot] = default;
        return (true, $"forgot {SpellNames.All[spell]}.");
    }

    private (bool, string) SetAbility(PoolCharacter member, DeveloperSetAbilityCommand command)
    {
        member.Abilities[(int)command.Ability] = command.Value;
        if (command.ExceptionalStrength is { } exceptional)
        {
            member.ExceptionalStrength = exceptional;
        }

        RecalculateClasses(member);
        return (true, $"{command.Ability} {command.Value}.");
    }

    private static (bool, string) SetHitPoints(PoolCharacter member, DeveloperSetHitPointsCommand command)
    {
        if (command.Field == DeveloperHitPointField.Current)
        {
            member.CurrentHitPoints = command.Value;
            return (true, $"HP {command.Value}/{member.MaximumHitPoints}.");
        }

        member.MaximumHitPoints = command.Value;
        member.CurrentHitPoints = Math.Min(member.CurrentHitPoints, command.Value);
        // So a later Constitution adjustment keeps this maximum.
        PoolModification.Finish(member);
        return (true, $"HP {member.CurrentHitPoints}/{command.Value}.");
    }

    private static (bool, string) SetExperience(PoolCharacter member, int value)
    {
        member.Experience = value;
        return (true, $"XP {value}.");
    }

    // Changes only the level: hit points are not rolled and no training happens.
    private (bool, string) SetLevel(PoolCharacter member, DeveloperSetLevelCommand command)
    {
        member.ClassLevels[command.ClassIndex] = (byte)command.Level;
        var spells = (CharacterClass)command.ClassIndex switch
        {
            CharacterClass.Cleric => (Slots: 0, Table: ClassTables.ClericSlots),
            CharacterClass.MagicUser => (Slots: 1, Table: ClassTables.MagicUserSlots),
            _ => (Slots: -1, Table: null),
        };
        if (spells.Table is not null && command.Level <= 1)
        {
            var slots = member.SpellSlots[spells.Slots];
            Array.Clear(slots);
            if (command.Level == 1)
            {
                slots[0] = 1;
                if (spells.Slots == 0)
                {
                    ClassStatistics.AddWisdomBonusSpells(member);
                }
            }
        }

        RecalculateClasses(member);
        return (true, $"{ClassNames[command.ClassIndex]} level {command.Level} (hit points unchanged).");
    }

    private (bool, string) SetMoney(PoolCharacter member, DeveloperSetMoneyCommand command)
    {
        member.Coins[Array.IndexOf(CoinNames, command.Coin)] = (ushort)command.Value;
        Recalculate(member);
        return (true, $"{command.Coin} {command.Value}.");
    }

    private static (bool, string) SetStatus(PoolCharacter member, CreatureStatus status)
    {
        if (status is CreatureStatus.Removed or CreatureStatus.Exploded)
        {
            return (false, $"{status} is not a Pool of Radiance status.");
        }

        member.Status = status;
        return (true, $"status {status}.");
    }

    private static (bool, string) Heal(PoolCharacter member)
    {
        member.CurrentHitPoints = member.MaximumHitPoints;
        member.Status = CreatureStatus.Okay;
        return (true, $"healed to {member.MaximumHitPoints} HP, status Okay.");
    }

    private static byte IdOf(byte number) => (byte)PoolEffectTables.Id(number);

    private static string EffectLabel(byte number)
    {
        var name = PoolEffectList.Name(number);
        return $"{(string.IsNullOrEmpty(name) ? "effect" : name)} #{number}";
    }

    private static (bool, string) AddEffect(PoolCharacter member, byte number, DeveloperAddEffectCommand command)
    {
        var onRemove = command.OnRemove ?? false;
        var id = IdOf(number);
        var first = member.Effects.FindIndex(node => node.Id == id);
        if (first >= 0 && member.Effects[first].Duration > 0)
        {
            member.Effects.RemoveAt(first);
        }

        member.Effects.Add(new Effect(id, command.Duration, command.Strength, (byte)(onRemove ? 1 : 0)));
        return (true,
            $"has {EffectLabel(number)} (duration {command.Duration}, strength {command.Strength}" +
            (onRemove ? ", on-remove)." : ")."));
    }

    private (bool, string) RemoveEffect(PoolCharacter member, byte number, bool all)
    {
        var id = IdOf(number);
        var count = 0;
        while (member.Effects.FirstOrDefault(node => node.Id == id) is { } node)
        {
            var before = member.Effects.Count(other => other.Id == id);
            game.EndEffect(member, node);
            // A handler may put the effect back.
            if (member.Effects.Count(other => other.Id == id) >= before)
            {
                break;
            }

            count++;
            if (!all)
            {
                break;
            }
        }

        return count switch
        {
            0 => (false, member.Effects.Any(node => node.Id == id)
                ? $"keeps {EffectLabel(number)}: its handler puts it back."
                : $"does not have {EffectLabel(number)}."),
            1 => (true, $"lost {EffectLabel(number)}."),
            _ => (true, $"lost {count} copies of {EffectLabel(number)}."),
        };
    }

    private IReadOnlyList<string> ListParty() =>
        game.Party.Count == 0
            ? ["The party is empty."]
            : game.Party
                .Select((member, index) =>
                    $"{index + 1}. {member.Name,-15} {member.Classes,-22} " +
                    $"HP {member.CurrentHitPoints}/{member.MaximumHitPoints} {member.Status}")
                .ToArray();

    private IReadOnlyList<string> ListTemplates(string filter)
    {
        var lines = game.Templates
            .Select((item, index) =>
            {
                var known = item.Clone();
                known.UnidentifiedMask = 0;
                return (Number: index + 1, item.Type, Name: ItemName(known));
            })
            .Where(entry => entry.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .Select(entry => $"{entry.Number,3}. {entry.Name}  (type {entry.Type})")
            .ToArray();
        return lines.Length > 0 ? lines : ["No item template matches."];
    }

    private IReadOnlyList<string> Show(PoolCharacter member)
    {
        var position = game.Party.ToList().IndexOf(member) + 1;
        var lines = new List<string>
        {
            $"{position}. {member.Name}  {member.Race} {member.Classes}  " +
                $"HP {member.CurrentHitPoints}/{member.MaximumHitPoints}  {member.Status}",
        };
        var scores = Enum.GetValues<Ability>().Select(ability =>
            $"{ability.ToString()[..3].ToUpperInvariant()} {member.Score(ability)}" +
            (ability == Ability.Strength && member.ExceptionalStrength > 0
                ? $"/{member.ExceptionalStrength.ToString("00", CultureInfo.InvariantCulture)}"
                : string.Empty));
        lines.Add("   " + string.Join("  ", scores));

        var levels = Enumerable.Range(0, ClassNames.Length)
            .Where(index => member.ClassLevels[index] > 0)
            .Select(index => $"{ClassNames[index]} {member.ClassLevels[index]}");
        lines.Add($"   Levels: {string.Join(", ", levels.DefaultIfEmpty("none"))}  XP {member.Experience}");
        lines.Add($"   Money: {string.Join(", ", CoinNames.Select((coin, kind) => $"{coin} {member.Coins[kind]}"))}");

        lines.Add($"   Items ({member.Items.Count}, weight {PoolInventory.CarriedWeight(member)}):");
        lines.AddRange(member.Items.Select((item, index) =>
            $"     {index + 1,2}. {(item.Equipped ? "[R]" : "   ")} {ItemName(item)}  (type {item.Type})"));

        var known = Enumerable.Range(1, PoolCharacter.SpellCount)
            .Where(spell => member.KnownSpells[spell])
            .Select(spell => SpellLabel((byte)spell));
        lines.Add($"   Known spells: {string.Join(", ", known.DefaultIfEmpty("none"))}");
        var memorized = member.MemorizedSpells
            .Where(held => held.Spell != 0)
            .Select(held => SpellLabel(held.Spell) + (held.Pending ? " (pending)" : string.Empty));
        lines.Add($"   Memorized: {string.Join(", ", memorized.DefaultIfEmpty("none"))}");

        var effects = member.Effects.Select(node =>
            $"{EffectLabel(PoolMagicIds.EffectNumber((ModernGoldBox.Core.Magic.EffectKind)node.Id) ?? 0)} " +
            $"(duration {node.Duration}, strength {node.Strength})");
        lines.Add($"   Effects: {string.Join(", ", effects.DefaultIfEmpty("none"))}");
        return lines;
    }

    private static string SpellLabel(byte spell) =>
        $"{(spell < SpellNames.All.Count ? SpellNames.All[spell] : "spell")} #{spell}";

    private static bool TryResolveSpell(string text, out byte spell, out string error)
    {
        spell = 0;
        error = string.Empty;
        var all = Enumerable.Range(1, PoolCharacter.SpellCount).Select(id => (byte)id);
        if (byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            spell = number;
            error = all.Contains(number) ? string.Empty : $"No spell has id {number}.";
            return error.Length == 0;
        }

        var matches = DeveloperLookup.Match(all, id => SpellNames.All[id], text);
        if (matches.Count == 1)
        {
            spell = matches[0];
            return true;
        }

        error = matches.Count == 0
            ? $"No spell matches '{text}'."
            : $"'{text}' matches several spells; use an id: {string.Join(", ", matches.Take(8).Select(SpellLabel))}";
        return false;
    }

    private static bool TryResolveEffect(string text, out byte number, out string error)
    {
        error = string.Empty;
        if (EffectAliases.TryGetValue(text, out number))
        {
            return true;
        }

        var all = Enumerable.Range(1, byte.MaxValue).Select(id => (byte)id)
            .Where(id => PoolEffectTables.Id(id) != 0);
        if (byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number))
        {
            error = all.Contains(number) ? string.Empty : $"No effect has id {number}.";
            return error.Length == 0;
        }

        var matches = DeveloperLookup.Match(all, id => PoolEffectList.Name(id) ?? string.Empty, text);
        if (matches.Count == 1)
        {
            number = matches[0];
            return true;
        }

        error = matches.Count == 0
            ? $"No effect matches '{text}'."
            : $"'{text}' matches several effects; use an id: {string.Join(", ", matches.Take(8).Select(EffectLabel))}";
        return false;
    }
}
