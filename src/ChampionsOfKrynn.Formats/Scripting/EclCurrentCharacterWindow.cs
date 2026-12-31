using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// Maps zone-1 words onto the party's current character, as
/// eclmenu.pas:SpecialReadZ1 (lines 485-570) and SpecialWriteZ1
/// (lines 578-642) do. Only the fields listed below are ported; every other
/// offset stays an ordinary zone-1 word.
/// </summary>
/// <remarks>
/// Every character field of both routines is ported, as is the name read
/// as a string at offset 0 (lines 897-898). Signed source fields are
/// sign-extended into the script word.
/// The current disk ($312) is <see cref="GameDisk"/>, which GbvmMemory
/// handles. The wall-set writes ($322..$326, lines 620-634) are not
/// character fields and are not handled here.
/// </remarks>
public sealed class EclCurrentCharacterWindow : IGbvmCharacterWindow
{
    private const ushort Name = 0x00;
    private const ushort FirstMemorized = 0x20;
    private const ushort LastMemorized = 0x59;
    private const ushort Race = 0x72;
    private const ushort Class = 0x73;
    private const ushort SaveVersusPetrification = 0x9B;
    private const ushort HighestLevel = 0xA0;
    private const ushort FirstThiefSkill = 0xA5;
    private const ushort LastThiefSkill = 0xAC;
    private const ushort Npc = 0xB8;
    private const ushort MageLevel = 0xC9;
    private const ushort FighterLevel = 0xCC;
    private const ushort RangerLevel = 0xD0;
    private const ushort Gender = 0xD6;
    private const ushort Alignment = 0xD8;
    private const ushort ExperienceAward = 0xF7;
    private const ushort ExperienceBonusPerHitPoint = 0xF9;
    private const ushort SideAndQuickFight = 0x10C;
    private const ushort Movement = 0x11B;
    private const ushort Loyalty = 0x2CF;
    private const ushort Intelligence = 0x15;
    private const ushort Constitution = 0x18;
    private const ushort Charisma = 0x19;
    private const ushort KnightOrder = 0x61;
    private const ushort MaximumHitPoints = 0x76;
    private const ushort KnightLevel = 0xCD;
    private const ushort FirstCoin = 0xBB;
    private const ushort LastCoin = 0xC3;
    private const ushort Status = 0x100;
    private const ushort CurrentHitPoints = 0x119;
    // Unimplemented: eclmenu.pas:SpecialWriteZ1, lines 622-640, writes to $322, $324 and $326 above $80 load wall
    // sets 1 to 3. No CoK script writes them.
    private const ushort PartyPosition = 0x2B1;
    private const ushort PartyPositionAlias = 0x2B4;

    // zone1^.partySize, GBVM $7F3E (C_Gbvm.PARTY_SIZE): the zone-1 word
    // that SpecialReadZ1 returns at line 566. The port keeps it in
    // Party.SizeWord, which AddCharToParty and RemoveCreature change.
    private const ushort PartySize = 0x33E;

    // eclmenu.pas:SpecialReadZ1, lines 506-510: $BB, $BD, $BF, $C1 and $C3
    // are coinsA[0..4], indexed as Money and CoinType are.
    private static readonly CoinType[] Coins =
    [
        CoinType.Silver,
        CoinType.Copper,
        CoinType.Bronze,
        CoinType.Platinum,
        CoinType.Steel,
    ];

    private readonly Party party;

    public EclCurrentCharacterWindow(Party party)
    {
        this.party = party ?? throw new ArgumentNullException(nameof(party));
    }

    /// <summary>
    /// GDVars.charNotFound: set when LOAD CHARACTER names a position past
    /// the party (eclvm.pas:EclLoadCharacter, lines 194-198), cleared when it
    /// finds one or WHO runs (eclvm.pas:EclWho, line 1639).
    /// </summary>
    public bool CharacterNotFound { get; set; }

    /// <summary>
    /// GDVars.charNameCleared: set by a 0 written at zone-1 offset 0
    /// (eclmenu.pas:SpecialWriteZ1, lines 584-585), cleared by EclInit
    /// (eclmenu.pas, line 272) and by LOAD CHARACTER's removal
    /// (eclvm.pas:EclLoadCharacter, line 205). Only that removal reads it
    /// (line 199).
    /// </summary>
    public bool CharacterNameCleared { get; set; }

    public bool TryRead(ushort offset, out ushort value)
    {
        // eclmenu.pas:SpecialReadZ1, line 566, needs no current character.
        if (offset == PartySize)
        {
            value = party.SizeWord;
            return true;
        }

        value = 0;
        if (party.Current is not { } character)
        {
            return false;
        }

        switch (offset)
        {
            case Intelligence:
                value = character.Abilities[Ability.Intelligence].Current;
                return true;
            case Constitution:
                value = character.Abilities[Ability.Constitution].Current;
                return true;
            case Charisma:
                value = character.Abilities[Ability.Charisma].Current;
                return true;
            // eclmenu.pas:SpecialReadZ1, lines 495 and 515: the outpost
            // script reads both to collect the knights' tithe.
            // eclmenu.pas:SpecialReadZ1, lines 496-560.
            case Race:
                value = SignExtend((sbyte)character.Identity.Race);
                return true;
            case Class:
                value = SignExtend((sbyte)character.Identity.CharacterClass);
                return true;
            case SaveVersusPetrification:
                // saves[1].
                value = character.SavingThrows.Get(1);
                return true;
            case HighestLevel:
                value = SignExtend(character.Progression.HighestLevel);
                return true;
            case >= FirstThiefSkill and <= LastThiefSkill:
                value = character.Runtime.GetThiefSkill(offset - FirstThiefSkill);
                return true;
            case Npc:
                value = character.Identity.Npc;
                return true;
            case MageLevel:
                // DECIDED (user decision 2026-12-23): line 511-513 add the earlier mage level once a
                // dual-classed character has passed it; no CoK code ever sets earlier levels, so it is not counted.
                value = SignExtend(character.Progression.ClassLevels[
                    (int)CharacterClass.Mage]);
                return true;
            case FighterLevel:
                value = SignExtend(character.Progression.ClassLevels[
                    (int)CharacterClass.Fighter]);
                return true;
            case RangerLevel:
                value = SignExtend(character.Progression.ClassLevels[
                    (int)CharacterClass.Ranger]);
                return true;
            case Gender:
                value = SignExtend(character.Identity.Gender);
                return true;
            case Alignment:
                value = SignExtend(character.Identity.Alignment);
                return true;
            case ExperienceAward:
                value = character.Progression.ExperienceAward;
                return true;
            case ExperienceBonusPerHitPoint:
                value = character.Progression.ExperienceBonusPerHitPoint;
                return true;
            case SideAndQuickFight:
                // Lines 540-546.
                value = character.Runtime.Hostile switch
                {
                    PlayerSide when character.Runtime.QuickFight != 0 => 0x80,
                    EnemySide => 0x81,
                    _ => 0,
                };
                return true;
            case Movement:
                value = CharacterMovement.Current(character);
                return true;
            case Loyalty:
                value = CharismaRules.Reaction(
                    character.Abilities[Ability.Charisma].Current);
                return true;
            case KnightOrder:
                value = character.Identity.KnightOrder;
                return true;
            case KnightLevel:
                value = SignExtend(character.Progression.ClassLevels[
                    (int)CharacterClass.Knight]);
                return true;
            case MaximumHitPoints:
                value = character.MaximumHitPoints;
                return true;
            case >= FirstCoin and <= LastCoin when IsCoin(offset):
                // Coins are stored as words (types.pas, coinsA).
                value = checked((ushort)character.Money[CoinAt(offset)]);
                return true;
            case Status:
                value = CharacterNotFound ? (ushort)0 : StatusCode(character.Status);
                return true;
            case CurrentHitPoints:
                value = character.CurrentHitPoints;
                return true;
            case PartyPosition:
            case PartyPositionAlias:
                value = PositionOf(character);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// eclmenu.pas, lines 897-898: a string read at the zone-1 base is the
    /// current character's name.
    /// </summary>
    public string? ReadName() => party.Current?.Identity.Name;

    public bool TryRename(string name)
    {
        // types.pas:278: the name is a String[15], so a longer one is cut.
        // PORT DEFECT: eclmenu.pas:798 also takes a blank name; the port's characters need one, so it is not applied.
        if (party.Current is not { } character || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        character.Identity.Rename(name.Length > 15 ? name[..15] : name);
        return true;
    }

    public void Write(ushort offset, ushort value)
    {
        // eclmenu.pas:WriteGbvm stores the word in zone1^.vars, which is
        // zone1^.partySize itself (types.pas, lines 519 and 549).
        if (offset == PartySize)
        {
            party.SizeWord = value;
            return;
        }

        // eclmenu.pas:SpecialWriteZ1, lines 584-585: only the flag is set;
        // the name bytes are the zone word already stored. The case does
        // not read curChar, so it needs no current character.
        if (offset == Name)
        {
            if (value == 0)
            {
                CharacterNameCleared = true;
            }

            return;
        }

        if (party.Current is not { } character)
        {
            return;
        }

        switch (offset)
        {
            // eclmenu.pas:SpecialWriteZ1, lines 586-618. The byte
            // fields keep the word's low byte ($R-, TPC.CFG).
            case >= FirstMemorized and <= LastMemorized:
                var spell = (byte)(value & 0x7F);
                character.Spells.SetMemorized(
                    offset - FirstMemorized,
                    spell == 0 ? null : SpellId.FromChampions(spell),
                    spell != 0 && (value & 0x80) != 0);
                return;
            case Npc:
                character.Identity.SetNpc(unchecked(
                    (byte)(value > 0xB2 ? value - 50 : value)));
                return;
            case ExperienceAward:
                character.Progression.ExperienceAward = value;
                return;
            case ExperienceBonusPerHitPoint:
                character.Progression.ExperienceBonusPerHitPoint =
                    unchecked((byte)value);
                return;
            case SideAndQuickFight:
                if (value is 0 or 0x80 or 0x81)
                {
                    character.Runtime.Hostile =
                        value == 0x81 ? EnemySide : PlayerSide;
                    character.Runtime.QuickFight =
                        value == 0 ? (byte)0 : (byte)1;
                }
                return;
            case >= FirstCoin and <= LastCoin when IsCoin(offset):
                character.Money = character.Money.With(CoinAt(offset), value);
                return;
            case Status:
                // eclmenu.pas:SpecialWriteZ1, lines 602-608: only 1 has an
                // effect, making the character okay and in play.
                if (value == 1)
                {
                    character.Status = CreatureStatus.Okay;
                    character.InPlay = true;
                }
                return;
            case CurrentHitPoints:
                // hpCur is a Byte and the build compiles with $R- (TPC.CFG),
                // so the stored word is truncated.
                character.CurrentHitPoints = unchecked((byte)value);
                return;
        }
    }

    /// <summary>
    /// eclmenu.pas:SpecialReadZ1, lines 521-535: the script status code,
    /// which does not follow the TCharRecord status numbering.
    /// </summary>
    public static ushort StatusCode(CreatureStatus status) => status switch
    {
        CreatureStatus.Okay => 1,
        CreatureStatus.Running => 6,
        CreatureStatus.Unconscious => 5,
        CreatureStatus.Dying => 4,
        CreatureStatus.Dead => 3,
        CreatureStatus.Stoned => 7,
        CreatureStatus.Gone => 2,
        _ => 0,
    };

    private const sbyte PlayerSide = 0;
    private const sbyte EnemySide = 1;

    private static ushort SignExtend(sbyte value) =>
        unchecked((ushort)value);

    private static bool IsCoin(ushort offset) =>
        (offset - FirstCoin) % 2 == 0;

    private static CoinType CoinAt(ushort offset) =>
        Coins[(offset - FirstCoin) / 2];

    // eclmenu.pas:FindCurCharIdx, lines 457-475: the count of members before
    // the character, or the party size when it is not a member.
    private ushort PositionOf(Character character)
    {
        var index = 0;
        foreach (var member in party.Members)
        {
            if (ReferenceEquals(member, character))
            {
                break;
            }

            index++;
        }

        return checked((ushort)index);
    }
}
