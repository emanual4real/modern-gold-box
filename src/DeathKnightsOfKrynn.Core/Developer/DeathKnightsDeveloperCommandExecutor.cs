using ModernGoldBox.Core.Items;
// Developer tool: not present in the Pascal source (see Krynn.Core.Developer.DeveloperCommand).
// Commands here skip the source's rules on purpose: ability limits by race
// and class, class item masks, the 16-item and carrying limits (they only
// warn), spell slot counts, and training requirements.

using System.Globalization;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Core.Magic;
using Krynn.Core.Characters;
using Krynn.Core.Developer;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Developer;

namespace DeathKnightsOfKrynn.Core.Developer;

/// <summary>What the console needs from the running game.</summary>
public interface IDeathKnightsDeveloperContext
{
    IReadOnlyList<DeathKnightsCharacter> Party { get; }

    /// <summary>The ITEMS file's table, or null without the game's files.</summary>
    BaseItemTable? BaseItems { get; }

    /// <summary>The items of ITEM0.DAX by template number; null entries are unused numbers.</summary>
    IReadOnlyList<Item?> Templates { get; }

    byte PartyMoveModifier { get; }

    /// <summary>Runs a rule that needs the effect engine on a member, and keeps what it changed.</summary>
    void WithEngine(DeathKnightsCharacter member, Action<EffectEngine, RoundCreature> rule);
}

public sealed class DeathKnightsDeveloperCommandExecutor(IDeathKnightsDeveloperContext game)
{
    private const int MaximumItems = 16;

    // gdconsts.pas (DKK) 1292-1308: name parts "+1".."+5" and "-1".."-3".
    private const byte PlusOneName = 111;
    private const byte MinusOneName = 116;

    private static readonly string[] ClassNames = [.. KrynnNames.Classes.Take(8)];
    private static readonly string[] AbilityNames = ["STR", "INT", "WIS", "DEX", "CON", "CHA"];
    private static readonly string[] CastClassNames = ["cleric", "druid", "other", "mage"];

    // Afflictions, with the on-remove flag the source stores (effhndlr.pas:1221 for poison, magic.pas:2644 for blindness).
    private static readonly IReadOnlyDictionary<string, byte> EffectAliases =
        new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
        {
            ["blind"] = 33,
            ["curse"] = 36,
            ["held"] = 52,
            ["poison"] = 55,
        };

    private readonly IDeathKnightsDeveloperContext game = game ?? throw new ArgumentNullException(nameof(game));

    public DeveloperCommandResult Execute(string line)
    {
        var parsed = DeathKnightsDeveloperCommandParser.Parse(line);
        return parsed.Command is null
            ? DeveloperCommandResult.Failure(parsed.Error!)
            : Execute(parsed.Command);
    }

    public DeveloperCommandResult Execute(DeveloperCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        switch (command)
        {
            case DeveloperHelpCommand:
                return DeveloperCommandResult.Info(DeathKnightsDeveloperCommandParser.Usage);
            case DeveloperListPartyCommand:
                return DeveloperCommandResult.Info(ListParty());
            case DeveloperListTemplatesCommand list:
                return DeveloperCommandResult.Info(ListTemplates(list.Filter));
        }

        var who = command switch
        {
            DeveloperShowCommand c => c.Who,
            DeveloperGiveItemCommand c => c.Who,
            DeveloperGiveTemplateCommand c => c.Who,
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
        if (!DeveloperLookup.TryResolveMembers(game.Party, member => member.Identity.Name, who, out var members, out var error))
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

        Item? item = null;
        if (command is DeveloperGiveItemCommand give && !TryBuildItem(give, out item, out error))
        {
            return DeveloperCommandResult.Failure(error);
        }

        if (command is DeveloperGiveTemplateCommand template)
        {
            item = Template(template.Template);
            if (item is null)
            {
                return DeveloperCommandResult.Failure($"There is no item template {template.Template}.");
            }
        }

        var lines = new List<string>();
        var changed = false;
        var failed = false;
        foreach (var member in members)
        {
            var (ok, message) = command switch
            {
                DeveloperGiveItemCommand or DeveloperGiveTemplateCommand => Give(member, item!),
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
            lines.Add($"{member.Identity.Name}: {message}");
            changed |= ok;
            failed |= !ok;
        }

        return new(!failed, changed, lines);
    }

    private void Recalculate(DeathKnightsCharacter member)
    {
        if (game.BaseItems is { } table)
        {
            CharacterStats.Recalculate(member, table, game.PartyMoveModifier);
        }
        else
        {
            member.ItemCount = (byte)member.Items.Count;
        }
    }

    private Item? Template(int number) =>
        number >= 0 && number < game.Templates.Count ? game.Templates[number] : null;

    private static string ItemName(Item item) => ItemNames.Build(item, inventory: false, detectMagic: false).Trim();

    // An item of a base type is the first template of that type, preferring one with the plus asked for; otherwise a plain one with
    // the plus and its name word added.
    private bool TryBuildItem(DeveloperGiveItemCommand command, out Item? item, out string error)
    {
        error = string.Empty;
        var ofType = game.Templates.OfType<Item>().Where(template => template.Type == command.Type).ToArray();
        var plain = ofType.FirstOrDefault(template => template.Plus == 0 && !template.Cursed);
        var source = command.Plus == 0 ? plain ?? ofType.FirstOrDefault() : plain ?? ofType.FirstOrDefault(t => t.Plus == command.Plus);
        if (source is null)
        {
            item = null;
            error = $"No item template has type {command.Type}{(command.Plus == 0 ? "" : " to build from")}; see templates.";
            return false;
        }

        item = source.Clone();
        if (command.Plus != 0 && source.Plus != command.Plus)
        {
            item.Plus = command.Plus;
            var word = (byte)(command.Plus > 0 ? PlusOneName + command.Plus - 1 : MinusOneName - command.Plus - 1);
            var names = item.NameIds.ToArray();
            // Name ids print from the third to the first, so the plus goes in the last free place after the kind.
            var free = names[1] == 0 ? 1 : 0;
            names[free] = word;
            item.NameIds = names;
        }

        item.UnidentifiedMask = 0;
        item.Cursed = command.Cursed;
        item.Quantity = command.Quantity ?? item.Quantity;
        item.Charges = command.Charges != 0 ? command.Charges : item.Charges;
        item.Effect = command.Effect != 0 ? command.Effect : item.Effect;
        item.Special = command.Special != 0 ? command.Special : item.Special;
        return true;
    }

    private (bool, string) Give(DeathKnightsCharacter member, Item item)
    {
        if (member.Items.Count >= byte.MaxValue)
        {
            return (false, "cannot hold more items.");
        }

        var copy = item.Clone();
        copy.Equipped = false;
        member.Items = [.. member.Items, copy];
        Recalculate(member);
        var message = $"received {ItemName(copy)} (type {copy.Type}).";
        if (member.Items.Count > MaximumItems)
        {
            message += $" Warning: {member.Items.Count} items exceeds the limit of {MaximumItems}.";
        }

        if (member.Encumbrance > CharacterMovement.WeightAllowance(member) + 1500)
        {
            message += " Warning: over carrying capacity.";
        }

        return (true, message);
    }

    private (bool, string) Take(DeathKnightsCharacter member, int position)
    {
        if (position > member.Items.Count)
        {
            return (false, $"has only {member.Items.Count} items.");
        }

        var item = member.Items[position - 1];
        var name = ItemName(item);
        if (item.Equipped)
        {
            // Readied items grant effects and ability changes, which unreadying takes back.
            item.Equipped = false;
            game.WithEngine(member, (engine, creature) => engine.ToggleItemEffect(creature, item, equipping: false));
        }

        member.Items = member.Items.Where(other => !ReferenceEquals(other, item)).ToArray();
        Recalculate(member);
        return (true, $"lost {name}.");
    }

    private static SpellBlock SpellsOf(DeathKnightsCharacter member) =>
        member.Spells ??= new SpellBlock(
            [],
            new byte[SpellBlock.SpellCount],
            Enumerable.Range(0, SpellBlock.SpellClassCount).Select(_ => (IReadOnlyList<byte>)new byte[SpellBlock.SpellLevelCount]).ToArray());

    private static (bool, string) Learn(DeathKnightsCharacter member, byte spell, bool known)
    {
        var block = SpellsOf(member);
        var list = block.Known.ToArray();
        list[spell - 1] = known ? (byte)1 : (byte)0;
        block.Known = list;
        return (true, known ? $"knows {SpellNames.Get(spell)}." : $"no longer knows {SpellNames.Get(spell)}.");
    }

    // Memorizes at once, in the first free slot, instead of leaving the spell pending until a rest.
    private static (bool, string) Memorize(DeathKnightsCharacter member, byte spell)
    {
        var block = SpellsOf(member);
        var used = block.Memorized.Select(entry => entry.Slot).ToHashSet();
        var slot = Enumerable.Range(0, SpellBlock.MemorizedSlotCount).FirstOrDefault(index => !used.Contains(index), -1);
        if (slot < 0)
        {
            return (false, "has no empty memorized-spell slot.");
        }

        block.Memorized = [.. block.Memorized, new MemorizedSpell(slot, spell, false)];
        CampRules.SortMemorizedSpells(member);
        return (true, $"memorized {SpellNames.Get(spell)}.");
    }

    private static (bool, string) Forget(DeathKnightsCharacter member, byte spell)
    {
        var entry = member.Spells?.Memorized.FirstOrDefault(memorized => memorized.Spell == spell);
        if (entry is null)
        {
            return (false, $"has no {SpellNames.Get(spell)} memorized.");
        }

        member.Spells!.Memorized = member.Spells.Memorized.Where(other => !ReferenceEquals(other, entry)).ToArray();
        return (true, $"forgot {SpellNames.Get(spell)}.");
    }

    private (bool, string) SetAbility(DeathKnightsCharacter member, DeveloperSetAbilityCommand command)
    {
        var index = (int)command.Ability;
        member.Abilities[index].Base = command.Value;
        member.Abilities[index].Current = command.Value;
        if (command.ExceptionalStrength is { } exceptional)
        {
            member.BaseExceptionalStrength = exceptional;
            member.ExceptionalStrength = exceptional;
        }

        // Current values follow from the base, the readied items and the effects.
        game.WithEngine(member, (engine, creature) => engine.RecalcAbility(creature, index));
        ClassCalculator.RecalcClassStats(member, game.BaseItems);
        Recalculate(member);
        return (true, $"{AbilityNames[index]} base {command.Value}, current {member.Abilities[index].Current}.");
    }

    private static (bool, string) SetHitPoints(DeathKnightsCharacter member, DeveloperSetHitPointsCommand command)
    {
        var hitPoints = member.HitPoints;
        if (command.Field == DeveloperHitPointField.Current)
        {
            hitPoints.Current = command.Value;
            return (true, command.Value > hitPoints.Maximum
                ? $"HP {command.Value} (above maximum {hitPoints.Maximum})."
                : $"HP {command.Value}/{hitPoints.Maximum}.");
        }

        hitPoints.Maximum = command.Value;
        hitPoints.Current = Math.Min(hitPoints.Current, command.Value);
        // So a later Constitution recalculation keeps this maximum.
        CharacterModification.SetBaseHitPoints(member);
        return (true, $"HP {hitPoints.Current}/{command.Value}.");
    }

    private static (bool, string) SetExperience(DeathKnightsCharacter member, int value)
    {
        member.Progression.Experience = value;
        return (true, $"XP {value}.");
    }

    // Changes only the level: hit points are not rolled and no training happens.
    private (bool, string) SetLevel(DeathKnightsCharacter member, DeveloperSetLevelCommand command)
    {
        var levels = member.Progression.ClassLevels.ToArray();
        levels[command.ClassIndex] = command.Level;
        member.Progression.ClassLevels = levels;
        // A class that casts needs somewhere to keep its spells.
        if (command.Level > 0)
        {
            SpellsOf(member);
        }

        ClassCalculator.RecalcClassStats(member, game.BaseItems);
        Recalculate(member);
        return (true, $"{ClassNames[command.ClassIndex]} level {command.Level} (hit points unchanged).");
    }

    private (bool, string) SetMoney(DeathKnightsCharacter member, DeveloperSetMoneyCommand command)
    {
        var amount = (ushort)command.Value;
        switch (command.Coin)
        {
            case "steel":
                member.Money.Steel = amount;
                break;
            case "gems":
                member.Money.Gems = amount;
                break;
            default:
                member.Money.Jewelry = amount;
                break;
        }

        Recalculate(member);
        return (true, $"{command.Coin} {command.Value}.");
    }

    private static (bool, string) SetStatus(DeathKnightsCharacter member, CreatureStatus status)
    {
        if (status is CreatureStatus.Removed or CreatureStatus.Exploded)
        {
            return (false, $"{status} is not a Death Knights of Krynn status.");
        }

        member.Status = status;
        member.Enabled = status is CreatureStatus.Okay or CreatureStatus.Animated;
        return (true, $"status {status}.");
    }

    private static (bool, string) Heal(DeathKnightsCharacter member)
    {
        member.HitPoints.Current = member.HitPoints.Maximum;
        member.Status = CreatureStatus.Okay;
        member.Enabled = true;
        return (true, $"healed to {member.HitPoints.Maximum} HP, status Okay.");
    }

    private static string EffectLabel(byte effect)
    {
        var name = DeathKnightsEffectNames.Get(effect);
        return $"{(name.Length > 0 ? name : "effect")} #{effect}";
    }

    // As FxEngine.AddEffectWithMessage: a timed first copy is replaced, then the node is appended without calling its handler.
    private static (bool, string) AddEffect(DeathKnightsCharacter member, byte effect, DeveloperAddEffectCommand command)
    {
        var onRemove = command.OnRemove ?? false;
        var effects = member.Effects.ToList();
        var first = effects.FindIndex(node => node.Id == effect);
        if (first >= 0 && effects[first].Duration > 0)
        {
            effects.RemoveAt(first);
        }

        effects.Add(new Effect(effect, command.Duration, command.Strength, (byte)(onRemove ? 1 : 0)));
        member.Effects = effects;
        return (true,
            $"has {EffectLabel(effect)} (duration {command.Duration}, strength {command.Strength}" +
            (onRemove ? ", on-remove)." : ")."));
    }

    // The engine's RemoveEffect runs the node's on-remove handler.
    private (bool, string) RemoveEffect(DeathKnightsCharacter member, byte effect, bool all)
    {
        var count = 0;
        while (member.Effects.Any(node => node.Id == effect))
        {
            var before = member.Effects.Count(node => node.Id == effect);
            game.WithEngine(member, (engine, creature) => engine.RemoveEffect(creature, effect));
            // A handler may put the effect back (constitution regeneration does).
            if (member.Effects.Count(node => node.Id == effect) >= before)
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
            0 => (false, member.Effects.Any(node => node.Id == effect)
                ? $"keeps {EffectLabel(effect)}: its handler puts it back."
                : $"does not have {EffectLabel(effect)}."),
            1 => (true, $"lost {EffectLabel(effect)}."),
            _ => (true, $"lost {count} copies of {EffectLabel(effect)}."),
        };
    }

    private IReadOnlyList<string> ListParty() =>
        game.Party.Count == 0
            ? ["The party is empty."]
            : game.Party
                .Select((member, index) =>
                    $"{index + 1}. {member.Identity.Name,-15} {member.Identity.CharacterClass,-18} " +
                    $"HP {member.HitPoints.Current}/{member.HitPoints.Maximum} {member.Status}")
                .ToArray();

    private IReadOnlyList<string> ListTemplates(string filter)
    {
        var lines = game.Templates
            .Select((item, number) => (item, number))
            .Where(entry => entry.item is not null)
            .Select(entry => (entry.number, item: entry.item!, name: ItemName(FullyKnown(entry.item!))))
            .Where(entry => entry.name.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .Select(entry => $"{entry.number,3}. {entry.name}  (type {entry.item.Type})")
            .ToArray();
        return lines.Length > 0 ? lines : ["No item template matches."];

        static Item FullyKnown(Item item)
        {
            var copy = item.Clone();
            copy.UnidentifiedMask = 0;
            return copy;
        }
    }

    private IReadOnlyList<string> Show(DeathKnightsCharacter member)
    {
        var lines = new List<string>();
        var position = game.Party.ToList().IndexOf(member) + 1;
        var identity = member.Identity;
        lines.Add($"{position}. {identity.Name}  {identity.Race} {identity.CharacterClass}  " +
            $"HP {member.HitPoints.Current}/{member.HitPoints.Maximum}  {member.Status}");

        var scores = member.Abilities.Take(AbilityNames.Length).Select((score, index) =>
        {
            var text = $"{AbilityNames[index]} {score.Current}";
            if (index == 0 && member.ExceptionalStrength > 0)
            {
                text += $"/{member.ExceptionalStrength.ToString("00", CultureInfo.InvariantCulture)}";
            }

            return score.Base == score.Current ? text : $"{text} (base {score.Base})";
        });
        lines.Add("   " + string.Join("  ", scores));

        var levels = Enumerable.Range(0, ClassNames.Length)
            .Where(index => member.Progression.ClassLevels[index] > 0)
            .Select(index => $"{ClassNames[index]} {member.Progression.ClassLevels[index]}");
        lines.Add($"   Levels: {string.Join(", ", levels.DefaultIfEmpty("none"))}  XP {member.Progression.Experience}");
        lines.Add($"   Money: steel {member.Money.Steel}, gems {member.Money.Gems}, jewelry {member.Money.Jewelry}");

        lines.Add($"   Items ({member.Items.Count}, encumbrance {member.Encumbrance}):");
        lines.AddRange(member.Items.Select((item, index) =>
            $"     {index + 1,2}. {(item.Equipped ? "[R]" : "   ")} {ItemName(item)}  (type {item.Type})"));

        var known = (member.Spells?.Known ?? [])
            .Select((flag, index) => (flag, spell: (byte)(index + 1)))
            .Where(entry => entry.flag != 0)
            .Select(entry => SpellLabel(entry.spell));
        lines.Add($"   Known spells: {string.Join(", ", known.DefaultIfEmpty("none"))}");

        var memorized = (member.Spells?.Memorized ?? [])
            .OrderBy(entry => entry.Slot)
            .Select(entry => SpellLabel(entry.Spell) + (entry.Pending ? " (pending)" : string.Empty));
        lines.Add($"   Memorized: {string.Join(", ", memorized.DefaultIfEmpty("none"))}");

        var effects = member.Effects.Select(effect =>
            $"{EffectLabel(effect.Id)} (duration {effect.Duration}, strength {effect.Strength})");
        lines.Add($"   Effects: {string.Join(", ", effects.DefaultIfEmpty("none"))}");
        return lines;
    }

    private static string SpellLabel(byte spell)
    {
        var name = SpellNames.Get(spell);
        return $"{(name.Length > 0 ? name : "spell")} #{spell}";
    }

    private static bool TryResolveSpell(string text, out byte spell, out string error)
    {
        spell = 0;
        error = string.Empty;
        var named = Enumerable.Range(1, SpellBlock.SpellCount).Select(id => (byte)id).Where(id => SpellNames.Get(id).Length > 0);
        if (byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            spell = number;
            error = named.Contains(number) ? string.Empty : $"No spell has id {number}.";
            return error.Length == 0;
        }

        var matches = DeveloperLookup.Match(named, SpellNames.Get, text);
        switch (matches.Count)
        {
            case 0:
                error = $"No spell matches '{text}'.";
                return false;
            case 1:
                spell = matches[0];
                return true;
            default:
                error = $"'{text}' matches several spells; use an id: " +
                    string.Join(", ", matches.Take(8).Select(DescribeSpell));
                return false;
        }

        static string DescribeSpell(byte id)
        {
            var row = SpellTable.Get(id);
            var about = row is { CastClass: >= 0 and < 4 } known ? $" ({CastClassNames[known.CastClass]} {known.Level})" : "";
            return SpellLabel(id) + about;
        }
    }

    private static bool TryResolveEffect(string text, out byte effect, out string error)
    {
        error = string.Empty;
        if (byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out effect))
        {
            error = effect == 0 ? "Effect id must be 1 to 255." : string.Empty;
            return effect != 0;
        }

        if (EffectAliases.TryGetValue(text, out effect))
        {
            return true;
        }

        var named = Enumerable.Range(1, DeathKnightsEffectNames.Count).Select(id => (byte)id)
            .Where(id => DeathKnightsEffectNames.Get(id).Length > 0);
        var matches = DeveloperLookup.Match(named, DeathKnightsEffectNames.Get, text);
        switch (matches.Count)
        {
            case 0:
                error = $"No effect matches '{text}'.";
                return false;
            case 1:
                effect = matches[0];
                return true;
            default:
                error = $"'{text}' matches several effects; use an id: " +
                    string.Join(", ", matches.Take(8).Select(EffectLabel));
                return false;
        }
    }
}
