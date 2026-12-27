using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from daxio.pas (DKK) SanitizeString 80 and SanitizeFileName 86, gameio.pas ReadGameKey 18, InputPending 23,
// TranslateJoystick 82, TranslateMouse 102, and saveload.pas ScanSaveFiles 94, MergeIcon 229, SaveSize 855, AddCharToParty 648,
// AddCreatureToParty 632, LoadVault 969, WriteVaultFile 1020.
public sealed class SaveRulesTests
{
    private static DeathKnightsCharacter Person(string name = "Tarl", byte npc = 0, byte order = 255)
    {
        var c = ResistanceEffectTests.Creature(0, 5).Character;
        return c.With(_w => { _w.Identity = c.Identity.With(_w => { _w.Name = name; _w.Npc = npc; }); _w.Appearance = c.Appearance.With(_w => { _w.PartyOrder = order; }); });
    }

    [Theory]
    [InlineData("Tarl The Bold", "TARLTHEB")]
    [InlineData("a.b,c", "ABC")]
    [InlineData("Sir/Lancelot:x", "SIRLANCE")]
    public void FileNamesLoseInvalidCharsAndAreEightUpperCase(string name, string expected) =>
        Assert.Equal(expected, FileNames.SanitizeFileName(name));

    [Fact]
    public void SanitizeStringMissesAMatchShiftedIntoTheCurrentPlace()
    {
        // "aaa" minus "a": i=1 deletes (aa), i=2 looks at the second char of "aa": deletes (a), i=3 is past the end.
        Assert.Equal("a", FileNames.SanitizeString("aaa", "a"));
        // Two in a row of a longer match: the second "ab" shifts into place 1 after the first is deleted and survives.
        Assert.Equal("ab", FileNames.SanitizeString("abab", "ab"));
        Assert.Equal("ab", FileNames.SanitizeString("ab", "abc"));
    }

    [Fact]
    public void ControlKeysToggleSoundMusicAndTrace()
    {
        var log = new List<string>();
        var state = new GameKeyState
        {
            SoundMode = SoundMode.Tandy,
            SoundActive = true,
            SoundOff = () => log.Add("off"),
            SoundOn = () => log.Add("on"),
            StopMusic = () => log.Add("stop"),
            ExitGame = () => log.Add("exit"),
        };
        Assert.Equal((char)19, GameKeyRules.Apply((char)19, state));
        Assert.Equal(SoundMode.Off, state.SoundMode);
        GameKeyRules.Apply((char)19, state);
        Assert.Equal(SoundMode.Tandy, state.SoundMode);
        GameKeyRules.Apply((char)21, state);
        Assert.False(state.MusicOn);
        GameKeyRules.Apply((char)21, state);
        Assert.True(state.MusicOn);
        GameKeyRules.Apply((char)4, state);
        Assert.True(state.TraceActive);
        GameKeyRules.Apply((char)3, state);
        Assert.Equal(["off", "on", "stop", "exit"], log);
    }

    [Fact]
    public void SoundComesBackOnEveryCardNotOnlyTandyAndSpeaker()
    {
        // User decision 2026-12-23 over gameio.pas:129-135, which restore only a saved Tandy or speaker mode.
        var state = new GameKeyState { SoundMode = SoundMode.Other };
        GameKeyRules.Apply((char)19, state);
        Assert.Equal(SoundMode.Off, state.SoundMode);
        GameKeyRules.Apply((char)19, state);
        Assert.Equal(SoundMode.Other, state.SoundMode);
    }

    [Fact]
    public void SoundStaysOffWhenNothingWasSaved()
    {
        var state = new GameKeyState { SoundMode = SoundMode.Off, SavedSoundMode = SoundMode.Off };
        GameKeyRules.Apply((char)19, state);
        Assert.Equal(SoundMode.Off, state.SoundMode);
    }

    [Fact]
    public void JoystickAndMouseBecomeKeys()
    {
        Assert.Equal((true, (char?)'8'), GameKeyRules.TranslateJoystick(0, 0));
        Assert.Equal((true, (char?)'7'), GameKeyRules.TranslateJoystick(0, 7));
        Assert.Equal((true, (char?)GameKeyRules.Enter), GameKeyRules.TranslateJoystick(1, 9));
        Assert.Equal((true, (char?)GameKeyRules.Escape), GameKeyRules.TranslateJoystick(2, 9));
        Assert.Equal((false, (char?)null), GameKeyRules.TranslateJoystick(0, 9));
        Assert.Equal((true, (char?)'2'), GameKeyRules.TranslateJoystick(1, 4)); // the stick wins
        Assert.Equal((true, (char?)GameKeyRules.Enter), GameKeyRules.TranslateMouse(1));
        Assert.Equal((true, (char?)null), GameKeyRules.TranslateMouse(3));
        Assert.Equal((false, (char?)null), GameKeyRules.TranslateMouse(0));
    }

    [Fact]
    public void InputPendingFollowsTheDevice()
    {
        var mouse = new GameKeyState { MousePresent = true, JoystickActive = true };
        Assert.True(GameKeyRules.InputPending(mouse, false, 1, 0, 9));
        Assert.False(GameKeyRules.InputPending(mouse, false, 0, 1, 0)); // the joystick is ignored with a mouse
        var stick = new GameKeyState { JoystickActive = true };
        Assert.True(GameKeyRules.InputPending(stick, false, 0, 0, 3));
        Assert.True(GameKeyRules.InputPending(stick, false, 0, 2, 9));
        Assert.False(GameKeyRules.InputPending(stick, false, 0, 0, 9));
        Assert.True(GameKeyRules.InputPending(new GameKeyState(), true, 0, 0, 9));
    }

    [Fact]
    public void ScanKeepsFilesOfTheRightSizeNotInThePartyAndNotNpcs()
    {
        var files = new[]
        {
            new SavedCharacterFile("A.PC", 100, "Tarl", 0),
            new SavedCharacterFile("B.PC", 100, "Raistlin", 0),
            new SavedCharacterFile("C.PC", 99, "Wrong", 0),
            new SavedCharacterFile("D.PC", 100, "Npc", 0x90),
            new SavedCharacterFile("E.PC", 100, "Flint", 0),
        };
        var rows = SaveRules.ScanSaveFiles(files, 100, [Person("Tarl")]);
        Assert.Equal(["B.PC", "E.PC"], rows.Select(r => r.FileName));
        Assert.Equal("Raistlin       ", rows[0].Name);
    }

    [Fact]
    public void AddCharToPartyTakesTheFirstFreeOrderSlot()
    {
        var party = new List<DeathKnightsCharacter> { Person("A", order: 0), Person("B", order: 2) };
        var size = SaveRules.AddCharToParty(party, Person("C"), 2, null);
        Assert.Equal(3, size);
        Assert.Equal(1, party[^1].Appearance.PartyOrder);
    }

    [Fact]
    public void AddCharToPartyLeavesEightWhenAllSlotsAreTaken()
    {
        var party = Enumerable.Range(0, 8).Select(i => Person("P" + i, order: (byte)i)).ToList();
        SaveRules.AddCharToParty(party, Person("Z"), 8, null);
        Assert.Equal(8, party[^1].Appearance.PartyOrder);
    }

    [Fact]
    public void ACreatureJoinsWithItsIdUnlessThePartyHasEight()
    {
        var party = new List<DeathKnightsCharacter>();
        var (size, slot) = SaveRules.AddCreatureToParty(party, 42, 3, _ => Person("Ogre"), null);
        Assert.Equal(4, size);
        Assert.Equal(0, slot);
        Assert.Equal(42, party[0].Identity.CreatureId);
        var (full, none) = SaveRules.AddCreatureToParty(party, 42, 8, _ => Person("Ogre"), null);
        Assert.Equal(8, full);
        Assert.Null(none);
        Assert.Single(party);
    }

    [Fact]
    public void SaveSizeCountsCharactersSpellsItemsAndEffects()
    {
        var plain = Person();
        Assert.Equal(216, SaveRules.SaveSize([plain.With(_w => { _w.Spells = null; _w.Items = []; _w.Effects = []; })]));
        var full = plain.With(_w => {
            _w.Spells = new SpellBlock([], new byte[114], []);
            _w.Items = [new Item("", 1, [0, 0, 0], 0, 0, false, 0, false, 0, 0, 0, 0, 0, 0, null)];
            _w.Effects = [new Effect(1, 1, 0, 0), new Effect(2, 1, 0, 0)];
         });
        Assert.Equal(216 + 220 + 63 + 18, SaveRules.SaveSize([full]));
        Assert.Equal(12 + 63 * 2, SaveRules.VaultFileSize(2));
    }

    [Fact]
    public void VaultWithNoFileHoldsTheFundsTimesAHundredInSteel()
    {
        var pool = new MoneyPool();
        pool.Coins[1] = 9;
        Assert.True(SaveRules.VaultFromFunds(7, pool));
        Assert.Equal([700, 0, 0], pool.Coins);
        Assert.False(SaveRules.VaultFromFunds(0, pool));
        Assert.Equal([0, 0, 0], pool.Coins);
    }

    [Fact]
    public void MergeIconOrsPixelsAndAndsTransparency()
    {
        byte[] sd = [0b0011, 0], st = [0b1100, 0xFF], dd = [0b0100, 1], dt = [0b0110, 0x0F];
        SaveRules.MergeIcon(sd, st, dd, dt, 2);
        Assert.Equal<byte>([0b0111, 1], dd);
        Assert.Equal<byte>([0b0100, 0x0F], dt);
    }
}
