using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Console.Characters;
using ChampionsOfKrynn.Presentation.Camp;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Console.Camp;

public sealed class ConsoleCampPresentation : ICampPresentation
{
    private readonly ITextTerminal terminal;

    public ConsoleCampPresentation(TextReader input, TextWriter output)
        : this(new TextReaderWriterTerminal(input, output))
    {
    }

    public ConsoleCampPresentation(ITextTerminal terminal)
    {
        this.terminal =
            terminal ?? throw new ArgumentNullException(nameof(terminal));
    }

    public string? ReadCopyProtectionAnswer(
        CopyProtectionQuestion question)
    {
        ArgumentNullException.ThrowIfNull(question);
        terminal.WriteLine($"what is word # {question.WordNumber}");
        terminal.WriteLine($"of journal entry # {question.EntryNumber}");
        terminal.WriteLine($"(journal, page {question.PageNumber})?");
        terminal.Write("Enter ");
        var answer = terminal.ReadLine();
        return answer is null
            ? null
            : answer.Length <= 20
                ? answer
                : answer[..20];
    }

    public CampCommand? ReadCommand()
    {
        terminal.WriteLine();
        terminal.WriteLine("Camp: [V]iew [C]ast [M]emorize [S]cribe [R]est [F]ix [A]lter Save [E]xit");
        terminal.Write("Selection: ");
        var choice = terminal.ReadLine();
        if (choice is null)
        {
            return CampCommand.Exit;
        }

        var normalized = choice.Trim().ToUpperInvariant();
        return normalized switch
        {
            "V" => CampCommand.View,
            "C" => CampCommand.Cast,
            "M" => CampCommand.Memorize,
            "S" => CampCommand.Scribe,
            "R" => CampCommand.Rest,
            "F" => CampCommand.Fix,
            "A" => CampCommand.Alter,
            "SAVE" => CampCommand.Save,
            "E" or "EXIT" => CampCommand.Exit,
            _ => null,
        };
    }

    public void WriteResult(CampCommandResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!result.Succeeded)
        {
            terminal.WriteLine($"Camp command failed: {result.Message ?? "No reason supplied."}");
        }
        else if (result.Message is not null)
        {
            terminal.WriteLine(result.Message);
        }

        if (result.RequiresCopyProtectionChallenge)
        {
            terminal.WriteLine("Compatibility challenge requested.");
        }

        if (result.RequiresQuitConfirmation)
        {
            terminal.WriteLine("Quit confirmation requested.");
        }
    }

    public void WriteCharacter(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        terminal.WriteLine();
        terminal.WriteLine(character.Identity.Name);
        terminal.WriteLine(
            $"{character.Identity.Race} {character.Identity.CharacterClass} | Status: {character.Status}");
        terminal.WriteLine(
            $"HP: {character.CurrentHitPoints}/{character.MaximumHitPoints} | " +
            $"AC: {character.Progression.BaseArmorClass} | " +
            $"THAC0: {60 - character.Progression.BaseThac0} | " +
            $"XP: {character.Progression.Experience:N0}");
        terminal.WriteLine(
            $"STR: {FormatAbility(character.Abilities[Ability.Strength])}  " +
            $"INT: {FormatAbility(character.Abilities[Ability.Intelligence])}  " +
            $"WIS: {FormatAbility(character.Abilities[Ability.Wisdom])}  " +
            $"DEX: {FormatAbility(character.Abilities[Ability.Dexterity])}  " +
            $"CON: {FormatAbility(character.Abilities[Ability.Constitution])}  " +
            $"CHA: {FormatAbility(character.Abilities[Ability.Charisma])}");
        terminal.WriteLine(
            $"Money: {character.Money.Platinum} pp, {character.Money.Steel} sp*, " +
            $"{character.Money.Silver} sp, {character.Money.Bronze} bp, " +
            $"{character.Money.Copper} cp; gems {character.Money.Gems}; " +
            $"jewelry {character.Money.Jewelry}");
        WriteInventory(character);
        WriteSpells(character);
        WriteEffects(character);
    }

    public void WriteRestResult(CampRestResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Interrupted)
        {
            terminal.WriteLine(
                $"Rest interrupted after {result.ElapsedMinutes} of the planned " +
                $"{result.Minutes} minutes.");
        }
        else if (result.Minutes == 0)
        {
            terminal.WriteLine("The party has no pending spell preparation to rest for.");
        }
        else
        {
            terminal.WriteLine($"The party completed {result.Minutes} minutes of rest.");
        }
    }

    public void WriteSpellCompletions(
        IReadOnlyList<CampSpellCompletion> completions,
        Party party)
    {
        ArgumentNullException.ThrowIfNull(completions);
        ArgumentNullException.ThrowIfNull(party);
        foreach (var completion in completions)
        {
            var name = party.Members
                .Single(member => member.Identity.Id == completion.Character)
                .Identity.Name;
            var activity = completion.Scribed ? "scribed" : "memorized";
            terminal.WriteLine($"{name} has {activity} spell {completion.Spell.Value}.");
        }
    }

    public SpellId? ReadMemorizeSpell(
        Character character,
        IReadOnlyDictionary<SpellId, SpellDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(definitions);
        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.KnownNotMemorized, false);
        return ReadSpellSelection(
            "memorize",
            selection,
            definitions);
    }

    public SpellId? ReadScribeSpell(
        Character character,
        IReadOnlyDictionary<SpellId, SpellDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(definitions);
        var available = character.Inventory
            .Select(item => item.Variant)
            .OfType<ScrollData>()
            .SelectMany(scroll => new[] { scroll.First, scroll.Second, scroll.Third })
            .Where(scroll =>
                scroll.Spell.Value is > 0 &&
                definitions.ContainsKey(scroll.Spell))
            .Select(scroll => scroll.Spell)
            .Distinct()
            .ToArray();
        return ReadSpellSelection(
            "scribe",
            new SpellMenuSelection(available, []),
            definitions);
    }

    public SpellMenuEntry? ReadScribeSelection(
        Character character,
        IReadOnlyDictionary<SpellId, SpellDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(definitions);
        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.AllScrolls, false);
        var entries = selection.Entries!
            .Where(entry => definitions.ContainsKey(entry.Spell))
            .ToArray();
        if (entries.Length == 0)
        {
            terminal.WriteLine("No spells are available to scribe.");
            return null;
        }

        terminal.WriteLine();
        terminal.WriteLine("Spells available to scribe:");
        var displayedEntry = 0;
        foreach (var row in selection.Rows!)
        {
            if (row.IsHeader)
            {
                terminal.WriteLine($"  {row.LevelName}");
                continue;
            }

            var entry = row.Entry!;
            if (!definitions.ContainsKey(entry.Spell))
            {
                continue;
            }

            var definition = definitions[entry.Spell];
            var name = string.IsNullOrEmpty(definition.Name)
                ? "Unnamed spell"
                : definition.Name;
            var pending = entry.Pending ? " * " : " ";
            terminal.WriteLine(
                $"  {++displayedEntry}:{pending}{name} from {entry.SourceItem!.Name} " +
                $"slot {entry.SourceSlot!.Value + 1}");
        }

        while (true)
        {
            terminal.Write("Selection, or 0 to cancel: ");
            var response = terminal.ReadLine();
            if (response is null)
            {
                return null;
            }

            var value = response.Trim();
            var key = ParseSpellSelectionKey(value);
            if (key is SpellSelectionKey.Exit)
            {
                return null;
            }
            if (key is SpellSelectionKey.Cast or
                SpellSelectionKey.Learn or
                SpellSelectionKey.Memorize or
                SpellSelectionKey.Scribe)
            {
                return new SpellSelectionService()
                    .Resolve(
                        selection,
                        SpellSelectionMode.Scribe,
                        0,
                        key.Value)
                    .Entry;
            }

            if (!int.TryParse(value, out var selected))
            {
                terminal.WriteLine("Enter a numeric selection.");
                continue;
            }

            if (selected == 0)
            {
                return null;
            }

            if ((uint)(selected - 1) < (uint)entries.Length)
            {
                return new SpellSelectionService()
                    .Resolve(
                        selection,
                        SpellSelectionMode.Scribe,
                        FindEntryIndex(
                            selection.Entries!,
                            entries[selected - 1]),
                        SpellSelectionKey.Enter)
                    .Entry;
            }

            terminal.WriteLine("Select a listed spell.");
        }
    }

    public SpellId? ReadCastSpell(
        Character caster,
        IReadOnlyDictionary<SpellId, SpellDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(definitions);
        var available = caster.Spells.Memorized
            .Where(slot => slot is { Pending: false })
            .Select(slot => slot!.Spell)
            .Where(definitions.ContainsKey)
            .ToArray();
        var spells = available.Distinct().ToArray();
        var counts = spells
            .Select(spell => checked((byte)available.Count(
                candidate => candidate == spell)))
            .ToArray();
        return ReadSpellSelection(
            "cast",
            new SpellMenuSelection(spells, [], Counts: counts),
            definitions);
    }

    public SpellCastSelection? ReadCastSelection(
        Character caster,
        IReadOnlyDictionary<SpellId, SpellDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(definitions);
        var selections = new SpellCastSelectionBuilder()
            .Build(caster, inCombat: false)
            .Where(selection => definitions.ContainsKey(selection.Spell))
            .ToArray();
        if (selections.Length == 0)
        {
            terminal.WriteLine("No spells are available to cast.");
            return null;
        }

        terminal.WriteLine();
        terminal.WriteLine("Spells available to cast:");
        for (var index = 0; index < selections.Length; index++)
        {
            var selection = selections[index];
            var definition = definitions[selection.Spell];
            var name = string.IsNullOrEmpty(definition.Name)
                ? "Unnamed spell"
                : definition.Name;
            var source = selection.Source.Kind == SpellCastSourceKind.Item
                ? $"scroll {selection.Source.Item!.Name}"
                : "memorized";
            terminal.WriteLine(
                $"  {index + 1}: {name} (level {definition.Level}, {source})");
        }

        while (true)
        {
            terminal.Write("Selection, or 0 to cancel: ");
            var response = terminal.ReadLine();
            if (response is null)
            {
                return null;
            }

            if (!int.TryParse(response.Trim(), out var selectionIndex))
            {
                terminal.WriteLine("Enter a numeric selection.");
                continue;
            }

            if (selectionIndex == 0)
            {
                return null;
            }

            if ((uint)(selectionIndex - 1) < (uint)selections.Length)
            {
                return selections[selectionIndex - 1];
            }

            terminal.WriteLine("Select a listed spell.");
        }
    }

    public Character? ReadCastTarget(Party party)
        => ConsolePartyMemberSelection.Read(
            party,
            terminal,
            "Target:",
            "Target number, or Enter to cancel: ");

    public Character? ReadCastTarget(
        Party party,
        byte targeting,
        Character? rememberedTarget)
    {
        ArgumentNullException.ThrowIfNull(party);
        return targeting switch
        {
            1 => party.Current,
            2 => ConsolePartyMemberSelection.Read(
                party,
                terminal,
                "Cast Spell on whom:",
                rememberedTarget is null
                    ? "Target number, or Enter to cancel: "
                    : $"Target number, 0 to cancel, or Enter for {rememberedTarget.Identity.Name}: ",
                rememberedTarget),
            4 => null,
            _ => null,
        };
    }

    public NoncombatTargetSelection ReadCastTargets(
        Party party,
        SpellDefinition spell,
        NoncombatSpellTargetService service)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(spell);
        ArgumentNullException.ThrowIfNull(service);
        if (spell.Targeting != 2)
        {
            return service.Select(party, spell);
        }

        var remembered = service.LastTargetId is { } id
            ? party.Members.FirstOrDefault(member =>
                member.Identity.Id == id)
            : party.Current;
        var selected = ReadCastTarget(
            party,
            spell.Targeting,
            remembered);
        return selected is null
            ? service.CancelRememberedTarget(party)
            : service.Select(party, spell, selected);
    }

    public void WriteCastResult(CampCastResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        WriteSpellPresentationEvents(result.PresentationEvents);
        if (!result.Succeeded)
        {
            terminal.WriteLine($"Cannot cast spell {result.Spell.Value}: {result.FailureReason}");
            return;
        }

        if (result.HealingRolled > 0)
        {
            terminal.WriteLine(
                $"Cast spell {result.Spell.Value}: restored {result.HealingApplied} hit points " +
                $"({result.HealingRolled} rolled).");
            return;
        }

        var restored = result.TargetRestored ? " The target is active again." : string.Empty;
        var itemText = result.ItemsUnequipped > 0
            ? $" Unequipped {result.ItemsUnequipped} cursed item(s)."
            : string.Empty;
        terminal.WriteLine(
            $"Cast spell {result.Spell.Value}: removed {result.EffectsRemoved} effect(s)."
            + $"{itemText}{restored}");
    }

    public void WriteSpellPresentationEvents(
        IReadOnlyList<SpellPresentationEvent>? events)
    {
        if (events is null)
        {
            return;
        }

        foreach (var presentationEvent in events.Where(presentationEvent =>
                     presentationEvent.Kind == SpellPresentationEventKind.CastMessage ||
                     presentationEvent.Kind == SpellPresentationEventKind.TargetMessage))
        {
            if (presentationEvent.Text is not null)
            {
                terminal.WriteLine(presentationEvent.Text);
            }
        }
    }

    public void WriteSpellActivityResult(
        string activity,
        bool succeeded,
        string? failureReason = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(activity);
        if (succeeded)
        {
            terminal.WriteLine($"Spell queued for {activity}.");
        }
        else
        {
            terminal.WriteLine($"Cannot {activity} that spell: {failureReason ?? "Unknown failure."}");
        }
    }

    public void WriteFixResult(CampFixResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.MissingHitPoints == 0)
        {
            terminal.WriteLine("The party is already at full hit points.");
            return;
        }

        if (result.Interrupted)
        {
            terminal.WriteLine(
                $"Healing was interrupted after planning {result.RestMinutes} minutes of rest; " +
                "no hit points were restored.");
            return;
        }

        terminal.WriteLine(
            $"Restored {result.HealingApplied} hit points after {result.RestMinutes} minutes " +
            $"({result.HealingRolled} rolled for {result.MissingHitPoints} missing).");
    }

    public void WriteExpiredEffects(IReadOnlyList<AgedEffect> expiredEffects)
    {
        ArgumentNullException.ThrowIfNull(expiredEffects);
        foreach (var effect in expiredEffects)
        {
            var name = KnownEffectNames.Get(effect.Id) ?? $"effect {effect.Id.Value}";
            terminal.WriteLine($"{name} has expired.");
            if (effect.DamageApplied > 0)
            {
                terminal.WriteLine($"The effect dealt {effect.DamageApplied} damage.");
            }

            if (effect.HandlerIncomplete || (effect.OnRemove != 0 && !effect.HandlerApplied))
            {
                terminal.WriteLine(
                    "Warning: the effect-removal handler is not fully implemented; removal side effects are pending.");
            }
        }
    }

    public void WriteNaturalHealing(
        IReadOnlyList<NaturalHealing> healing,
        Party party)
    {
        ArgumentNullException.ThrowIfNull(healing);
        ArgumentNullException.ThrowIfNull(party);
        foreach (var result in healing)
        {
            var member = party.Members.Single(
                character => character.Identity.Id == result.Character);
            terminal.WriteLine(
                $"{member.Identity.Name} recovered {result.HitPointsRestored} hit points during rest.");
        }
    }

    public void EditAlterMenu(CampSession session, CampCommandService commands)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(commands);
        while (session.IsActive)
        {
            var options = session.Options;
            terminal.WriteLine();
            WriteParty(session.Party);
            terminal.WriteLine(
                $"Alter: Difficulty {options.Difficulty}; Delay {options.GameDelay}; " +
                $"Pictures {(options.PicturesEnabled ? "On" : "Off")}; " +
                $"Animations {(options.AnimationsEnabled ? "On" : "Off")}");
            terminal.WriteLine(
                "[L]evel [C]hoose [O]rder [D]rop [F]aster [S]lower " +
                "[P]ictures [A]nimations [E]xit");
            terminal.Write("Option: ");
            var choice = terminal.ReadLine();
            if (choice is null || choice.Trim().Equals("E", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            switch (choice.Trim().ToUpperInvariant())
            {
                case "L":
                    ReadDifficulty(session);
                    break;
                case "C":
                    SelectCurrentMember(session.Party);
                    break;
                case "O":
                    EditPartyOrder(session, commands);
                    break;
                case "D":
                    DropCurrentMember(session, commands);
                    break;
                case "F":
                    session.SpeedUp();
                    terminal.WriteLine($"Game delay is now {options.GameDelay}.");
                    break;
                case "S":
                    session.SlowDown();
                    terminal.WriteLine($"Game delay is now {options.GameDelay}.");
                    break;
                case "P":
                    terminal.WriteLine($"Pictures are now {(options.TogglePictures() ? "on" : "off")}.");
                    break;
                case "A":
                    terminal.WriteLine($"Animations are now {(options.ToggleAnimations() ? "on" : "off")}.");
                    break;
                default:
                    terminal.WriteLine("Unknown alter option.");
                    break;
            }
        }
    }

    public void EditOptions(CampOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        while (true)
        {
            terminal.WriteLine();
            terminal.WriteLine(
                $"Alter: Difficulty {options.Difficulty}; Delay {options.GameDelay}; " +
                $"Pictures {(options.PicturesEnabled ? "On" : "Off")}; " +
                $"Animations {(options.AnimationsEnabled ? "On" : "Off")}");
            terminal.WriteLine("[L]evel [F]aster [S]lower [P]ictures [A]nimations [E]xit");
            terminal.Write("Option: ");
            var choice = terminal.ReadLine();
            if (choice is null || choice.Trim().Equals("E", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            switch (choice.Trim().ToUpperInvariant())
            {
                case "L":
                    ReadDifficulty(options);
                    break;
                case "F":
                    options.SpeedUp();
                    terminal.WriteLine($"Game delay is now {options.GameDelay}.");
                    break;
                case "S":
                    options.SlowDown();
                    terminal.WriteLine($"Game delay is now {options.GameDelay}.");
                    break;
                case "P":
                    terminal.WriteLine($"Pictures are now {(options.TogglePictures() ? "on" : "off")}.");
                    break;
                case "A":
                    terminal.WriteLine($"Animations are now {(options.ToggleAnimations() ? "on" : "off")}.");
                    break;
                default:
                    terminal.WriteLine("Unknown alter option.");
                    break;
            }
        }
    }

    public string? ReadSaveFileStem()
    {
        while (true)
        {
            terminal.Write("Save file name (1-8 letters, digits, '-' or '_'), or Enter to cancel: ");
            var response = terminal.ReadLine();
            if (response is null || string.IsNullOrWhiteSpace(response))
            {
                return null;
            }

            var stem = response.Trim();
            if (stem.Length <= 8 &&
                stem.All(character =>
                    char.IsAsciiLetterOrDigit(character) ||
                    character is '-' or '_'))
            {
                return stem;
            }

            terminal.WriteLine("Invalid file name.");
        }
    }

    public char? ReadPartySaveSlot()
        => ConsolePartySaveSlotSelection.Read(terminal);

    public char? ReadPartyLoadSlot(IReadOnlyList<char> slots)
        => ConsolePartyLoadSlotSelection.Read(slots, terminal, "a new game");

    public string? ReadLoadFileStem(IReadOnlyList<string> fileStems)
        => ConsoleSavedCharacterSelection.Read(fileStems, terminal, "a new character");

    public void WriteMessage(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        terminal.WriteLine(message);
    }

    private void WriteInventory(Character character)
    {
        terminal.WriteLine("Inventory:");
        if (character.Inventory.Count == 0)
        {
            terminal.WriteLine("  (empty)");
            return;
        }

        foreach (var item in character.Inventory)
        {
            var quantity = item.Quantity > 1 ? $" x{item.Quantity}" : string.Empty;
            var equipped = item.Equipped ? " [equipped]" : string.Empty;
            terminal.WriteLine($"  {item.Name}{quantity}{equipped}");
        }
    }

    private void WriteSpells(Character character)
    {
        var known = character.Spells.Known
            .Select((value, index) => (value, id: index + 1))
            .Where(entry => entry.value)
            .Select(entry => FormatSpell(new(checked((byte)entry.id))))
            .ToArray();
        var memorized = character.Spells.Memorized
            .Where(spell => spell is not null)
            .Select(spell =>
                $"{FormatSpell(spell!.Spell)}{(spell.Pending ? " (pending)" : string.Empty)}")
            .ToArray();

        terminal.WriteLine($"Known spells: {(known.Length == 0 ? "(none)" : string.Join(", ", known))}");
        terminal.WriteLine($"Memorized spells: {(memorized.Length == 0 ? "(none)" : string.Join(", ", memorized))}");
    }

    private void WriteEffects(Character character)
    {
        var effects = character.Effects
            .Select(effect => KnownEffectNames.Get(effect.Id))
            .Where(name => name is not null)
            .ToArray();
        terminal.WriteLine(
            $"Active effects: {(effects.Length == 0 ? "<No Spell Effects>" : string.Join(", ", effects))}");
    }

    private static string FormatAbility(AbilityScore score) =>
        score.Base == score.Current ? score.Current.ToString() : $"{score.Current}/{score.Base}";

    private static string FormatSpell(SpellId spell) =>
        KnownSpellNames.Get(spell) is { } name
            ? $"{spell.Value} ({name})"
            : spell.Value.ToString();

    private void WriteParty(Party party)
    {
        terminal.WriteLine("Party:");
        for (var index = 0; index < party.Members.Count; index++)
        {
            var member = party.Members[index];
            var current = ReferenceEquals(member, party.Current) ? " [selected]" : string.Empty;
            terminal.WriteLine($"  {index + 1}: {member.Identity.Name}{current}");
        }
    }

    private void SelectCurrentMember(Party party)
    {
        var selected = ReadCastTarget(party);
        if (selected is not null)
        {
            party.Select(selected.Identity.Id);
            terminal.WriteLine($"{selected.Identity.Name} is selected.");
        }
    }

    private void EditPartyOrder(CampSession session, CampCommandService commands)
    {
        while (true)
        {
            WriteParty(session.Party);
            terminal.WriteLine("[U]p [D]own [C]hoose [E]xit");
            terminal.Write("Order: ");
            var choice = terminal.ReadLine();
            if (choice is null || choice.Trim().Equals("E", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var result = choice.Trim().ToUpperInvariant() switch
            {
                "U" => commands.MoveUp(session),
                "D" => commands.MoveDown(session),
                _ => null,
            };
            if (choice.Trim().Equals("C", StringComparison.OrdinalIgnoreCase))
            {
                SelectCurrentMember(session.Party);
            }
            else if (result is not null)
            {
                WriteResult(result);
            }
            else
            {
                terminal.WriteLine("Unknown party-order option.");
            }
        }
    }

    private void DropCurrentMember(CampSession session, CampCommandService commands)
    {
        var current = session.Party.Current;
        if (current is null)
        {
            terminal.WriteLine("There is no selected party member.");
            return;
        }

        if (session.Party.Members.Count == 1)
        {
            var quit = ConfirmYesNo($"Quit the game after dropping {current.Identity.Name}?");
            if (quit)
            {
                var result = commands.DropCurrent(session);
                WriteResult(result);
                session.Exit();
            }

            return;
        }

        if (!ConfirmYesNo($"Drop {current.Identity.Name} from the party?"))
        {
            terminal.WriteLine("The character remains in the party.");
            return;
        }

        WriteResult(commands.DropCurrent(session));
    }

    private bool ConfirmYesNo(string prompt)
    {
        while (true)
        {
            terminal.Write($"{prompt} [y/N]: ");
            var response = terminal.ReadLine();
            if (response is null || string.IsNullOrWhiteSpace(response) ||
                response.Trim().Equals("n", StringComparison.OrdinalIgnoreCase) ||
                response.Trim().Equals("no", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (response.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) ||
                response.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            terminal.WriteLine("Enter yes or no.");
        }
    }

    private void ReadDifficulty(CampSession session) =>
        ReadDifficulty(
            session.Options.Difficulty,
            difficulty => session.SetDifficulty(difficulty));

    private void ReadDifficulty(CampOptions options) =>
        ReadDifficulty(
            options.Difficulty,
            options.SetDifficulty);

    private void ReadDifficulty(
        Difficulty currentDifficulty,
        Action<Difficulty> setDifficulty)
    {
        while (true)
        {
            terminal.Write(
                "Difficulty [1] Novice [2] Standard [3] Veteran " +
                "[4] Adventurer [5] Champion: ");
            var response = terminal.ReadLine();
            if (response is null || response.Length == 0)
            {
                return;
            }

            if (byte.TryParse(response.Trim(), out var value) &&
                value is >= (byte)Difficulty.Novice and <= (byte)Difficulty.Champion)
            {
                var difficulty = (Difficulty)value;
                setDifficulty(difficulty);
                terminal.WriteLine($"Difficulty is now {difficulty}.");
                return;
            }

            terminal.WriteLine("Choose a difficulty from 1 to 5.");
        }
    }

    private SpellId? ReadSpellSelection(
        string activity,
        SpellMenuSelection selection,
        IReadOnlyDictionary<SpellId, SpellDefinition> definitions)
    {
        var available = selection.Spells
            .Select((spell, index) => (Spell: spell, Count: selection.GetCount(index)))
            .Where(row => definitions.ContainsKey(row.Spell))
            .ToArray();
        if (available.Length == 0)
        {
            terminal.WriteLine($"No spells are available to {activity}.");
            return null;
        }

        terminal.WriteLine();
        terminal.WriteLine($"Spells available to {activity}:");
        var rows = selection.Rows?
            .Where(row =>
                row.IsHeader ||
                row.Entry is not null &&
                definitions.ContainsKey(row.Entry.Spell))
            .ToArray() ?? [];
        foreach (var row in rows)
        {
            if (row.IsHeader)
            {
                terminal.WriteLine($"  {row.LevelName}");
                continue;
            }

            var entry = row.Entry!;
            var definition = definitions[entry.Spell];
            var name = string.IsNullOrEmpty(definition.Name) ? "Unnamed spell" : definition.Name;
            var count = row.Count > 1 ? $" ({row.Count})" : string.Empty;
            var pending = entry.Pending ? " * " : " ";
            terminal.WriteLine(
                $"  {entry.Spell.Value}:{pending}{name}{count} (level {definition.Level})");
        }
        if (rows.Length == 0)
        {
            foreach (var row in available)
            {
                var definition = definitions[row.Spell];
                var name = string.IsNullOrEmpty(definition.Name)
                    ? "Unnamed spell"
                    : definition.Name;
                var count = row.Count > 1 ? $" ({row.Count})" : string.Empty;
                terminal.WriteLine(
                    $"  {row.Spell.Value}: {name}{count} (level {definition.Level})");
            }
        }

        while (true)
        {
            terminal.Write("Spell ID, or 0 to cancel: ");
            var response = terminal.ReadLine();
            if (response is null)
            {
                return null;
            }

            var valueText = response.Trim();
            var key = ParseSpellSelectionKey(valueText);
            if (key == SpellSelectionKey.Exit)
            {
                return null;
            }
            if (key is SpellSelectionKey.Cast or
                SpellSelectionKey.Learn or
                SpellSelectionKey.Memorize or
                SpellSelectionKey.Scribe)
            {
                return available[0].Spell;
            }

            if (!byte.TryParse(valueText, out var value))
            {
                terminal.WriteLine("Enter a numeric spell ID.");
                continue;
            }

            if (value == 0)
            {
                return null;
            }

            var selected = new SpellId(value);
            if (available.Any(row => row.Spell == selected))
            {
                return selected;
            }

            terminal.WriteLine("That spell is not available.");
        }
    }

    private static SpellSelectionKey? ParseSpellSelectionKey(string value) =>
        value.ToUpperInvariant() switch
        {
            "C" => SpellSelectionKey.Cast,
            "E" => SpellSelectionKey.Exit,
            "L" => SpellSelectionKey.Learn,
            "M" => SpellSelectionKey.Memorize,
            "S" => SpellSelectionKey.Scribe,
            _ => null,
        };

    private static int FindEntryIndex(
        IReadOnlyList<SpellMenuEntry> entries,
        SpellMenuEntry target)
    {
        for (var index = 0; index < entries.Count; index++)
        {
            if (ReferenceEquals(entries[index], target))
            {
                return index;
            }
        }

        return -1;
    }
}
