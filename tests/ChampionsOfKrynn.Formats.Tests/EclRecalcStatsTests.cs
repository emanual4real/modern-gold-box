using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

/// <summary>
/// CharHlp.RecalcStats at the ECL call sites: eclvm.pas:EclAddNpc
/// (line 1663) and eclvm.pas:EclDestroyItems (lines 1863-1889).
/// </summary>
public sealed class EclRecalcStatsTests
{
    private const byte ScrollType = 40;

    [Fact]
    public void DestroyItemsUnreadiesRemovesAndRecalculatesEveryMember()
    {
        // eclvm.pas:1880: a readied match goes through ToggleReadyItem,
        // whose unready removes the special effect (viewchar.pas:625-628);
        // line 1885 recalculates every member, matched or not.
        var catalog = Catalog();
        var equipment = new EquipmentCommand(catalog);
        var holder = Character(1);
        holder.Abilities[Ability.Strength] = new(10, 10);
        holder.Runtime.ClassMask = 0x08;
        var scroll = StrengthScroll();
        holder.AddItem(scroll);
        Assert.True(equipment.Toggle(holder, scroll).Succeeded);
        Assert.Equal(19, holder.Abilities[Ability.Strength].Current);
        var bystander = Character(2);
        holder.Runtime.AdjustedThac0 = 99;
        bystander.Runtime.AdjustedThac0 = 99;
        var party = new Party([holder, bystander]);
        var handler = new EclPartyEventHandler(
            party,
            random: new FixedRandom(),
            equipment: equipment,
            recalculation: new EquipmentRecalculationService(catalog));

        handler.Handle(
            new(EclEventKind.DestroyItems, Values: [ScrollType]),
            Session());

        Assert.Empty(holder.Inventory);
        Assert.Equal(10, holder.Abilities[Ability.Strength].Current);
        AssertRecalculatedThac0(holder);
        AssertRecalculatedThac0(bystander);
    }

    [Fact]
    public void AddNpcRecalculatesTheNewMember()
    {
        // eclvm.pas:EclAddNpc, lines 1655-1663: the morale is set, then
        // RecalcStats runs on the new member.
        var npc = Character(7);
        npc.Runtime.AdjustedThac0 = 99;
        var party = new Party([Character(1)]);
        var handler = new EclPartyEventHandler(
            party,
            new SingleCreatureCatalog(npc),
            random: new FixedRandom(),
            recalculation: new EquipmentRecalculationService(Catalog()));

        handler.Handle(
            new(EclEventKind.AddNpc, Values: [60, 100]),
            Session());

        Assert.Same(npc, party.Members[1]);
        Assert.Equal(0x80 | 50, npc.Identity.Npc);
        AssertRecalculatedThac0(npc);
    }

    [Fact]
    public void AddNpcKeepsTheMonsterNumberAsItsCreatureId()
    {
        // saveload.pas:AddCreatureToParty, line 588.
        var npc = Character(7);
        var party = new Party([Character(1)]);
        var handler = new EclPartyEventHandler(
            party,
            new SingleCreatureCatalog(npc));

        handler.Handle(
            new(EclEventKind.AddNpc, Values: [60, 100]),
            Session());

        Assert.Equal(60, npc.Identity.CreatureId);
    }

    [Fact]
    public void AddNpcCountsTheNpcAndMakesItCurrent()
    {
        // saveload.pas:AddCharToParty, lines 606 and 620: the new member is
        // current and the party-size word rises.
        var npc = Character(7);
        var party = new Party([Character(1)]);
        var handler = new EclPartyEventHandler(
            party,
            new SingleCreatureCatalog(npc));
        Assert.Equal(1, party.SizeWord);

        handler.Handle(
            new(EclEventKind.AddNpc, Values: [60, 100]),
            Session());

        Assert.Equal(2, party.SizeWord);
        Assert.Same(npc, party.Current);
    }

    [Theory]
    [InlineData(0x90, true)]
    [InlineData(0x10, false)]
    public void AddNpcRecalculatesClassStatsOnlyForACreatureNpcByteAbove127(
        byte creatureNpc,
        bool recalculated)
    {
        // saveload.pas:AddCharToParty, lines 621-622: RecalcClassStats when
        // the creature's own NPC byte, before EclAddNpc sets the morale
        // (eclvm.pas, line 1661), is above 127.
        var npc = Character(7);
        npc.Identity.SetNpc(creatureNpc);
        npc.Progression.BaseThac0 = 1;
        var party = new Party([Character(1)]);
        var handler = new EclPartyEventHandler(
            party,
            new SingleCreatureCatalog(npc),
            classStats: new CharacterDerivedStatCalculator());

        handler.Handle(
            new(EclEventKind.AddNpc, Values: [60, 100]),
            Session());

        Assert.Equal(recalculated, npc.Progression.BaseThac0 != 1);
        Assert.Equal(0x80 | 50, npc.Identity.Npc);
    }

    [Fact]
    public void AddNpcAfterAMemberLeftStillGetsItsOwnIdentity()
    {
        // saveload.pas:AddCharToParty, lines 593-623, links a new record
        // whoever left before it. Here an earlier NPC moved down a place and
        // holds the identity the catalog builds for the current party size.
        var party = new Party([Character(1), Character(1002)]);
        var handler = new EclPartyEventHandler(party, new IndexedCatalog());

        handler.Handle(
            new(EclEventKind.AddNpc, Values: [60, 100]),
            Session());

        Assert.Equal(3, party.Members.Count);
        Assert.Equal(new CharacterId(1003), party.Members[2].Identity.Id);
    }

    // DECIDED (user, 2026-12-31): a full party is offered the dismissal of an NPC in place of eclvm.pas:1660-1663 changing a member.
    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void AddNpcToAFullPartyAsksWhichNpcToDismiss(ushort choice, bool joins)
    {
        var hero = Character(1);
        var follower = Character(2);
        follower.Identity.SetNpc(0x90);
        var npc = Character(7);
        var party = new Party([hero, follower]) { SizeWord = 8 };
        var menu = new MenuRecorder();
        var handler = new EclPartyEventHandler(party, new SingleCreatureCatalog(npc), menu);

        handler.Handle(new(EclEventKind.AddNpc, Values: [60, 100]), Session());

        var offer = menu.Event!;
        Assert.Equal(EclEventKind.VerticalMenu, offer.Kind);
        Assert.Equal("Your party is full. Dismiss whom?", offer.Text);
        Assert.Equal(["No one", "Hero 2"], offer.Options!);
        Assert.Equal([hero, follower], party.Members);

        new EclScriptCoordinator(new EclVirtualMachine(new FixedRandom()), new()).Resume(Session(), offer, new(Number: choice));

        Assert.Equal(joins ? [hero, npc] : [hero, follower], party.Members);
        Assert.Equal(8, party.SizeWord);
        Assert.Equal(0, hero.Identity.Npc);
        Assert.Equal(joins ? 0x80 | 50 : 0, npc.Identity.Npc);
    }

    [Fact]
    public void AddNpcToAFullPartyWithNoNpcOnlySaysSo()
    {
        var hero = Character(1);
        var party = new Party([hero]) { SizeWord = 8 };
        var menu = new MenuRecorder();
        var handler = new EclPartyEventHandler(party, new SingleCreatureCatalog(Character(7)), menu);

        handler.Handle(new(EclEventKind.AddNpc, Values: [60, 100]), Session());

        Assert.Equal("Your party is full.", menu.Event!.Text);
        Assert.Equal(["Continue"], menu.Event.Options!);
        menu.Event.Answered!(0);
        Assert.Equal([hero], party.Members);
        Assert.Equal(0, hero.Identity.Npc);
    }

    [Fact]
    public void PartySizeWordIsReadAndWrittenThroughZoneOne()
    {
        // eclmenu.pas:SpecialReadZ1, line 566, reads zone1 $33E, GBVM
        // $7F3E; a write stores zone1^.partySize itself.
        var party = new Party([Character(1), Character(2)]);
        var handler = new EclPartyEventHandler(party);
        var session = Session();
        session.Memory.CharacterWindow = handler.CharacterWindow;
        Assert.Equal(2, session.Memory.ReadWord(0x7F3E));

        session.Memory.WriteWord(0x7F3E, 5);

        Assert.Equal(5, party.SizeWord);
        Assert.Equal(5, session.Memory.ReadWord(0x7F3E));
    }

    // charhlp.pas:RecalcStats, lines 723-726: with no primary weapon
    // thac0Adj is thac0Base plus the Strength to-hit adjustment.
    private static void AssertRecalculatedThac0(Character character) =>
        Assert.Equal(
            character.Progression.BaseThac0 +
                CharacterCombatAdjustments.StrengthToHit(character),
            (int)character.Runtime.AdjustedThac0!);

    private static BaseItemCatalog Catalog() =>
        new(
        [
            new(
                new(ScrollType),
                new(
                    Slot: 0,
                    Hands: 0,
                    LargeDamageRolls: 0,
                    LargeDamageDice: 0,
                    LargeDamageModifier: 0,
                    RateOfFire: 0,
                    ArmorDescription: 0,
                    DefenseFlags: 0,
                    WeaponFlag: 0,
                    SmallDamageRolls: 0,
                    SmallDamageDice: 0,
                    SmallDamageModifier: 0,
                    Range: 0,
                    ClassMask: 0x08,
                    Properties: 0)),
        ]);

    private static Item StrengthScroll() =>
        new(
            new(1),
            "Strength scroll",
            new(ScrollType),
            new ScrollData(
                new(new(0), false),
                new(new(SpellKind.BlessCleric), false),
                new(new(SpellKind.DetectMagicCleric), true)));

    private static Character Character(int id) =>
        new(
            new CharacterIdentity(
                new(id),
                $"Hero {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private static EclSession Session() =>
        new(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));

    private sealed class SingleCreatureCatalog(
        Character character) : IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex) => character;
    }

    private sealed class IndexedCatalog : IEclCreatureCatalog
    {
        public Character Create(byte creatureId, int encounterIndex) =>
            Character(1000 + encounterIndex);
    }

    private sealed class MenuRecorder : IEclEventHandler
    {
        public EclEvent? Event { get; private set; }

        public EclEventResponse? Handle(EclEvent eclEvent, EclSession session)
        {
            Event = eclEvent;
            return null;
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) => minimumInclusive;
    }
}
