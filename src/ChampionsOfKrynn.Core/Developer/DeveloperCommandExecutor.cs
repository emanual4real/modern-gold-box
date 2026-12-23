using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
// Developer tool: not present in the Pascal source (see DeveloperCommand.cs).
// Commands here skip the source's rules on purpose: ability limits by race
// and class, class item masks, the 16-item and carrying limits (they only
// warn), spell slot counts, and training requirements.

using System.Globalization;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Developer;

public sealed class DeveloperCommandExecutor
{
    private const int MaximumItems = 16;
    private static readonly string[] ClassNames = [.. KrynnNames.Classes.Take(8)];
    private static readonly string[] AbilityNames =
        ["STR", "INT", "WIS", "DEX", "CON", "CHA"];

    private readonly BaseItemCatalog baseItems;
    private readonly EquipmentRecalculationService equipment;
    private readonly ItemInventoryService inventory;
    private readonly AbilityRecalculationService abilities = new();
    private readonly CharacterDerivedStatCalculator derivedStats;
    private readonly Func<Item, string> itemName;

    /// <param name="itemName">Display name for an item; the formats layer
    /// passes ItemDisplayNameService.Format. Defaults to the type and plus.</param>
    public DeveloperCommandExecutor(
        BaseItemCatalog baseItems,
        CharacterDerivedStatCalculator? derivedStats = null,
        Func<Item, string>? itemName = null)
    {
        this.baseItems = baseItems ??
            throw new ArgumentNullException(nameof(baseItems));
        equipment = new(baseItems);
        inventory = new(new CharacterInventoryCalculator(baseItems));
        this.derivedStats = derivedStats ?? new();
        this.itemName = itemName ?? DefaultItemName;
    }

    public DeveloperCommandResult Execute(Party party, string line)
    {
        ArgumentNullException.ThrowIfNull(party);
        var parsed = DeveloperCommandParser.Parse(line);
        return parsed.Command is null
            ? DeveloperCommandResult.Failure(parsed.Error!)
            : Execute(party, parsed.Command);
    }

    public DeveloperCommandResult Execute(Party party, DeveloperCommand command)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(command);
        switch (command)
        {
            case DeveloperHelpCommand:
                return DeveloperCommandResult.Info(DeveloperCommandParser.Usage);
            case DeveloperListPartyCommand:
                return DeveloperCommandResult.Info(ListParty(party));
        }

        var who = command switch
        {
            DeveloperShowCommand c => c.Who,
            DeveloperGiveItemCommand c => c.Who,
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
        if (!TryResolveMembers(party, who, out var members, out var error))
        {
            return DeveloperCommandResult.Failure(error);
        }

        if (command is DeveloperShowCommand)
        {
            return DeveloperCommandResult.Info(
                members.SelectMany(member => Show(party, member)).ToArray());
        }

        // Validate everything that does not depend on the member before
        // changing anyone, so a bad argument leaves the party untouched.
        SpellDefinition? spell = null;
        var spellName = command switch
        {
            DeveloperLearnSpellCommand c => c.Spell,
            DeveloperMemorizeSpellCommand c => c.Spell,
            DeveloperForgetSpellCommand c => c.Spell,
            _ => null,
        };
        if (spellName is not null &&
            !TryResolveSpell(spellName, out spell, out error))
        {
            return DeveloperCommandResult.Failure(error);
        }

        if (command is DeveloperGiveItemCommand give &&
            !baseItems.TryGet(give.Type, out _))
        {
            return DeveloperCommandResult.Failure(
                $"Item type {give.Type.Value} has no base-item definition.");
        }

        DeveloperEffect? effect = null;
        var effectName = command switch
        {
            DeveloperAddEffectCommand c => c.Effect,
            DeveloperRemoveEffectCommand c => c.Effect,
            _ => null,
        };
        if (effectName is not null &&
            !TryResolveEffect(effectName, out effect, out error))
        {
            return DeveloperCommandResult.Failure(error);
        }

        var lines = new List<string>();
        var changed = false;
        var failed = false;
        foreach (var member in members)
        {
            var (ok, message) = command switch
            {
                DeveloperGiveItemCommand c => GiveItem(member, c),
                DeveloperTakeItemCommand c => TakeItem(member, c.Position),
                DeveloperLearnSpellCommand c => Learn(member, spell!, c.Known),
                DeveloperMemorizeSpellCommand => Memorize(member, spell!),
                DeveloperForgetSpellCommand => Forget(member, spell!),
                DeveloperSetAbilityCommand c => SetAbility(member, c),
                DeveloperSetHitPointsCommand c => SetHitPoints(member, c),
                DeveloperSetExperienceCommand c => SetExperience(member, c.Value),
                DeveloperSetLevelCommand c => SetLevel(member, c),
                DeveloperSetMoneyCommand c => SetMoney(member, c),
                DeveloperSetStatusCommand c => SetStatus(member, c.Status),
                DeveloperHealCommand => Heal(member),
                DeveloperAddEffectCommand c => AddEffect(member, effect!, c),
                DeveloperRemoveEffectCommand c => RemoveEffect(member, effect!, c.All),
                _ => throw new ArgumentOutOfRangeException(nameof(command)),
            };
            lines.Add($"{member.Identity.Name}: {message}");
            changed |= ok;
            failed |= !ok;
        }

        return new(!failed, changed, lines);
    }

    private (bool, string) GiveItem(Character member, DeveloperGiveItemCommand command)
    {
        var nextId = member.Inventory.Count == 0
            ? 1
            : checked(member.Inventory.Max(item => item.Id.Value) + 1);
        var item = DeveloperItemFactory.Create(new(nextId), command);
        member.AddItem(item);
        equipment.Recalculate(member);
        var message = $"received {itemName(item)} (type {item.Type.Value}, id {item.Id.Value}).";
        if (member.Runtime.ItemCount > MaximumItems)
        {
            message += $" Warning: {member.Runtime.ItemCount} items exceeds the limit of {MaximumItems}.";
        }

        if (member.Runtime.Encumbrance > MoneyRules.CarryingCapacity(member))
        {
            message += " Warning: over carrying capacity.";
        }

        return (true, message);
    }

    private (bool, string) TakeItem(Character member, int position)
    {
        if (position > member.Inventory.Count)
        {
            return (false, $"has only {member.Inventory.Count} items.");
        }

        var item = member.Inventory[position - 1];
        var name = itemName(item);
        if (!inventory.TryRemove(member, item))
        {
            return (false, $"could not remove {name}.");
        }

        equipment.Recalculate(member);
        abilities.Recalculate(member);
        return (true, $"lost {name}.");
    }

    private static (bool, string) Learn(Character member, SpellDefinition spell, bool known)
    {
        member.Spells.SetKnown(spell.Id, known);
        return (true, known
            ? $"knows {spell.Name}."
            : $"no longer knows {spell.Name}.");
    }

    // Uses the first empty slot and then sorts, as CampMemorizeCommand does,
    // but memorizes at once instead of leaving the spell pending.
    private static (bool, string) Memorize(Character member, SpellDefinition spell)
    {
        var memorized = member.Spells.Memorized;
        for (var slot = 0; slot < memorized.Count; slot++)
        {
            if (memorized[slot] is not null)
            {
                continue;
            }

            member.Spells.SetMemorized(slot, spell.Id);
            member.Spells.SortMemorized();
            return (true, $"memorized {spell.Name}.");
        }

        return (false, "has no empty memorized-spell slot.");
    }

    private static (bool, string) Forget(Character member, SpellDefinition spell) =>
        member.Spells.RemoveFirstMemorized(spell.Id)
            ? (true, $"forgot {spell.Name}.")
            : (false, $"has no {spell.Name} memorized.");

    private (bool, string) SetAbility(Character member, DeveloperSetAbilityCommand command)
    {
        member.Abilities[command.Ability] =
            member.Abilities[command.Ability].With(_w => { _w.Base = command.Value; });
        if (command.ExceptionalStrength is { } exceptional)
        {
            member.Progression.BaseExceptionalStrength = exceptional;
        }

        // Current values follow from the base and equipped items, the same
        // order CharacterModificationService uses after a change.
        abilities.Recalculate(member, command.Ability);
        derivedStats.Recalculate(member);
        equipment.Recalculate(member);
        var current = member.Abilities[command.Ability].Current;
        return (true,
            $"{AbilityNames[(int)command.Ability]} base {command.Value}, current {current}.");
    }

    private (bool, string) SetHitPoints(Character member, DeveloperSetHitPointsCommand command)
    {
        if (command.Field == DeveloperHitPointField.Current)
        {
            member.CurrentHitPoints = command.Value;
            return (true, command.Value > member.MaximumHitPoints
                ? $"HP {command.Value} (above maximum {member.MaximumHitPoints})."
                : $"HP {command.Value}/{member.MaximumHitPoints}.");
        }

        member.MaximumHitPoints = command.Value;
        member.CurrentHitPoints = Math.Min(member.CurrentHitPoints, command.Value);
        // Store the rolled HP so a later constitution recalculation keeps
        // this maximum, as CharacterModificationService.Finalize does.
        if (member.Progression.ClassCount > 0)
        {
            CharacterHitPointRules.RecalculateRolledHitPoints(member);
        }

        return (true, $"HP {member.CurrentHitPoints}/{command.Value}.");
    }

    private static (bool, string) SetExperience(Character member, int value)
    {
        member.Progression.Experience = value;
        return (true, $"XP {value}.");
    }

    // Changes only the level: hit points are not rolled and no training
    // happens. Thac0, the level bucket and spell slots are recalculated.
    private (bool, string) SetLevel(Character member, DeveloperSetLevelCommand command)
    {
        member.Progression.SetClassLevel(command.ClassIndex, command.Level);
        if (command.Level > member.Progression.HighestLevel)
        {
            member.Progression.HighestLevel = command.Level;
        }

        derivedStats.Recalculate(member);
        equipment.Recalculate(member);
        return (true,
            $"{ClassNames[command.ClassIndex]} level {command.Level} (hit points unchanged).");
    }

    private static (bool, string) SetMoney(Character member, DeveloperSetMoneyCommand command)
    {
        member.Money = member.Money.With(command.Coin, command.Value);
        return (true, $"{command.Coin.ToString().ToLowerInvariant()} {command.Value}.");
    }

    private static (bool, string) SetStatus(Character member, CreatureStatus status)
    {
        member.Status = status;
        return (true, $"status {status}.");
    }

    private static (bool, string) Heal(Character member)
    {
        member.CurrentHitPoints = member.MaximumHitPoints;
        member.Status = CreatureStatus.Okay;
        return (true, $"healed to {member.MaximumHitPoints} HP, status Okay.");
    }

    // Like AddEffectWithMessage (fxengine.pas:1035-1055): a timed first copy
    // is replaced, then the node is appended without calling its handler.
    private static (bool, string) AddEffect(
        Character member,
        DeveloperEffect effect,
        DeveloperAddEffectCommand command)
    {
        var onRemove = command.OnRemove ?? effect.OnRemove;
        member.RemoveFirstCopyIfTimed(effect.Id);
        member.AddEffect(new(effect.Id, command.Duration, command.Strength, (byte)(onRemove ? 1 : 0)));
        return (true,
            $"has {effect.Label} (duration {command.Duration}, strength {command.Strength}" +
            (onRemove ? ", on-remove)." : ")."));
    }

    // Like FxEngine.RemoveEffect (fxengine.pas:274-300): the node's on-remove
    // handler runs before it is unlinked.
    private static (bool, string) RemoveEffect(
        Character member,
        DeveloperEffect effect,
        bool all)
    {
        var count = 0;
        while (member.RemoveEffect(effect.Id))
        {
            count++;
            if (!all)
            {
                break;
            }
        }

        return count switch
        {
            0 => (false, $"does not have {effect.Label}."),
            1 => (true, $"lost {effect.Label}."),
            _ => (true, $"lost {count} copies of {effect.Label}."),
        };
    }

    private static IReadOnlyList<string> ListParty(Party party)
    {
        if (party.Members.Count == 0)
        {
            return ["The party is empty."];
        }

        return party.Members
            .Select((member, index) =>
                $"{index + 1}. {member.Identity.Name,-15} {member.Identity.CharacterClass,-18} " +
                $"HP {member.CurrentHitPoints}/{member.MaximumHitPoints} {member.Status}")
            .ToArray();
    }

    private IReadOnlyList<string> Show(Party party, Character member)
    {
        var lines = new List<string>();
        var position = IndexOf(party, member) + 1;
        var identity = member.Identity;
        lines.Add($"{position}. {identity.Name}  {identity.Race} {identity.CharacterClass}  " +
            $"HP {member.CurrentHitPoints}/{member.MaximumHitPoints}  {member.Status}");

        var scores = Enum.GetValues<Ability>().Select(ability =>
        {
            var score = member.Abilities[ability];
            var text = $"{AbilityNames[(int)ability]} {score.Current}";
            if (ability == Ability.Strength && member.Progression.ExceptionalStrength > 0)
            {
                text += $"/{member.Progression.ExceptionalStrength:00}";
            }

            return score.Base == score.Current ? text : $"{text} (base {score.Base})";
        });
        lines.Add("   " + string.Join("  ", scores));

        var levels = Enumerable.Range(0, ClassNames.Length)
            .Where(index => member.Progression.ClassLevels[index] > 0)
            .Select(index => $"{ClassNames[index]} {member.Progression.ClassLevels[index]}");
        lines.Add($"   Levels: {string.Join(", ", levels.DefaultIfEmpty("none"))}  XP {member.Progression.Experience}");

        var money = Enum.GetValues<CoinType>()
            .Where(coin => member.Money[coin] != 0)
            .Select(coin => $"{coin.ToString().ToLowerInvariant()} {member.Money[coin]}");
        lines.Add($"   Money: {string.Join(", ", money.DefaultIfEmpty("none"))}");

        lines.Add($"   Items ({member.Inventory.Count}, encumbrance {member.Runtime.Encumbrance}):");
        for (var index = 0; index < member.Inventory.Count; index++)
        {
            var item = member.Inventory[index];
            lines.Add($"     {index + 1,2}. {(item.Equipped ? "[R]" : "   ")} {itemName(item)}" +
                $"  (type {item.Type.Value}, id {item.Id.Value})");
        }

        var known = Enumerable.Range(1, member.Spells.Known.Count)
            .Where(id => member.Spells.Known[id - 1])
            .Select(id => SpellLabel(SpellId.FromChampions((byte)id)));
        lines.Add($"   Known spells: {string.Join(", ", known.DefaultIfEmpty("none"))}");

        var memorized = member.Spells.Memorized
            .Where(slot => slot is not null)
            .Select(slot => SpellLabel(slot!.Spell) + (slot!.Pending ? " (pending)" : string.Empty));
        lines.Add($"   Memorized: {string.Join(", ", memorized.DefaultIfEmpty("none"))}");

        var effects = member.Effects.Select(effect =>
            $"{KnownEffectNames.Get(effect.Id) ?? "effect"} #{effect.Id.ChampionsNumber} " +
            $"(duration {effect.Duration}, strength {effect.Strength})");
        lines.Add($"   Effects: {string.Join(", ", effects.DefaultIfEmpty("none"))}");
        return lines;
    }

    private static string SpellLabel(SpellId id) =>
        $"{KnownSpellNames.Get(id) ?? "spell"} #{id.ChampionsNumber}";

    private static int IndexOf(Party party, Character member)
    {
        for (var index = 0; index < party.Members.Count; index++)
        {
            if (ReferenceEquals(party.Members[index], member))
            {
                return index;
            }
        }

        return -1;
    }

    internal static bool TryResolveMembers(
        Party party,
        string who,
        out IReadOnlyList<Character> members,
        out string error)
    {
        members = [];
        error = string.Empty;
        if (party.Members.Count == 0)
        {
            error = "The party is empty.";
            return false;
        }

        if (who.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            members = party.Members.ToArray();
            return true;
        }

        if (int.TryParse(who, NumberStyles.None, CultureInfo.InvariantCulture, out var position))
        {
            if (position < 1 || position > party.Members.Count)
            {
                error = $"Party position must be 1 to {party.Members.Count}.";
                return false;
            }

            members = [party.Members[position - 1]];
            return true;
        }

        var exact = party.Members
            .Where(member => member.Identity.Name.Equals(who, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var matches = exact.Length > 0
            ? exact
            : party.Members
                .Where(member => member.Identity.Name.StartsWith(who, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        switch (matches.Length)
        {
            case 0:
                error = $"No party member matches '{who}'.";
                return false;
            case 1:
                members = matches;
                return true;
            default:
                error = $"'{who}' matches {string.Join(", ", matches.Select(member => member.Identity.Name))}.";
                return false;
        }
    }

    internal sealed record DeveloperEffect(EffectId Id, string Label, bool OnRemove);

    // Afflictions that cure spells remove, with the on-remove flag the
    // source's cause routines store.
    private static readonly IReadOnlyDictionary<string, (byte Id, bool OnRemove)> EffectAliases =
        new Dictionary<string, (byte, bool)>(StringComparer.OrdinalIgnoreCase)
        {
            // magic.pas:1566-1569 SpellCauseBlindness (onRemove False).
            ["blind"] = (KnownEffectIds.Blind.ChampionsNumber, false),
            // magic.pas:1597-1600 SpellCauseDisease (onRemove True).
            ["disease"] = (KnownEffectIds.Diseased.ChampionsNumber, true),
            // magic.pas:1735-1738 SpellBestowCurse (onRemove False).
            ["curse"] = (KnownEffectIds.Cursed.ChampionsNumber, false),
            // effhndlr.pas:1425 PoisonTarget (onRemove False).
            ["poison"] = (KnownEffectIds.Poisoned.ChampionsNumber, false),
            // magic.pas:1163-1166 ApplyEffectToTargets for SpellHold (onRemove 0).
            ["held"] = (KnownEffectIds.Paralyzed.ChampionsNumber, false),
        };

    internal static bool TryResolveEffect(
        string text,
        out DeveloperEffect? effect,
        out string error)
    {
        effect = null;
        error = string.Empty;
        if (byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            if (id == 0)
            {
                error = "Effect id must be 1 to 255.";
                return false;
            }

            effect = Create(id, false);
            return true;
        }

        if (EffectAliases.TryGetValue(text, out var alias))
        {
            effect = Create(alias.Id, alias.OnRemove);
            return true;
        }

        var named = KnownEffectNames.All;
        var exact = named
            .Where(pair => pair.Value.Equals(text, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var matches = exact.Length > 0
            ? exact
            : named
                .Where(pair => pair.Value.StartsWith(text, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        switch (matches.Length)
        {
            case 0:
                error = $"No effect matches '{text}'.";
                return false;
            case 1:
                effect = Create(matches[0].Key, false);
                return true;
            default:
                error = $"'{text}' matches several effects; use an id: " +
                    string.Join(", ", matches.OrderBy(pair => pair.Key).Take(8)
                        .Select(pair => $"{pair.Value} #{pair.Key}"));
                return false;
        }

        static DeveloperEffect Create(byte id, bool onRemove) =>
            new(EffectId.FromChampions(id), $"{KnownEffectNames.Get(EffectId.FromChampions(id)) ?? "effect"} #{id}", onRemove);
    }

    internal static bool TryResolveSpell(
        string text,
        out SpellDefinition? spell,
        out string error)
    {
        spell = null;
        error = string.Empty;
        var named = KnownSpellDefinitions.All
            .Where(definition => !string.IsNullOrWhiteSpace(definition.Name))
            .ToArray();
        if (byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
        {
            spell = named.FirstOrDefault(definition => definition.Id.ChampionsNumber == id);
            if (spell is null)
            {
                error = $"No spell has id {id}.";
                return false;
            }

            return true;
        }

        var exact = named
            .Where(definition => definition.Name.Equals(text, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var matches = exact.Length > 0
            ? exact
            : named
                .Where(definition => definition.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        switch (matches.Length)
        {
            case 0:
                error = $"No spell matches '{text}'.";
                return false;
            case 1:
                spell = matches[0];
                return true;
            default:
                error = $"'{text}' matches several spells; use an id: " +
                    string.Join(", ", matches.Take(8).Select(definition =>
                        $"{definition.Name} #{definition.Id.ChampionsNumber}"));
                return false;
        }
    }

    private static string DefaultItemName(Item item)
    {
        var name = item.Name.Length > 0 ? item.Name : $"item type {item.Type.Value}";
        if (item.Plus != 0)
        {
            name += item.Plus > 0 ? $" +{item.Plus}" : $" {item.Plus}";
        }

        return item.Quantity > 0 ? $"{item.Quantity} {name}" : name;
    }
}
