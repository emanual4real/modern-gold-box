// Developer tool: not present in the Pascal sources (see DeveloperCommand.cs).

using System.Globalization;

using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Developer;

/// <summary>What differs between the games' developer commands.</summary>
/// <param name="ClassNames">The classes <c>set level</c> takes, lower case, in the order of the class levels.</param>
/// <param name="MaximumItemType">The highest base item type <c>give</c> takes.</param>
/// <param name="MaximumLevel">The highest class level <c>set level</c> takes.</param>
/// <param name="CoinNames">The kinds of money, lower case.</param>
/// <param name="MaximumMoney">The most of one kind a character holds.</param>
public sealed record DeveloperDialect(
    IReadOnlyList<string> ClassNames,
    byte MaximumItemType,
    sbyte MaximumLevel,
    IReadOnlyList<string> CoinNames,
    long MaximumMoney);

/// <summary>Either a command or a parse error message.</summary>
public sealed record DeveloperParseResult(
    DeveloperCommand? Command,
    string? Error)
{
    public bool Succeeded => Command is not null;

    public static DeveloperParseResult Ok(DeveloperCommand command) =>
        new(command, null);

    public static DeveloperParseResult Fail(string error) =>
        new(null, error);
}

/// <summary>Turns one line of developer text into a command. Keywords are
/// case-insensitive; spell names may contain spaces.</summary>
public static class DeveloperLineParser
{
    /// <summary>The help text of a game.</summary>
    public static IReadOnlyList<string> Usage(DeveloperDialect dialect)
    {
        ArgumentNullException.ThrowIfNull(dialect);
        return
        [
            "help",
            "party",
            "show <who>",
            "give <who> item <type> [plus N] [qty N] [charges N] [effect N] [special N] [cursed]",
            "take <who> item <n>",
            "learn <who> <spell>          unlearn <who> <spell>",
            "memorize <who> <spell>       forget <who> <spell>",
            "set <who> str|int|wis|dex|con|cha <n> [exceptional]",
            "set <who> hp|maxhp|xp <n>",
            $"set <who> level {string.Join('|', dialect.ClassNames)} <n>",
            $"set <who> {string.Join('|', dialect.CoinNames)} <n>",
            "set <who> status okay|unconscious|dying|dead|stoned|gone|...",
            "heal <who>",
            "effect add <who> <effect> [duration N] [strength N] [onremove]",
            "effect remove <who> <effect> [all]",
            "<effect> = id, name, or blind|disease|curse|poison|held (strength < 255 to dispel)",
            "<who> = party position (1-8), all, or a name prefix; <spell> = id or name",
        ];
    }

    public static DeveloperParseResult Parse(string line, DeveloperDialect dialect)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(dialect);
        var tokens = line.Split(
            (char[]?)null,
            StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return DeveloperParseResult.Fail("Empty command.");
        }

        var verb = tokens[0].ToLowerInvariant();
        return verb switch
        {
            "help" or "?" => DeveloperParseResult.Ok(new DeveloperHelpCommand()),
            "party" => DeveloperParseResult.Ok(new DeveloperListPartyCommand()),
            "show" => ParseWhoOnly(tokens, who => new DeveloperShowCommand(who)),
            "heal" => ParseWhoOnly(tokens, who => new DeveloperHealCommand(who)),
            "give" => ParseGive(tokens, dialect),
            "take" => ParseTake(tokens),
            "learn" => ParseSpell(tokens, (who, spell) => new DeveloperLearnSpellCommand(who, spell)),
            "unlearn" => ParseSpell(tokens, (who, spell) => new DeveloperLearnSpellCommand(who, spell, Known: false)),
            "memorize" or "mem" => ParseSpell(tokens, (who, spell) => new DeveloperMemorizeSpellCommand(who, spell)),
            "forget" => ParseSpell(tokens, (who, spell) => new DeveloperForgetSpellCommand(who, spell)),
            "set" => ParseSet(tokens, dialect),
            "effect" => ParseEffect(tokens),
            _ => DeveloperParseResult.Fail($"Unknown command '{tokens[0]}'. Type help."),
        };
    }

    private static DeveloperParseResult ParseWhoOnly(
        string[] tokens,
        Func<string, DeveloperCommand> create) =>
        tokens.Length == 2
            ? DeveloperParseResult.Ok(create(tokens[1]))
            : DeveloperParseResult.Fail($"Usage: {tokens[0].ToLowerInvariant()} <who>");

    private static DeveloperParseResult ParseGive(string[] tokens, DeveloperDialect dialect)
    {
        const string usage =
            "Usage: give <who> item <type> [plus N] [qty N] [charges N] [effect N] [special N] [cursed]";
        if (tokens.Length < 4 ||
            !tokens[2].Equals("item", StringComparison.OrdinalIgnoreCase))
        {
            return DeveloperParseResult.Fail(usage);
        }

        if (!TryByte(tokens[3], out var type) ||
            type == 0 || type > dialect.MaximumItemType)
        {
            return DeveloperParseResult.Fail(
                $"Item type must be 1 to {dialect.MaximumItemType}.");
        }

        var command = new DeveloperGiveItemCommand(tokens[1], type);
        for (var index = 4; index < tokens.Length; index++)
        {
            var option = tokens[index].ToLowerInvariant();
            if (option == "cursed")
            {
                command = command with { Cursed = true };
                continue;
            }

            if (index + 1 >= tokens.Length)
            {
                return DeveloperParseResult.Fail($"'{option}' needs a value. {usage}");
            }

            var value = tokens[++index];
            switch (option)
            {
                case "plus" when sbyte.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var plus)
                    && plus is >= -3 and <= 5:
                    command = command with { Plus = plus };
                    break;
                case "plus":
                    return DeveloperParseResult.Fail("plus must be -3 to 5.");
                case "qty" or "quantity" when TryByte(value, out var quantity):
                    command = command with { Quantity = quantity };
                    break;
                case "charges" when TryByte(value, out var charges):
                    command = command with { Charges = charges };
                    break;
                case "effect" when TryByte(value, out var effect):
                    command = command with { Effect = effect };
                    break;
                case "special" when TryByte(value, out var special):
                    command = command with { Special = special };
                    break;
                case "qty" or "quantity" or "charges" or "effect" or "special":
                    return DeveloperParseResult.Fail($"{option} must be 0 to 255.");
                default:
                    return DeveloperParseResult.Fail($"Unknown option '{option}'. {usage}");
            }
        }

        return DeveloperParseResult.Ok(command);
    }

    private static DeveloperParseResult ParseTake(string[] tokens)
    {
        if (tokens.Length != 4 ||
            !tokens[2].Equals("item", StringComparison.OrdinalIgnoreCase) ||
            !int.TryParse(tokens[3], NumberStyles.None, CultureInfo.InvariantCulture, out var position) ||
            position < 1)
        {
            return DeveloperParseResult.Fail("Usage: take <who> item <n>  (n from show)");
        }

        return DeveloperParseResult.Ok(new DeveloperTakeItemCommand(tokens[1], position));
    }

    private static DeveloperParseResult ParseSpell(
        string[] tokens,
        Func<string, string, DeveloperCommand> create) =>
        tokens.Length >= 3
            ? DeveloperParseResult.Ok(create(tokens[1], string.Join(' ', tokens[2..])))
            : DeveloperParseResult.Fail($"Usage: {tokens[0].ToLowerInvariant()} <who> <spell id or name>");

    private static readonly string[] EffectOptions =
        ["duration", "strength", "onremove", "all"];

    private static DeveloperParseResult ParseEffect(string[] tokens)
    {
        const string usage =
            "Usage: effect add <who> <effect> [duration N] [strength N] [onremove] | " +
            "effect remove <who> <effect> [all]";
        var action = tokens.Length > 1 ? tokens[1].ToLowerInvariant() : string.Empty;
        if (tokens.Length < 4 || action is not ("add" or "remove"))
        {
            return DeveloperParseResult.Fail(usage);
        }

        // Effect names may contain spaces; they run up to the first option.
        var end = 3;
        while (end < tokens.Length &&
               !EffectOptions.Contains(tokens[end].ToLowerInvariant()))
        {
            end++;
        }

        if (end == 3)
        {
            return DeveloperParseResult.Fail(usage);
        }

        var who = tokens[2];
        var effect = string.Join(' ', tokens[3..end]);
        if (action == "remove")
        {
            return end == tokens.Length
                ? DeveloperParseResult.Ok(new DeveloperRemoveEffectCommand(who, effect))
                : end == tokens.Length - 1 && tokens[end].Equals("all", StringComparison.OrdinalIgnoreCase)
                    ? DeveloperParseResult.Ok(new DeveloperRemoveEffectCommand(who, effect, All: true))
                    : DeveloperParseResult.Fail(usage);
        }

        var command = new DeveloperAddEffectCommand(who, effect);
        for (var index = end; index < tokens.Length; index++)
        {
            var option = tokens[index].ToLowerInvariant();
            if (option == "onremove")
            {
                command = command with { OnRemove = true };
                continue;
            }

            if (option == "all" || index + 1 >= tokens.Length)
            {
                return DeveloperParseResult.Fail(usage);
            }

            var value = tokens[++index];
            switch (option)
            {
                case "duration" when ushort.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var duration):
                    command = command with { Duration = duration };
                    break;
                case "duration":
                    return DeveloperParseResult.Fail("duration must be 0 to 65535 (0 never times out).");
                case "strength" when TryByte(value, out var strength):
                    command = command with { Strength = strength };
                    break;
                default:
                    return DeveloperParseResult.Fail("strength must be 0 to 255.");
            }
        }

        return DeveloperParseResult.Ok(command);
    }

    private static DeveloperParseResult ParseSet(string[] tokens, DeveloperDialect dialect)
    {
        if (tokens.Length < 4)
        {
            return DeveloperParseResult.Fail("Usage: set <who> <field> <value>. Type help.");
        }

        var who = tokens[1];
        var field = tokens[2].ToLowerInvariant();
        var value = tokens[3];

        if (TryAbility(field, out var ability))
        {
            if (!TryByte(value, out var score) || score is < 1 or > 25)
            {
                return DeveloperParseResult.Fail("Ability scores must be 1 to 25.");
            }

            byte? exceptional = null;
            if (tokens.Length == 5)
            {
                if (ability != Ability.Strength ||
                    !TryByte(tokens[4], out var parsed) ||
                    parsed > 100)
                {
                    return DeveloperParseResult.Fail(
                        "Only strength takes an exceptional value (0 to 100).");
                }

                exceptional = parsed;
            }
            else if (tokens.Length > 5)
            {
                return DeveloperParseResult.Fail("Too many values.");
            }

            return DeveloperParseResult.Ok(
                new DeveloperSetAbilityCommand(who, ability, score, exceptional));
        }

        if (field == "level")
        {
            var classIndex = tokens.Length == 5
                ? dialect.ClassNames.ToList().IndexOf(value.ToLowerInvariant())
                : -1;
            if (classIndex < 0 ||
                !sbyte.TryParse(tokens[4], NumberStyles.None, CultureInfo.InvariantCulture, out var level) ||
                level > dialect.MaximumLevel)
            {
                return DeveloperParseResult.Fail(
                    $"Usage: set <who> level {string.Join('|', dialect.ClassNames)} <0-{dialect.MaximumLevel}>");
            }

            return DeveloperParseResult.Ok(
                new DeveloperSetLevelCommand(who, classIndex, level));
        }

        if (tokens.Length != 4)
        {
            return DeveloperParseResult.Fail("Too many values.");
        }

        switch (field)
        {
            case "hp" or "maxhp":
                return TryByte(value, out var hitPoints)
                    ? DeveloperParseResult.Ok(new DeveloperSetHitPointsCommand(
                        who,
                        field == "hp" ? DeveloperHitPointField.Current : DeveloperHitPointField.Maximum,
                        hitPoints))
                    : DeveloperParseResult.Fail("Hit points must be 0 to 255.");
            case "xp" or "experience":
                return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var experience)
                    ? DeveloperParseResult.Ok(new DeveloperSetExperienceCommand(who, experience))
                    : DeveloperParseResult.Fail("Experience must be a non-negative whole number.");
            case "status":
                return Enum.TryParse<CreatureStatus>(value, ignoreCase: true, out var status) &&
                    Enum.IsDefined(status)
                    ? DeveloperParseResult.Ok(new DeveloperSetStatusCommand(who, status))
                    : DeveloperParseResult.Fail(
                        $"Status must be one of: {string.Join(", ", Enum.GetNames<CreatureStatus>()).ToLowerInvariant()}.");
        }

        if (dialect.CoinNames.Contains(field))
        {
            return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount) && amount <= dialect.MaximumMoney
                ? DeveloperParseResult.Ok(new DeveloperSetMoneyCommand(who, field, amount))
                : DeveloperParseResult.Fail($"Money must be a whole number, 0 to {dialect.MaximumMoney}.");
        }

        return DeveloperParseResult.Fail($"Unknown field '{tokens[2]}'. Type help.");
    }

    private static bool TryAbility(string field, out Ability ability)
    {
        ability = field switch
        {
            "str" or "strength" => Ability.Strength,
            "int" or "intelligence" => Ability.Intelligence,
            "wis" or "wisdom" => Ability.Wisdom,
            "dex" or "dexterity" => Ability.Dexterity,
            "con" or "constitution" => Ability.Constitution,
            "cha" or "charisma" => Ability.Charisma,
            _ => (Ability)255,
        };
        return (byte)ability != 255;
    }

    private static bool TryByte(string text, out byte value) =>
        byte.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
