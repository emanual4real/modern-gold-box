using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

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
                new(new(1), false),
                new(new(5), true)));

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

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) => minimumInclusive;
    }
}
