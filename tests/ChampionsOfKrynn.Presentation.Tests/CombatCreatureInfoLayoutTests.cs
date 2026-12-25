using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// charhlp.pas:606-641 CombatPrintCreatureInfo with PrintHitPoints
/// (585-604) and PrintArmorClass (573-583).
/// </summary>
public sealed class CombatCreatureInfoLayoutTests
{
    // Lines 615-628: name on row 1, "Hitpoints" row 3 with the value at
    // column 33, "AC" row 5 with the value at column 26, the weapon in the
    // window from row 7. curRow is left on row 7, so nothing else prints
    // for a creature in play and neither helpless nor casting.
    [Fact]
    public void InPlayEnemyWithAWeapon()
    {
        var lines = CombatCreatureInfoLayout.Build(
            Snapshot(CombatSide.Enemy, hitPoints: 6, maximum: 9, armorClass: 54),
            "Draconian",
            "Long Sword");

        Assert.Equal(
            [
                new CombatPanelLine(23, 1, CombatMessagePanel.Yellow, "Draconian"),
                new CombatPanelLine(23, 3, 10, "Hitpoints"),
                new CombatPanelLine(33, 3, 14, "6"),
                new CombatPanelLine(23, 5, 10, "AC"),
                new CombatPanelLine(26, 5, 10, "6"),
                new CombatPanelLine(23, 7, 10, "Long Sword"),
            ],
            lines);
    }

    // Lines 629-637: with no weapon curRow stays 5 and the status prints on
    // row 7; a one-line weapon moves it to row 9, a two-line weapon to 10.
    [Theory]
    [InlineData(null, 7)]
    [InlineData("Long Sword", 9)]
    [InlineData("Composite Long Bow +2", 10)]
    public void StatusFollowsTheWeaponWindow(string? weapon, int statusRow)
    {
        var lines = CombatCreatureInfoLayout.Build(
            Snapshot(CombatSide.Player, helpless: true),
            "Caramon",
            weapon);

        var status = lines[^1];
        Assert.Equal(new CombatPanelLine(23, statusRow, 15, "(Helpless)"), status);
    }

    // Lines 630-637: out of play shows the status name (in red, the name);
    // in play "(Helpless)" wins over "(Casting)".
    [Theory]
    [InlineData(true, false, false, null)]
    [InlineData(true, true, false, "(Helpless)")]
    [InlineData(true, false, true, "(Casting)")]
    [InlineData(true, true, true, "(Helpless)")]
    [InlineData(false, true, true, "Dying")]
    public void StatusLineOrder(bool inPlay, bool helpless, bool casting, string? expected)
    {
        var info = Snapshot(
            CombatSide.Player,
            inPlay: inPlay,
            status: inPlay ? CreatureStatus.Okay : CreatureStatus.Dying,
            helpless: helpless,
            casting: casting);

        Assert.Equal(expected, CombatCreatureInfoLayout.StatusText(info));
        Assert.Equal(
            inPlay ? CombatMessagePanel.LightCyan : CombatMessagePanel.LightRed,
            CombatCreatureInfoLayout.Build(info, "Goldmoon", null)[0].Color);
    }

    [Fact]
    public void SilencedShowsOnItsOwnLineBelowTheStatus()
    {
        // User override (2026-12-21).
        var info = Snapshot(CombatSide.Player, casting: true) with { Silenced = true };

        var lines = CombatCreatureInfoLayout.Build(info, "Goldmoon", null);

        var casting = Assert.Single(lines, line => line.Text == "(Casting)");
        var silenced = Assert.Single(lines, line => line.Text == "(Silenced)");
        Assert.Equal(casting.Row + 1, silenced.Row);
    }

    // gdconsts.pas:400-401 for 0-8; SOURCE DEFECT for 9 and 10 (read past
    // the table, inferred from the declaration order).
    [Theory]
    [InlineData(CreatureStatus.Okay, "Okay")]
    [InlineData(CreatureStatus.Animated, "Animated")]
    [InlineData((CreatureStatus)2, "tempgone")]
    [InlineData(CreatureStatus.Running, "Running")]
    [InlineData(CreatureStatus.Unconscious, "Unconscious")]
    [InlineData(CreatureStatus.Dying, "Dying")]
    [InlineData(CreatureStatus.Dead, "Dead")]
    [InlineData(CreatureStatus.Stoned, "Stoned")]
    [InlineData(CreatureStatus.Gone, "Gone")]
    [InlineData(CreatureStatus.Removed, "Battle Axe")]
    [InlineData(CreatureStatus.Exploded, "")]
    public void EveryStatusName(CreatureStatus status, string name)
    {
        Assert.Equal(name, CombatCreatureInfoLayout.StatusName(status));
    }

    // PrintHitPoints: Yellow (14) below the maximum, LightGreen (10) at or
    // above it; the value is Uint8Str(hpCur). Whole Byte domain.
    [Fact]
    public void HitPointColourAndTextOverEveryByte()
    {
        for (var hitPoints = 0; hitPoints <= 255; hitPoints++)
        {
            Assert.Equal(hitPoints.ToString(), CombatCreatureInfoLayout.HitPointText((byte)hitPoints));
            for (var maximum = 0; maximum <= 255; maximum++)
            {
                Assert.Equal(
                    hitPoints < maximum ? (byte)14 : (byte)10,
                    CombatCreatureInfoLayout.HitPointColor((byte)hitPoints, (byte)maximum));
            }
        }
    }

    // PrintArmorClass: |acCur[0] - 60|, "-" above 60 (stored 50 is AC 10,
    // 60 is AC 0, 62 is AC -2). Whole Byte domain.
    [Fact]
    public void ArmorClassTextOverEveryByte()
    {
        for (var stored = 0; stored <= 255; stored++)
        {
            var expected = (stored > 60 ? "-" : "") + Math.Abs(stored - 60);
            Assert.Equal(expected, CombatCreatureInfoLayout.ArmorClassText(stored));
        }
        Assert.Equal("10", CombatCreatureInfoLayout.ArmorClassText(50));
        Assert.Equal("-2", CombatCreatureInfoLayout.ArmorClassText(62));
    }

    private static CombatCreatureInfoSnapshot Snapshot(
        CombatSide side,
        byte hitPoints = 10,
        byte maximum = 10,
        int armorClass = 50,
        bool inPlay = true,
        CreatureStatus status = CreatureStatus.Okay,
        bool helpless = false,
        bool casting = false) =>
        new(new CharacterId(7), side, hitPoints, maximum, armorClass, inPlay, status, helpless, casting);
}
