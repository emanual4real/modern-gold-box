using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclPartyEventHandlerTests
{
    [Fact]
    public void HandlesSelectionItemAndEffectQueries()
    {
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        first.AddItem(new(
            new(1),
            "Hoopak",
            KnownItemTypes.Hoopak,
            new StandardItemData(0, 0, 0)));
        second.AddEffect(new(new(EffectKind.Snakes), 0, 0, 0));
        var party = new Party([first, second]);
        var handler = new EclPartyEventHandler(party);
        var session = CreateSession();

        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [1]),
            session);
        var item = handler.Handle(
            new(
                EclEventKind.FindItem,
                Values: [KnownItemTypes.Hoopak.Value]),
            session);
        party.TrySelectIndex(1);
        var effect = handler.Handle(
            new(
                EclEventKind.FindSpecial,
                Values: [3]),
            session);

        Assert.Same(second, party.Current);
        Assert.True(item?.Found);
        Assert.True(effect?.Found);
    }

    [Fact]
    public void WhoClearsCharacterNotFoundAndPassesThePickOn()
    {
        // eclvm.pas:EclWho, lines 1639-1643: charNotFound is cleared, then
        // SelectChar asks; the pick is left to the next handler.
        var party = new Party([CreateCharacter(1), CreateCharacter(2)]);
        var forwarded = new List<EclEventKind>();
        var handler = new EclPartyEventHandler(
            party,
            next: new ForwardRecorder(forwarded));
        var session = CreateSession();
        session.Memory.CharacterWindow = handler.CharacterWindow;
        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [5]),
            session);
        Assert.True(handler.CharacterWindow.CharacterNotFound);

        handler.Handle(
            new(EclEventKind.SelectCharacter, Text: "WHO WILL TRY?"),
            session);

        Assert.False(handler.CharacterWindow.CharacterNotFound);
        Assert.Equal([EclEventKind.SelectCharacter], forwarded);
        Assert.Equal(1, session.Memory.ReadWord(0x7D00));
    }

    [Fact]
    public void LoadCharacterPastThePartyRaisesCharacterNotFound()
    {
        // eclvm.pas:EclLoadCharacter, lines 186-198: the low seven bits
        // name the position; past the party the current character stays and
        // charNotFound is set, and a later find clears it.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([first, second]);
        var handler = new EclPartyEventHandler(party);
        var session = CreateSession();
        session.Memory.CharacterWindow = handler.CharacterWindow;

        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [0x81]),
            session);
        Assert.Same(second, party.Current);
        Assert.False(handler.CharacterWindow.CharacterNotFound);
        Assert.Equal(1, session.Memory.ReadWord(0x7D00));

        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [2]),
            session);
        Assert.Same(second, party.Current);
        Assert.True(handler.CharacterWindow.CharacterNotFound);
        Assert.Equal(0, session.Memory.ReadWord(0x7D00));

        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [0]),
            session);
        Assert.Same(first, party.Current);
        Assert.False(handler.CharacterWindow.CharacterNotFound);
    }

    [Fact]
    public void LoadCharacterBitSevenRemovesNoOneWithoutRemovalPending()
    {
        // eclvm.pas:EclLoadCharacter, line 199: bit 7 removes only when
        // removeCharPending is set, which no CoK code does (SOURCE DEFECT
        // on EclPartyEventHandler.RemoveCharacterPending). A cleared name
        // alone removes no one and leaves charNameCleared set.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([first, second]);
        var handler = new EclPartyEventHandler(party);
        var session = CreateSession();
        session.Memory.CharacterWindow = handler.CharacterWindow;
        session.Memory.WriteWord(0x7C00, 0);

        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [0x81]),
            session);

        Assert.Equal([first, second], party.Members);
        Assert.Same(second, party.Current);
        Assert.True(handler.CharacterWindow.CharacterNameCleared);
    }

    [Fact]
    public void LoadCharacterBitSevenRemovesNoOneWithoutTheNameCleared()
    {
        // eclvm.pas:EclLoadCharacter, line 199 also needs charNameCleared.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([first, second]);
        var handler = new EclPartyEventHandler(party)
        {
            RemoveCharacterPending = true,
        };

        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [0x81]),
            CreateSession());

        Assert.Equal([first, second], party.Members);
        Assert.True(handler.RemoveCharacterPending);
    }

    [Fact]
    public void LoadCharacterWithoutBitSevenRemovesNoOne()
    {
        // eclvm.pas:EclLoadCharacter, lines 187 and 199: highBit is 0.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([first, second]);
        var handler = new EclPartyEventHandler(party)
        {
            RemoveCharacterPending = true,
        };
        handler.CharacterWindow.CharacterNameCleared = true;

        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [1]),
            CreateSession());

        Assert.Equal([first, second], party.Members);
        Assert.True(handler.RemoveCharacterPending);
        Assert.True(handler.CharacterWindow.CharacterNameCleared);
    }

    [Fact]
    public void LoadCharacterBitSevenRemovesTheSelectedMember()
    {
        // eclvm.pas:EclLoadCharacter, lines 199-206: with both flags set,
        // RemoveCreature(False, True) removes the selected member, makes
        // its predecessor current, lowers the party-size word
        // (chargen.pas, lines 1248-1256) and clears both flags. The saved
        // character is another member, so restoreChar stays set.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var third = CreateCharacter(3);
        var party = new Party([first, second, third]);
        var handler = new EclPartyEventHandler(party)
        {
            RemoveCharacterPending = true,
        };
        var session = CreateSession();
        session.Memory.CharacterWindow = handler.CharacterWindow;
        session.Memory.WriteWord(0x7F3E, 3);
        session.Memory.WriteWord(0x7C00, 0);
        handler.SavedCharacter.Save();

        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [0x81]),
            session);

        Assert.Equal([first, third], party.Members);
        Assert.Same(first, party.Current);
        Assert.Equal(2, session.Memory.ReadWord(0x7F3E));
        Assert.False(handler.RemoveCharacterPending);
        Assert.False(handler.CharacterWindow.CharacterNameCleared);
        Assert.False(handler.CharacterWindow.CharacterNotFound);
        Assert.True(handler.SavedCharacter.RestorePending);
    }

    [Fact]
    public void LoadCharacterBitSevenRemovingTheSavedMemberCancelsRestore()
    {
        // eclvm.pas:EclLoadCharacter, lines 200-201: when the member to
        // remove is savedChar, restoreChar := 0, so EXIT keeps the member
        // that became current.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([first, second]);
        party.TrySelectIndex(1);
        var handler = new EclPartyEventHandler(party)
        {
            RemoveCharacterPending = true,
        };
        handler.CharacterWindow.CharacterNameCleared = true;
        var session = CreateSession();
        handler.SavedCharacter.Save();

        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [0x81]),
            session);
        Assert.False(handler.SavedCharacter.RestorePending);

        handler.ScriptExited(session);

        Assert.Equal([first], party.Members);
        Assert.Same(first, party.Current);
    }

    [Fact]
    public void LoadCharacterBitSevenPastThePartyRemovesTheCurrentMember()
    {
        // eclvm.pas:EclLoadCharacter, lines 194-202: a position past the
        // party keeps curChar and sets charNotFound, and line 199 does not
        // test charNotFound, so the current member is removed.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([first, second]);
        party.TrySelectIndex(1);
        var handler = new EclPartyEventHandler(party)
        {
            RemoveCharacterPending = true,
        };
        handler.CharacterWindow.CharacterNameCleared = true;

        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [0x85]),
            CreateSession());

        Assert.True(handler.CharacterWindow.CharacterNotFound);
        Assert.Equal([first], party.Members);
        Assert.Same(first, party.Current);
    }

    [Fact]
    public void InitializeEclClearsBothRemovalFlags()
    {
        // eclmenu.pas:EclInit, lines 271-272.
        var handler = new EclPartyEventHandler(new([CreateCharacter(1)]))
        {
            RemoveCharacterPending = true,
        };
        handler.CharacterWindow.CharacterNameCleared = true;

        handler.InitializeEcl();

        Assert.False(handler.RemoveCharacterPending);
        Assert.False(handler.CharacterWindow.CharacterNameCleared);
    }

    [Fact]
    public void WritesStrengthAndRangerSurpriseToGbvm()
    {
        var ranger = CreateCharacter(
            1,
            CharacterClass.ClericRanger);
        ranger.CurrentHitPoints = 20;
        ranger.Runtime.FrontArmorClass = -5;
        ranger.Runtime.AdjustedThac0 = 44;
        ranger.Progression.SetClassLevel(0, 3);
        ranger.Progression.SetClassLevel(5, 2);
        var handler = new EclPartyEventHandler(new([ranger]));
        var session = CreateSession();

        handler.Handle(
            new(EclEventKind.PartyStrength, Values: [0x4B00]),
            session);
        handler.Handle(
            new(
                EclEventKind.PartySurprise,
                Values: [0x4B01, 0x4B02]),
            session);

        Assert.Equal(9, session.Memory.ReadWord(0x4B00));
        Assert.Equal(1, session.Memory.ReadWord(0x4B01));
        Assert.Equal(0, session.Memory.ReadWord(0x4B02));
    }

    [Fact]
    public void DestroysItemsAndAwardsClassDividedExperience()
    {
        var character = CreateCharacter(1);
        character.Progression.SetClassLevel(0, 2);
        character.Progression.SetClassLevel(5, 1);
        character.AddItem(new(
            new(1),
            "Hoopak",
            KnownItemTypes.Hoopak,
            new StandardItemData(0, 0, 0)));
        var party = new Party([character]);
        var handler = new EclPartyEventHandler(party);
        var session = CreateSession();

        handler.Handle(
            new(
                EclEventKind.DestroyItems,
                Values: [KnownItemTypes.Hoopak.Value]),
            session);
        handler.Handle(
            new(
                EclEventKind.AwardExperience,
                Values: [0, 100]),
            session);

        Assert.Empty(character.Inventory);
        Assert.Equal(50, character.Progression.Experience);
    }

    [Fact]
    public void CheckPartyWritesMinimumMaximumAverageAndFound()
    {
        var first = CreateCharacter(1);
        first.Progression.MovementBase = 24;
        first.Runtime.CurrentMovement = 0;
        var second = CreateCharacter(2);
        second.Runtime.CurrentMovement = 12;
        var handler = new EclPartyEventHandler(
            new([first, second]));
        var session = CreateSession();

        handler.Handle(
            new(
                EclEventKind.CheckParty,
                Values: [0x7C9F, 0, 0x4B00, 0x4B01, 0x4B02, 0x4B03]),
            session);

        Assert.Equal(0, session.Memory.ReadWord(0x4B00));
        Assert.Equal(12, session.Memory.ReadWord(0x4B01));
        Assert.Equal(6, session.Memory.ReadWord(0x4B02));
        Assert.Equal(0, session.Memory.ReadWord(0x4B03));
    }

    // eclvm.pas:795-798: $7C00 is taken from the attribute, so the effect search is a raw attribute of 0.
    [Fact]
    public void CheckPartyWithAttributeZeroSearchesForTheEffect()
    {
        var handler = new EclPartyEventHandler(new([CreateCharacter(1)]));
        var session = CreateSession();
        session.Memory.WriteWord(0x4B00, 7);
        session.Memory.WriteWord(0x4B03, 7);

        handler.Handle(
            new(EclEventKind.CheckParty, Values: [0, 32, 0x4B00, 0x4B01, 0x4B02, 0x4B03]),
            session);

        Assert.Equal(0, session.Memory.ReadWord(0x4B00));
        Assert.Equal(0, session.Memory.ReadWord(0x4B03));
    }

    [Fact]
    public void PartySurpriseModifierFlowsThroughGbvmIntoSurprise()
    {
        var party = new Party(
        [
            CreateCharacter(1, CharacterClass.Ranger),
        ]);
        var encounter = new EclEncounterState();
        var handler = new EclPartyEventHandler(
            party,
            encounter: encounter);
        var session = CreateSessionWithCode(
        [
            0x23,
            1, 0x00, 0x4B,
            0, 3,
            0, 1,
            1, 0x01, 0x4B,
        ]);
        handler.Handle(
            new(
                EclEventKind.PartySurprise,
                Values: [0x4B00, 0x4B01]),
            session);

        var surprise = new EclVirtualMachine(
            new FixedRandom(1)).Execute(session);

        Assert.Equal(1, encounter.PartySurpriseModifier);
        Assert.Equal((ushort)2, surprise.Event?.Value);
    }

    [Fact]
    public void WritesMemorizedSpellSlotAndPartyIndex()
    {
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        second.Spells.SetMemorized(4, new(SpellKind.BurningHands));
        var handler = new EclPartyEventHandler(
            new([first, second]));
        var session = CreateSession();

        handler.Handle(
            new(
                EclEventKind.FindMemorizedSpell,
                Values: [9, 0x4B00, 0x4B01]),
            session);

        Assert.Equal(4, session.Memory.ReadWord(0x4B00));
        Assert.Equal(1, session.Memory.ReadWord(0x4B01));
    }

    [Fact]
    public void MissingMemorizedSpellWritesSlot255AndTheLastPosition()
    {
        // eclvm.pas:EclSpell, lines 1683-1705: the search compares the
        // memorized byte, so a pending spell (bit 7 set) does not match;
        // with no match the slot is 255 and the position stays at the last
        // member's.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var third = CreateCharacter(3);
        first.Spells.SetMemorized(0, new(SpellKind.ResistCold));
        second.Spells.SetMemorized(2, new(SpellKind.BurningHands), pending: true);
        var handler = new EclPartyEventHandler(
            new([first, second, third]));
        var session = CreateSession();

        handler.Handle(
            new(
                EclEventKind.FindMemorizedSpell,
                Values: [9, 0x4B00, 0x4B01]),
            session);

        Assert.Equal(255, session.Memory.ReadWord(0x4B00));
        Assert.Equal(2, session.Memory.ReadWord(0x4B01));
    }

    [Fact]
    public void DumpRemovesTheCurrentMemberAndSelectsThePreviousOne()
    {
        // eclvm.pas:EclDump, lines 1834-1842, and
        // chargen.pas:RemoveCreature, lines 1246-1257.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var third = CreateCharacter(3);
        var party = new Party([first, second, third]);
        party.TrySelectIndex(2);
        var handler = new EclPartyEventHandler(party);

        var response = handler.Handle(
            new(EclEventKind.DumpCharacter),
            CreateSession());

        Assert.Null(response);
        Assert.Equal([first, second], party.Members);
        Assert.Same(second, party.Current);
    }

    [Fact]
    public void DumpOfTheFirstMemberSelectsTheNewHead()
    {
        // chargen.pas:RemoveCreature, lines 1258-1264: removing the head
        // makes the next member both head and current.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([first, second]);
        var handler = new EclPartyEventHandler(party);

        handler.Handle(
            new(EclEventKind.DumpCharacter),
            CreateSession());

        Assert.Equal([second], party.Members);
        Assert.Same(second, party.Current);
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(0, 0xFFFF)]
    public void DumpDecrementsThePartySizeWord(ushort before, ushort after)
    {
        // chargen.pas:RemoveCreature, lines 1256 and 1264:
        // Dec(zone1^.partySize), the Word at GBVM $7F3E, wrapping at 0.
        var party = new Party([CreateCharacter(1), CreateCharacter(2)]);
        var handler = new EclPartyEventHandler(party);
        var session = CreateSession();
        session.Memory.CharacterWindow = handler.CharacterWindow;
        session.Memory.WriteWord(0x7F3E, before);

        handler.Handle(new(EclEventKind.DumpCharacter), session);

        Assert.Equal(after, session.Memory.ReadWord(0x7F3E));
    }

    [Fact]
    public void DumpOfAnEmptyPartyKeepsThePartySizeAndSavesNoOne()
    {
        // chargen.pas:RemoveCreature, line 1246, does nothing without a
        // party head; eclvm.pas:EclDump, line 1841, still saves curChar.
        var party = new Party([]);
        var handler = new EclPartyEventHandler(party);
        var session = CreateSession();
        session.Memory.CharacterWindow = handler.CharacterWindow;
        session.Memory.WriteWord(0x7F3E, 4);

        handler.Handle(new(EclEventKind.DumpCharacter), session);

        Assert.Equal(4, session.Memory.ReadWord(0x7F3E));
        Assert.Null(handler.SavedCharacter.Saved);
    }

    [Fact]
    public void DumpSavesTheMemberThatBecameCurrent()
    {
        // eclvm.pas:EclDump, line 1841: savedChar := curChar after the
        // removal, so a later EXIT restores that member, not the removed
        // one (EclLoadCharacter, line 182; EclExit, lines 59-62).
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var third = CreateCharacter(3);
        var party = new Party([first, second, third]);
        party.TrySelectIndex(2);
        var handler = new EclPartyEventHandler(party);
        var session = CreateSession();
        handler.SavedCharacter.Save();

        handler.Handle(
            new(EclEventKind.DumpCharacter),
            session);
        Assert.Same(second, handler.SavedCharacter.Saved);

        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [0]),
            session);
        Assert.Same(first, party.Current);
        handler.ScriptExited(session);

        Assert.Same(second, party.Current);
        Assert.False(handler.SavedCharacter.RestorePending);
    }

    [Fact]
    public void ExitRestoresOnlyAfterLoadCharacter()
    {
        // eclvm.pas:EclExit, lines 59-62: restoreChar is set only by LOAD
        // CHARACTER (line 182), so a pick that does not use it stays.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([first, second]);
        var handler = new EclPartyEventHandler(party);
        var session = CreateSession();
        handler.SavedCharacter.Save();

        party.TrySelectIndex(1);
        handler.ScriptExited(session);

        Assert.Same(second, party.Current);
    }

    [Fact]
    public void ProgramRestoresTheSavedCharacterBeforeRunningTheProgram()
    {
        // eclvm.pas:EclProgram, lines 1802-1805: restore and clear
        // restoreChar, then the program goes to the next handler.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([first, second]);
        var forwarded = new List<EclEventKind>();
        var handler = new EclPartyEventHandler(
            party,
            next: new ForwardRecorder(forwarded));
        var session = CreateSession();
        handler.SavedCharacter.Save();
        handler.Handle(
            new(EclEventKind.LoadCharacter, Values: [1]),
            session);

        handler.Handle(
            new(EclEventKind.ProgramMenu, Values: [9]),
            session);

        Assert.Same(first, party.Current);
        Assert.False(handler.SavedCharacter.RestorePending);
        Assert.Equal([EclEventKind.ProgramMenu], forwarded);
    }

    [Fact]
    public void RestoreKeepsTheCurrentMemberWhenTheSavedOneHasLeft()
    {
        // SOURCE DEFECT: eclvm.pas:NewEclDone, line 2043, assigns a freed
        // savedChar when that member was removed after the save; C# keeps
        // the current member.
        var first = CreateCharacter(1);
        var second = CreateCharacter(2);
        var party = new Party([first, second]);
        var handler = new EclPartyEventHandler(party);
        handler.SavedCharacter.Save();
        party.RemoveCurrentCreature();

        handler.SavedCharacter.Restore();

        Assert.Same(second, party.Current);
    }

    [Fact]
    public void ClearMonstersEmptiesThePendingTreasure()
    {
        // eclvm.pas:EclClearMonsters, lines 703-708, frees the treasure
        // money and items, so a shop stocked again after it does not
        // carry the earlier goods.
        var stock = new Item(
            new(1),
            "Long Sword",
            new(5),
            new StandardItemData(0, 0, 0));
        var handler = new EclPartyEventHandler(
            new([CreateCharacter(1)]),
            fixedTreasureLoader: _ => [stock]);
        var session = CreateSession();
        var treasure = new EclEvent(
            EclEventKind.Treasure,
            Values: [0, 0, 0, 0, 3, 0, 0, 16]);

        handler.Handle(treasure, session);
        handler.Handle(treasure, session);
        Assert.Equal(2, handler.Treasure?.Items.Count);

        handler.Handle(new(EclEventKind.ClearMonsters), session);

        Assert.Null(handler.Treasure);
        Assert.Null(session.ConsumeTreasure());

        handler.Handle(treasure, session);
        Assert.Single(handler.Treasure!.Items);
    }

    [Fact]
    public void ReplacingTreasureMoneyKeepsTheItems()
    {
        var stock = new Item(
            new(1),
            "Long Sword",
            new(5),
            new StandardItemData(0, 0, 0));
        var handler = new EclPartyEventHandler(
            new([CreateCharacter(1)]),
            fixedTreasureLoader: _ => [stock]);
        var session = CreateSession();
        handler.Handle(
            new(EclEventKind.Treasure, Values: [0, 0, 0, 0, 3, 0, 0, 16]),
            session);

        handler.SetTreasureMoney(
            Money.Empty with { Steel = 9 },
            session);

        Assert.Equal(9, handler.Treasure!.Money.Steel);
        Assert.Same(stock, Assert.Single(handler.Treasure.Items));
        Assert.Equal(9, session.ConsumeTreasure()!.Money.Steel);
    }

    private static EclSession CreateSession() =>
        new(new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
            new byte[20],
            0));

    private static EclSession CreateSessionWithCode(byte[] code) =>
        new(new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
            code,
            0));

    private static Character CreateCharacter(
        int id,
        CharacterClass characterClass = CharacterClass.Fighter) =>
        new(
            new CharacterIdentity(
                new(id),
                $"Member {id}",
                Race.Human,
                characterClass,
                0,
                0),
            new(),
            new());

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class ForwardRecorder(List<EclEventKind> events)
        : IEclEventHandler
    {
        public EclEventResponse? Handle(
            EclEvent eclEvent,
            EclSession session)
        {
            events.Add(eclEvent.Kind);
            return null;
        }
    }
}
