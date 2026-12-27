using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Presentation.Camp;
using ChampionsOfKrynn.Presentation.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Presentation;
using System.Buffers.Binary;

namespace ChampionsOfKrynn.Presentation.Tests;

// The camp's Cast (CoK camp.pas:281-309, magic.pas:907-985, viewchar.pas:760-817) on the shared screen, with the CoK camp session as its
// host.
public sealed class ChampionsCastScreenTests
{
    private const char Enter = '\r';
    private const char Escape = (char)27;

    // magic.pas:655-660: each level under its heading, the spells two spaces in with their (n) repeat counts.
    [Fact]
    public void TheListHasLevelHeadingsAndRepeatCounts()
    {
        var (caster, _, camp) = Party();
        caster.Spells.SetMemorized(1, new(SpellKind.CureLightWounds));
        var session = new CampScreenSession(camp, new FixedRandom(), mapCommand: CampMapCommand.Cast);

        var rows = session.CastScreenHost.List()!;

        Assert.Equal([SpellMenuRow.Header(1).LevelName, "  Cure Light Wounds (2)"], rows.Select(row => row.Name));
        Assert.Equal([true, false], rows.Select(row => row.Heading));
    }

    // magic.pas:941-945 prints the "casts" line before NoncombatCastTargetMenu picks; the target starts on the caster.
    [Fact]
    public void TheCastsLineShowsBeforeTheTargetIsChosen()
    {
        var (caster, target, camp) = Party();
        var cast = Start(Camping(camp));

        cast.Press(Enter);
        Assert.Null(cast.Session.CastTargetHighlight);
        cast.Wait();
        Assert.Same(caster, cast.Session.CastTargetHighlight);
        cast.Down();
        Assert.Same(target, cast.Session.CastTargetHighlight);
        Assert.Same(caster, cast.Session.Session.Party.Current);
        cast.Press(Enter);
        Assert.True(target.CurrentHitPoints > 1);
        cast.WaitAll();

        // camp.pas:294-305: with nothing left the loop ends.
        Assert.Equal(CampShown.Magic, cast.Session.MenuShown);
        AssertSpent(caster, SpellKind.CureLightWounds);
    }

    [Fact]
    public void TheCureOnTheChosenTargetSaysWhoWasHealed()
    {
        var (_, _, camp) = Party();
        var session = Camping(camp);

        var outcome = session.CastScreenHost.List() is { } ? session.CastScreenHost.Pick(0).Cast([1], null) : null;

        var (who, text) = Assert.Single(outcome!.Messages);
        Assert.Equal("Target", who.Name);
        Assert.Equal("is partially healed", text);
    }

    // charhlp.pas:SelectChar: Escape casts nothing and NoncombatCastMenu shows its list again (camp.pas:294-305).
    [Fact]
    public void EscapeAtTheTargetReturnsToTheList()
    {
        var (caster, target, camp) = Party();
        var cast = Start(Camping(camp));
        cast.Press(Enter);
        cast.Wait();

        cast.Press(Escape, true);

        Assert.True(cast.Screen.IsOpen);
        Assert.True(cast.Screen.ListShown);
        Assert.Equal(1, target.CurrentHitPoints);
        Assert.Equal(new SpellId(SpellKind.CureLightWounds), caster.Spells.Memorized[0]?.Spell);
    }

    [Theory]
    [InlineData('E', false)]
    [InlineData(Escape, true)]
    public void LeavingTheListCastsNothing(char key, bool extended)
    {
        var (caster, _, camp) = Party();
        var cast = Start(Camping(camp));

        cast.Press(key, extended);

        Assert.False(cast.Screen.IsOpen);
        Assert.Equal(CampShown.Magic, cast.Session.MenuShown);
        Assert.Equal(new SpellId(SpellKind.CureLightWounds), caster.Spells.Memorized[0]?.Spell);
    }

    // camp.pas:287-305: menuIndex is kept between the passes, so the list opens on the spell just cast.
    [Fact]
    public void TheHighlightStaysOnTheSpellJustCast()
    {
        var (caster, _, camp) = Party();
        caster.Spells.SetMemorized(1, new(SpellKind.CureLightWounds));
        caster.Spells.SetMemorized(2, LevelTwo(caster));
        var cast = Start(Camping(camp));
        // SOURCE DEFECT (menucore.pas:668-669): the list opens on its last spell, the level-2 one.
        cast.Up();
        cast.Press(Enter);
        cast.Wait();
        cast.Press(Enter);
        cast.WaitAll();
        Assert.True(cast.Screen.ListShown);

        cast.Press(Enter);
        cast.Wait();
        cast.Press(Enter);
        cast.WaitAll();

        AssertSpent(caster, SpellKind.CureLightWounds);
    }

    [Fact]
    public void AnUntargetedSpellIsCastFromTheList()
    {
        var (caster, _, camp) = Party();
        caster.Spells.SetMemorized(0, new(SpellKind.BlessCleric));
        var cast = Start(Camping(camp));

        cast.Press(Enter);
        cast.WaitAll();

        Assert.Equal(CampShown.Magic, cast.Session.MenuShown);
        AssertSpent(caster, SpellKind.BlessCleric);
    }

    [Theory]
    [InlineData("H", EffectKind.FireShieldHot)]
    [InlineData("C", EffectKind.FireShieldCold)]
    [InlineData("\u001bNC", EffectKind.FireShieldCold)]
    [InlineData("\u001bY", null)]
    public void FireShieldAsksForTheFlame(string keys, EffectKind? shield)
    {
        var mage = Mage(SpellKind.FireShield);
        var cast = Start(Camping(new CampSession(new Party([mage]))));
        cast.Press(Enter);
        cast.Wait();

        foreach (var key in keys)
        {
            cast.Press(key, key == Escape);
        }

        // CoK magic.pas:2182-2203: abandoned, the spell is used up with no effect.
        Assert.Equal(shield == EffectKind.FireShieldHot, mage.HasEffect(new EffectId(EffectKind.FireShieldHot)));
        Assert.Equal(shield == EffectKind.FireShieldCold, mage.HasEffect(new EffectId(EffectKind.FireShieldCold)));
        AssertSpent(mage, SpellKind.FireShield);
    }

    // magic.pas:922-930: "Lose it? "; DECIDED (user, 2026-12-24): No is the default.
    [Theory]
    [InlineData(Enter, false)]
    [InlineData('N', false)]
    [InlineData('Y', true)]
    public void ACombatOnlySpellAsksToBeLost(char answer, bool lost)
    {
        var mage = Mage(SpellKind.BurningHands);
        var cast = Start(Camping(new CampSession(new Party([mage]))));
        cast.Press(Enter);

        cast.Press(answer);

        Assert.Equal(!lost, mage.Spells.Memorized.Any(slot => slot is { Pending: false }));
    }

    // magic.pas:933-941: under effect 74 half the casts miscast, before a target is picked, and the spell is kept.
    [Fact]
    public void AMiscastPicksNoTargetAndKeepsTheSpell()
    {
        var (caster, target, camp) = Party();
        caster.AddEffect(new(KnownEffectIds.RandomDispelMagic, 1, 0, 0));
        var cast = Start(Camping(camp));

        cast.Press(Enter);
        cast.Wait();

        Assert.Null(cast.Session.CastTargetHighlight);
        Assert.True(cast.Screen.ListShown);
        Assert.Equal(1, target.CurrentHitPoints);
        Assert.Equal(new SpellId(SpellKind.CureLightWounds), caster.Spells.Memorized[0]?.Spell);
    }

    // explore.pas:346-349 runs NoncombatCastMenu over the map, without entering camp.
    [Fact]
    public void TheMapCastRunsWithoutEnteringCampAndEndsWithARedraw()
    {
        var (_, _, camp) = Party();
        var cast = Start(new CampScreenSession(camp, new FixedRandom(), mapCommand: CampMapCommand.Cast));
        Assert.False(camp.IsActive);
        Assert.False(cast.Session.MapCommandEnded);

        cast.Press('E');

        Assert.True(cast.Session.MapCommandEnded);
        Assert.True(cast.Session.MapCommandRedraw);
    }

    // camp.pas:263-278 and 304: a refusal, or nothing memorized, is said and the map comes back with no redraw.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheMapCastWithNothingToCastSaysSoAndEnds(bool antiMagic)
    {
        var (caster, _, camp) = Party();
        if (antiMagic)
        {
            var world = camp.GetOrCreateKrynnWorld();
            BinaryPrimitives.WriteUInt16LittleEndian(world.Zone0Storage.Span.Slice(0x1CA, sizeof(ushort)), 1);
            camp.RestoreWorldState(world);
        }
        else
        {
            caster.Spells.ExpendMemorized(new(SpellKind.CureLightWounds));
        }
        var session = new CampScreenSession(camp, new FixedRandom(), mapCommand: CampMapCommand.Cast);
        Assert.Equal(antiMagic ? "cannot cast spells in this area" : null, session.CastScreenHost.Refusal());
        var cast = Start(session);
        Assert.False(session.MapCommandEnded);

        cast.Wait();

        Assert.True(session.MapCommandEnded);
        Assert.False(session.MapCommandRedraw);
    }

    // viewchar.pas:771-775: a scroll's spells, and an abandoned cast returns to the item menu with no message.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavingAScrollReturnsToTheItemMenu(bool atTarget)
    {
        var (session, cleric, target, view) = ScrollUse();
        var cast = Start(session);
        if (atTarget)
        {
            cast.Press(Enter);
        }

        cast.Press(Escape, true);

        Assert.Equal(CampScreenMode.View, session.Mode);
        Assert.Same(view, session.CharacterView);
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        Assert.Equal(string.Empty, view.Status);
        Assert.Equal(1, target.CurrentHitPoints);
        Assert.Single(cleric.Inventory);
    }

    [Fact]
    public void AScrollCureHealsTheTargetAndUsesTheScroll()
    {
        var (session, cleric, target, _) = ScrollUse();
        var cast = Start(session);

        cast.Press(Enter);
        cast.Down();
        cast.Press(Enter);
        cast.WaitAll();

        Assert.True(target.CurrentHitPoints > 1);
        Assert.Empty(cleric.Inventory);
        Assert.Equal(CampScreenMode.View, session.Mode);
    }

    // viewchar.pas:796-804: a reader with no class for it gets "oops!" before any target pick, and keeps the scroll.
    [Fact]
    public void AScrollTheReaderCannotReadSaysOops()
    {
        var fighter = Character("Fighter", CharacterClass.Fighter);
        var scroll = Scroll(40, SpellKind.CureLightWounds);
        fighter.AddItem(scroll);
        var session = Using(fighter, CreateItemCatalog(40));
        var cast = Start(session);

        cast.Press(Enter);
        Assert.Null(session.CastTargetHighlight);
        cast.Wait();

        Assert.Equal(CampScreenMode.View, session.Mode);
        Assert.Contains(scroll, fighter.Inventory);
    }

    // viewchar.pas:782-791 and 814-820: "uses an item", then the cast over the item sheet, spending a charge.
    [Fact]
    public void AnEffectItemCastsAndSpendsACharge()
    {
        var fighter = Character("Fighter", CharacterClass.Fighter);
        var wand = Wand(1);
        fighter.AddItem(wand);
        var session = Using(fighter, CreateItemCatalog(40, 50));
        Assert.Equal("uses an item", Assert.Single(session.CastMessages).Detail);

        session.AdvanceCastMessage();
        Assert.Equal(CampCastKind.Item, session.CastKind);
        Assert.NotNull(session.ItemUseSheet);
        var cast = Start(session);
        cast.WaitAll();

        Assert.Equal(CampScreenMode.View, session.Mode);
        Assert.Equal(2, Assert.IsType<StandardItemData>(wand.Variant).Charges);
    }

    // magic.pas:926-928: Yes to "Use it?" spends the charge with no effect (SOURCE DEFECT).
    [Theory]
    [InlineData('Y', 2)]
    [InlineData(Enter, 3)]
    public void ACombatOnlyItemAsksToBeUsed(char answer, int charges)
    {
        var fighter = Character("Fighter", CharacterClass.Fighter);
        var wand = Wand(2);
        fighter.AddItem(wand);
        var session = Using(fighter, CreateItemCatalog(50));
        session.AdvanceCastMessage();
        var cast = Start(session);

        cast.Press(answer);

        Assert.Equal(CampScreenMode.View, session.Mode);
        Assert.Equal(charges, Assert.IsType<StandardItemData>(wand.Variant).Charges);
    }

    [Fact]
    public void AnItemTheCatalogCannotCastSaysWhyOnTheItemMenu()
    {
        var fighter = Character("Fighter", CharacterClass.Fighter);
        var wand = Wand(11);
        fighter.AddItem(wand);
        var session = Using(fighter, null);
        session.AdvanceCastMessage();

        var cast = Start(session);
        cast.WaitAll();

        Assert.Equal(CampScreenMode.View, session.Mode);
        Assert.Contains("item catalog", session.CharacterView!.Status);
        Assert.Contains(wand, fighter.Inventory);
    }

    /// <summary>The Cast screen over a session that is casting: the camp's own, or one opened as the desktop host opens it.</summary>
    internal static Casting Start(CampScreenSession session)
    {
        var canvas = new IndexedCanvas(320, 200);
        if (session.Mode == CampScreenMode.Menus)
        {
            Assert.Equal(CampShown.Cast, session.MenuShown);
            return new(session, session.MenuCastScreen!, canvas, InCamp: true);
        }
        Assert.Equal(CampScreenMode.Cast, session.Mode);
        var text = new CanvasText([.. Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * CanvasText.CellSize)]);
        var screen = new CastScreen(text, new PartyRosterPanel(text), session.CastScreenHost);
        switch (session.CastKind)
        {
            case CampCastKind.Scroll:
                screen.OpenScroll(canvas);
                break;
            case CampCastKind.Item:
                screen.OpenSpell(canvas, session.ItemSpell, true);
                break;
            default:
                screen.Open(canvas);
                break;
        }
        var casting = new Casting(session, screen, canvas, InCamp: false);
        casting.Settle();
        return casting;
    }

    internal sealed record Casting(CampScreenSession Session, CastScreen Screen, IndexedCanvas Canvas, bool InCamp)
    {
        public void Press(char key, bool extended = false)
        {
            if (InCamp)
            {
                Session.PressKey(key, extended);
                return;
            }
            Screen.PressKey(Canvas, key, extended);
            Settle();
        }

        public void Up() => Press((char)72, true);

        public void Down() => Press((char)80, true);

        // One message's pause.
        public void Wait()
        {
            if (InCamp)
            {
                Session.Advance(60_000);
                return;
            }
            Screen.Advance(Canvas, 60_000);
            Settle();
        }

        public void WaitAll()
        {
            for (var message = 0; message < 10; message++)
            {
                Wait();
            }
        }

        public void Settle()
        {
            if (Screen.WantsInterface)
            {
                Screen.InterfaceRedrawn(Canvas);
            }
            if (!Screen.IsOpen)
            {
                Session.LeaveCast(Screen.NeedsRedraw);
            }
        }
    }

    // The camp, Magic, Cast.
    private static CampScreenSession Camping(CampSession camp)
    {
        var session = new CampScreenSession(camp, new FixedRandom());
        session.Attach();
        session.Keys("MC");
        return session;
    }

    private static (Character Caster, Character Target, CampSession Camp) Party()
    {
        var caster = Character("Cleric", CharacterClass.Cleric);
        caster.Progression.SetClassLevel(0, 1);
        caster.Abilities[Ability.Wisdom] = new(10, 10);
        caster.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var target = Character("Target", CharacterClass.Fighter, 2);
        target.MaximumHitPoints = 10;
        target.CurrentHitPoints = 1;
        return (caster, target, new CampSession(new Party([caster, target])));
    }

    private static Character Mage(SpellKind spell)
    {
        var mage = Character("Mage", CharacterClass.Mage);
        mage.Progression.SetClassLevel(5, 1);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Spells.SetMemorized(0, new(spell));
        return mage;
    }

    private static SpellId LevelTwo(Character caster) =>
        KnownSpellDefinitions.All
            .First(definition => definition.Level == 2 && MagicSpellRules.ClassCanCastSpell(caster, definition.Id, false))
            .Id;

    private static void AssertSpent(Character caster, SpellKind spell) =>
        Assert.DoesNotContain(caster.Spells.Memorized, slot => slot is { Pending: false } && slot.Spell == new SpellId(spell));

    private static Character Character(string name, CharacterClass characterClass, int id = 1) =>
        new(new(new(id), name, Race.Human, characterClass, 0, 0), new(), new());

    private static Item Scroll(byte type, SpellKind spell) =>
        new(new(1), "Scroll", new(type), new ScrollData(new(new(spell), false), new(new(0), false), new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
            Equipped = true,
        };

    private static Item Wand(byte effect) =>
        new(new(1), "Wand", new(50), new StandardItemData(3, effect, 0)) { Equipped = true };

    // The camp, View, Items, Use on the first character's first item.
    private static CampScreenSession Using(Character user, BaseItemCatalog? items, params Character[] others)
    {
        var session = new CampScreenSession(new CampSession(new Party([user, .. others])), new FixedRandom(), baseItems: items);
        session.Attach();
        session.Keys("V");
        session.Type('I');
        session.Type('U');
        return session;
    }

    private static (CampScreenSession Session, Character Cleric, Character Target, CharacterViewSession View) ScrollUse()
    {
        var cleric = Character("Cleric", CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.AddItem(Scroll(39, SpellKind.CureLightWounds));
        var target = Character("Target", CharacterClass.Fighter, 2);
        target.MaximumHitPoints = 10;
        target.CurrentHitPoints = 1;
        var session = new CampScreenSession(new CampSession(new Party([cleric, target])), new FixedRandom());
        session.Attach();
        session.Keys("V");
        var view = session.CharacterView!;
        session.Type('I');
        session.Type('U');
        return (session, cleric, target, view);
    }

    private static BaseItemCatalog CreateItemCatalog(params byte[] types) =>
        new(types.Select(type => KeyValuePair.Create(
            new ItemTypeId(type),
            new BaseItemDefinition(
                Slot: 12, Hands: 0, LargeDamageRolls: 0, LargeDamageDice: 0, LargeDamageModifier: 0, RateOfFire: 0, ArmorDescription: 0,
                DefenseFlags: 0, WeaponFlag: 0, SmallDamageRolls: 0, SmallDamageDice: 0, SmallDamageModifier: 0, Range: 0, ClassMask: 0,
                Properties: 0))));

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
