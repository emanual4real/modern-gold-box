using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclPartyEventHandler : IEclEventHandler
{
    private readonly Party party;
    private readonly IEclCreatureCatalog? catalog;
    private readonly IEclEventHandler? next;
    private readonly EclEncounterState? encounter;
    private readonly EclDamageService damage;
    private readonly EclRobService rob;
    private readonly EclTreasureService treasure;
    private readonly Action<EclEvent, EclSession>? damageCompleted;

    /// <summary>Told of the words of an experience award, for the screen to show and wait on.</summary>
    public Action<string, EclSession>? ExperienceAwarded { get; set; }
    private readonly EquipmentCommand? equipment;
    private readonly EquipmentRecalculationService? recalculation;
    // ClassCal.RecalcClassStats for an added NPC (saveload.pas, line 622).
    // PORT DEFECT: without it, ADD NPC skips the recalculation.
    private readonly CharacterDerivedStatCalculator? classStats;

    public EclPartyEventHandler(
        Party party,
        IEclCreatureCatalog? catalog = null,
        IEclEventHandler? next = null,
        EclEncounterState? encounter = null,
        IRandom? random = null,
        Func<byte, IReadOnlyList<Item>>?
            fixedTreasureLoader = null,
        Action<EclEvent, EclSession>? damageCompleted = null,
        EquipmentCommand? equipment = null,
        EquipmentRecalculationService? recalculation = null,
        CharacterDerivedStatCalculator? classStats = null,
        Krynn.Core.Moons.IRobeMoonSource? moon = null)
    {
        this.classStats = classStats;
        this.party = party ?? throw new ArgumentNullException(nameof(party));
        this.catalog = catalog;
        this.next = next;
        this.encounter = encounter;
        this.damageCompleted = damageCompleted;
        this.equipment = equipment;
        this.recalculation = recalculation;
        var sourceRandom =
            random ?? new SystemRandom();
        damage = new(sourceRandom, moon);
        rob = new(sourceRandom, equipment);
        treasure = new(
            sourceRandom,
            fixedTreasureLoader);
        CharacterWindow = new(party);
        SavedCharacter = new(party);
    }

    /// <summary>
    /// GDVars.savedChar and restoreChar, shared with the exploration loop
    /// (eclvm.pas:NewEclDone and GameLoop).
    /// </summary>
    public EclSavedCharacter SavedCharacter { get; }

    /// <summary>
    /// eclvm.pas:EclExit, lines 59-62: EXIT restores the saved character
    /// when restoreChar is set. Pass it to the script coordinator as the
    /// EXIT callback.
    /// </summary>
    public void ScriptExited(EclSession session) =>
        SavedCharacter.RestoreIfPending();

    /// <summary>
    /// GDVars.removeCharPending (gdvars.pas, line 694): with
    /// <see cref="EclCurrentCharacterWindow.CharacterNameCleared"/>, lets
    /// LOAD CHARACTER with bit 7 set remove the member it selects
    /// (eclvm.pas:EclLoadCharacter, line 199).
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: nothing in the Champions of Krynn source sets
    /// removeCharPending to True. EclInit (eclmenu.pas, line 271) and the
    /// removal itself (eclvm.pas, line 204) only clear it, so the removal
    /// at eclvm.pas, lines 199-206 never runs. The port keeps the flag and
    /// the removal; nothing in the port sets it either.
    /// </remarks>
    public bool RemoveCharacterPending { get; set; }

    /// <summary>
    /// The party part of eclmenu.pas:EclInit, lines 271-272:
    /// removeCharPending and charNameCleared are cleared.
    /// </summary>
    public void InitializeEcl()
    {
        RemoveCharacterPending = false;
        CharacterWindow.CharacterNameCleared = false;
    }

    /// <summary>
    /// The zone-1 view of the current character. Attach it to the
    /// script memory so LOAD CHARACTER's not-found flag and the selected
    /// member's fields reach the script.
    /// </summary>
    public EclCurrentCharacterWindow CharacterWindow { get; }

    public EclEventResponse? Handle(
        EclEvent eclEvent,
        EclSession session)
    {
        ArgumentNullException.ThrowIfNull(eclEvent);
        switch (eclEvent.Kind)
        {
            case EclEventKind.LoadCharacter:
                // eclvm.pas:EclLoadCharacter, line 182: restoreChar := 1,
                // so EXIT or PROGRAM selects the saved character again.
                SavedCharacter.MarkRestorePending();
                LoadCharacter(RequireValues(eclEvent, 1)[0]);
                return null;
            case EclEventKind.SelectCharacter:
                // eclvm.pas:EclWho, line 1639: WHO clears charNotFound
                // before the pick, which the next handler pauses for.
                // GDVars.extendedMode (lines 1637-1638, 1644) only gates
                // mouse picks in menucore.pas:MenuHorizontal, which the
                // port does not model.
                CharacterWindow.CharacterNotFound = false;
                return next?.Handle(eclEvent, session);
            case EclEventKind.PartyStrength:
                session.Memory.WriteWord(
                    RequireAddress(eclEvent, 0),
                    party.Strength());
                return null;
            case EclEventKind.CheckParty:
                CheckParty(
                    eclEvent,
                    session);
                return null;
            case EclEventKind.PartySurprise:
                var surprise = RequireValues(eclEvent, 2);
                var partyModifier = party.HasRanger()
                    ? (byte)1
                    : (byte)0;
                session.Memory.WriteWord(
                    RequireWord(surprise[0], eclEvent.Kind),
                    partyModifier);
                session.Memory.WriteWord(
                    RequireWord(surprise[1], eclEvent.Kind),
                    0);
                encounter?.SetSurpriseModifiers(
                    partyModifier,
                    0);
                return null;
            case EclEventKind.FindItem:
                return new(Found: party.HasItem(
                    new(RequireByte(eclEvent, 0))));
            case EclEventKind.FindSpecial:
                return new(Found: party.Current is not null &&
                    party.Current.HasEffect(
                        EffectId.FromChampions(RequireByte(eclEvent, 0))));
            case EclEventKind.DestroyItems:
                DestroyItems(new(RequireByte(eclEvent, 0)));
                return null;
            case EclEventKind.AwardExperience:
                var experience = RequireValues(eclEvent, 2);
                party.AwardExperience(
                    RequireWord(
                        experience[1],
                        eclEvent.Kind),
                    RequireByte(experience[0], eclEvent.Kind) != 0);
                // eclvm.pas:1909-1912 and 1923-1926: the message and its pause, which the screen supplies.
                if (RequireByte(experience[0], eclEvent.Kind) != 0)
                {
                    ExperienceAwarded?.Invoke("Congratulations the party gains experience!", session);
                }
                else if (party.Current is { } gaining)
                {
                    ExperienceAwarded?.Invoke($"Congratulations {gaining.Identity.Name} gains experience!", session);
                }
                return null;
            case EclEventKind.Damage:
                DamageApplications =
                    damage.Apply(
                        party,
                        RequireValues(
                            eclEvent,
                            5));
                if (!party.Members.Any(member => member.InPlay))
                {
                    session.State.DefeatParty();
                }
                damageCompleted?.Invoke(eclEvent, session);
                return null;
            case EclEventKind.Rob:
                RobResults =
                    rob.Apply(
                        party,
                        RequireValues(
                            eclEvent,
                            3));
                return null;
            case EclEventKind.Treasure:
                var nextTreasure =
                    treasure.Apply(
                        RequireValues(
                            eclEvent,
                            8));
                Treasure = new(
                    nextTreasure.Money,
                    nextTreasure.Items
                        .Concat(Treasure?.Items ?? [])
                        .ToArray());
                session.SetTreasure(Treasure);
                return null;
            case EclEventKind.ClearMonsters:
                // eclvm.pas:EclClearMonsters, lines 703-708: CLEAR MONSTERS
                // also empties the pooled treasure money and items.
                Treasure = null;
                session.ConsumeTreasure();
                return next?.Handle(eclEvent, session);
            case EclEventKind.Combat:
                var response = next?.Handle(
                    eclEvent,
                    session) ??
                    throw new InvalidOperationException(
                        "No ECL event handler is configured for Combat.");
                Treasure = null;
                return response;
            case EclEventKind.ProgramMenu:
                // eclvm.pas:EclProgram, lines 1802-1805: the saved
                // character is restored, when restoreChar is set, before
                // the program is read; the next handler runs it.
                SavedCharacter.RestoreIfPending();
                goto default;
            case EclEventKind.FindMemorizedSpell:
                FindMemorizedSpell(eclEvent, session);
                return null;
            case EclEventKind.DumpCharacter:
                DumpCharacter();
                return null;
            case EclEventKind.AddNpc:
                return AddNpc(eclEvent, session);
            default:
                if (next is null)
                {
                    throw new InvalidOperationException(
                        $"No ECL event handler is configured for {eclEvent.Kind}.");
                }

                return next.Handle(eclEvent, session);
        }
    }

    /// <summary>
    /// eclvm.pas:EclAddNpc, lines 1649-1665, through
    /// saveload.pas:AddCreatureToParty, lines 577-591, and AddCharToParty,
    /// lines 593-623.
    /// </summary>
    private EclEventResponse? AddNpc(EclEvent eclEvent, EclSession session)
    {
        var add = RequireValues(eclEvent, 2);
        if (catalog is null)
        {
            throw new InvalidOperationException(
                "ECL ADD NPC requires a creature catalog.");
        }

        var creatureId = RequireByte(add[0], eclEvent.Kind);
        var morale = (byte)(RequireByte(add[1], eclEvent.Kind) / 2 | 0x80);
        // saveload.pas, line 585: a party-size word above 7 adds no one.
        // The port's party also holds at most eight members.
        if (party.SizeWord <= 7 && party.Members.Count < Party.MaximumMembers)
        {
            Join(catalog, creatureId, morale);
            return null;
        }

        // DECIDED (user, 2026-12-31): see Krynn.Core.Characters.FullPartyOffer.
        var npcs = party.Members.Where(member => member.Identity.Npc > 127).ToList();
        var names = npcs.Select(member => member.Identity.Name).ToList();
        var offer = new EclEvent(
            EclEventKind.VerticalMenu,
            Text: FullPartyOffer.Prompt(names),
            Options: FullPartyOffer.Options(names),
            Answered: choice =>
            {
                if (choice >= 1 && choice <= npcs.Count)
                {
                    Dismiss(npcs[choice - 1]);
                    Join(catalog, creatureId, morale);
                }
            });
        return (next ?? throw new InvalidOperationException(
            "ECL ADD NPC with a full party requires a menu handler.")).Handle(offer, session);
    }

    private void Dismiss(Character npc)
    {
        party.TrySelect(npc);
        party.RemoveCurrentCreature();
        if (ReferenceEquals(SavedCharacter.Saved, npc))
        {
            SavedCharacter.ClearRestorePending();
        }
    }

    // eclvm.pas:EclAddNpc, lines 1649-1665.
    private void Join(IEclCreatureCatalog creatures, byte creatureId, byte morale)
    {
        var character = CreateUniqueNpc(creatures, creatureId);
        // saveload.pas, line 588.
        character.Identity.SetCreatureId(creatureId);
        // saveload.pas:AddCharToParty, lines 600-620: appended, current
        // and counted in the party-size word.
        party.Add(character);
        party.TrySelect(character);
        // saveload.pas, lines 621-622: RecalcClassStats when the
        // creature's own NPC byte (before line 1661) is above 127.
        if (character.Identity.Npc > 127)
        {
            classStats?.Recalculate(character);
        }
        // Unimplemented: MapTiles.LoadIconAnim('CPIC', ...) (line 590);
        // combat draws an NPC from its picture without slots.

        // eclvm.pas, lines 1660-1663.
        character.Identity.SetNpc(morale);
        Recalculate(character);
        // PORT DEFECT: CharHlp.DisplayParty (eclvm.pas:1664) is the live
        // roster the screens draw each frame.
    }

    // The catalog builds identities from an index. A member added earlier
    // can still hold the one for the current party size once someone before
    // it has left, and its items may have changed hands.
    private Character CreateUniqueNpc(IEclCreatureCatalog creatures, byte creatureId)
    {
        const int attempts = 256;
        var characterIds = party.Members.Select(member => member.Identity.Id).ToHashSet();
        var itemIds = party.Members
            .SelectMany(member => member.Inventory)
            .Select(item => item.Id)
            .ToHashSet();
        for (var index = party.Members.Count; index < attempts; index++)
        {
            var candidate = creatures.Create(creatureId, index);
            if (!characterIds.Contains(candidate.Identity.Id) &&
                !candidate.Inventory.Any(item => itemIds.Contains(item.Id)))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            $"ECL creature catalog {creatureId} could not produce a unique character identity.");
    }

    /// <summary>
    /// eclvm.pas:EclDump, lines 1834-1842, through
    /// chargen.pas:RemoveCreature(False, True), lines 1242-1267: the
    /// current member leaves the party, the one before it (the new head
    /// when the first was removed) becomes current and is saved, and the
    /// party-size word is decremented.
    /// </summary>
    /// <summary>
    /// eclvm.pas:EclLoadCharacter, lines 182-206, after restoreChar is set
    /// (line 182).
    /// </summary>
    private void LoadCharacter(ushort value)
    {
        // Lines 186-198: the low seven bits name the position. A position
        // past the party keeps the current character and raises
        // charNotFound.
        var removeRequested = (value & 0x80) != 0;
        CharacterWindow.CharacterNotFound =
            !party.TrySelectIndex(value & 0x7F);
        // Lines 199-206: bit 7 removes the current character when both
        // flags are set (see RemoveCharacterPending for why they never are
        // in this source). The removal runs whether or not the position
        // was found, so a miss removes the character that stayed current.
        if (!removeRequested ||
            !RemoveCharacterPending ||
            !CharacterWindow.CharacterNameCleared)
        {
            return;
        }

        // Lines 200-201: removing the saved character cancels its restore.
        // Both nil (an empty party) also compare equal.
        if (ReferenceEquals(SavedCharacter.Saved, party.Current))
        {
            SavedCharacter.ClearRestorePending();
        }

        // Line 202: RemoveCreature(False, True) lowers the party-size word
        // and frees the icon slot.
        // PORT DEFECT: chargen.pas, lines 1252 and 1259, free the icon
        // slot, which the port does not have (see DumpCharacter).
        party.RemoveCurrentCreature();
        // PORT DEFECT: line 203, CharHlp.DisplayParty(curChar), is the live
        // roster the screens draw each frame (see DumpCharacter).
        RemoveCharacterPending = false;
        CharacterWindow.CharacterNameCleared = false;
    }

    private void DumpCharacter()
    {
        // chargen.pas, line 1246: an empty party is left as it is.
        // Lines 1256 and 1264 lower the party-size word (Party.SizeWord,
        // GBVM $7F3E).
        party.RemoveCurrentCreature();
        // eclvm.pas:EclDump, line 1841: the member that became current
        // is the one EXIT, PROGRAM and NewEclDone restore, so they never
        // select the removed record.
        SavedCharacter.Save();
        // PORT DEFECT: chargen.pas, lines 1252 and 1259,
        // MapTiles.FreeIconAnim(orderNumber) frees the member's icon slot
        // (maptiles.pas, lines 90-99). The port has no order-numbered icon
        // slots: combat builds each member's icon from its appearance
        // (MonoGameCombat), so the removed member simply is not drawn, and
        // its decoded pictures stay in the texture cache.
        // PORT DEFECT: eclvm.pas, line 1842, CharHlp.DisplayParty(curChar)
        // draws the roster once; the screens that show the roster draw it
        // from the live party every frame, with Party.Current highlighted
        // (see the charhlp DisplayParty mapping row for the screens that
        // do not draw it yet).
    }

    public IReadOnlyList<EclDamageApplication>
        DamageApplications { get; private set; } = [];

    /// <summary>
    /// eclvm.pas:EclDestroyItems, lines 1863-1889: every matching item
    /// is unreadied through ToggleReadyItem when readied, then removed,
    /// and every member is recalculated, whether or not it lost an item.
    /// </summary>
    private void DestroyItems(ItemTypeId type)
    {
        if (equipment is null)
        {
            // PORT DEFECT: eclvm.pas:1880. Without an item catalog the
            // item is unreadied without ToggleReadyItem, so a special
            // item's effect is not removed (viewchar.pas:625-628).
            party.DestroyItems(type);
        }
        else
        {
            foreach (var member in party.Members)
            {
                foreach (var item in member.Inventory
                    .Where(item => item.Type == type)
                    .ToArray())
                {
                    // eclvm.pas:1880. A cursed item stays readied
                    // (viewchar.pas:623-624) and is removed anyway.
                    // Unimplemented: the "It's Cursed" bottom line.
                    if (item.Equipped)
                    {
                        equipment.Toggle(member, item);
                    }

                    member.RemoveItem(item.Id);
                }
            }
        }

        // eclvm.pas:1885.
        foreach (var member in party.Members)
        {
            Recalculate(member);
        }
    }

    private void Recalculate(Character character)
    {
        // PORT DEFECT: eclvm.pas:1663 and 1885 call CharHlp.RecalcStats
        // unconditionally; the port skips it without an item catalog.
        recalculation?.Recalculate(character);
    }

    public IReadOnlyList<EclDamageApplication>
        ConsumeDamageApplications()
    {
        var consumed = DamageApplications;
        DamageApplications = [];
        return consumed;
    }

    public IReadOnlyList<EclRobResult>
        RobResults { get; private set; } = [];

    public EclTreasureResult? Treasure
    {
        get;
        private set;
    }

    /// <summary>
    /// Replaces the pending treasure's money, keeping its items. A shop
    /// leaves its money pool in the treasure money (shop.pas:ShopMainMenu,
    /// line 214, and money.pas:TakeMoney).
    /// </summary>
    public void SetTreasureMoney(
        Money money,
        EclSession session)
    {
        ArgumentNullException.ThrowIfNull(money);
        ArgumentNullException.ThrowIfNull(session);
        Treasure = new(money, Treasure?.Items ?? []);
        session.SetTreasure(Treasure);
    }

    public EclTreasureResult? ConsumeTreasure()
    {
        var consumed = Treasure;
        Treasure = null;
        return consumed;
    }

    private static IReadOnlyList<ushort> RequireValues(
        EclEvent eclEvent,
        int count)
    {
        if (eclEvent.Values is not { Count: var actual } ||
            actual != count)
        {
            throw new InvalidOperationException(
                $"ECL event {eclEvent.Kind} requires {count} values.");
        }

        return eclEvent.Values;
    }

    private void CheckParty(
        EclEvent eclEvent,
        EclSession session)
    {
        var values = RequireValues(eclEvent, 6);
        var attribute = values[0];
        var addresses = values
            .Skip(2)
            .Select(value => RequireWord(value, eclEvent.Kind))
            .ToArray();
        PartyMetric? metric = null;
        var found = false;
        // eclvm.pas:795-798: $7C00 is taken from the attribute, so the effect search (case key -$7C00) is a raw 0.
        if (attribute == 0)
        {
            found = party.HasEffect(
                EffectId.FromChampions(RequireByte(
                    values[1],
                    eclEvent.Kind)));
        }

        else
        {
            var offset = attribute - 0x7C00;
            metric = offset switch
            {
                0x19 => party.Measure(member =>
                    member.Abilities[Ability.Charisma].Current),
                >= 0xA5 and <= 0xAC => party.Measure(member =>
                    member.Runtime.GetThiefSkill(offset - 0xA5)),
                0x9F => party.Measure(
                    member => CharacterMovement.Current(member)),
                _ => null,
            };
        }

        if (attribute == 0 || metric is not null)
        {
            session.Memory.WriteWord(
                addresses[0],
                metric?.Minimum ?? 0);
            session.Memory.WriteWord(
                addresses[1],
                metric?.Maximum ?? 0);
            session.Memory.WriteWord(
                addresses[2],
                metric?.Average ?? 0);
            session.Memory.WriteWord(
                addresses[3],
                found ? (ushort)1 : (ushort)0);
        }
    }

    private void FindMemorizedSpell(
        EclEvent eclEvent,
        EclSession session)
    {
        var values = RequireValues(eclEvent, 3);
        var match = party.FindMemorizedSpell(
            SpellId.FromChampions(RequireByte(values[0], eclEvent.Kind)));
        session.Memory.WriteWord(
            RequireWord(values[1], eclEvent.Kind),
            match?.Slot ?? 255);
        session.Memory.WriteWord(
            RequireWord(values[2], eclEvent.Kind),
            match?.PartyIndex ??
                (party.Members.Count == 0
                    ? (ushort)0
                    : checked((ushort)(party.Members.Count - 1))));
    }

    private static ushort RequireAddress(EclEvent eclEvent, int index) =>
        RequireWord(
            RequireValues(eclEvent, index + 1)[index],
            eclEvent.Kind);

    private static byte RequireByte(EclEvent eclEvent, int index) =>
        RequireByte(
            RequireValues(eclEvent, index + 1)[index],
            eclEvent.Kind);

    private static byte RequireByte(
        ushort value,
        EclEventKind kind) =>
        value <= byte.MaxValue
            ? (byte)value
            : throw new InvalidOperationException(
                $"ECL event {kind} value {value} is not a byte.");

    private static ushort RequireWord(
        ushort value,
        EclEventKind kind) => value;
}
