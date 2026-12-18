using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// Maps zone-1 words onto the party's current character, as
/// eclmenu.pas:SpecialReadZ1 (lines 485-570) and SpecialWriteZ1
/// (lines 578-642) do. Only the fields listed below are ported; every other
/// offset stays an ordinary zone-1 word.
/// </summary>
/// <remarks>
/// Ported reads: Intelligence, Constitution and Charisma ($15, $18, $19),
/// maximum hit points ($76), the five coin words ($BB..$C3), status ($100),
/// current hit points ($119), the party position ($2B1, $2B4) and the
/// party-size word ($33E).
/// Ported writes: the name clear (a 0 at offset 0), the five coin words,
/// status 1 ($100), current hit points ($119) and the party-size word
/// ($33E).
/// </remarks>
public sealed class EclCurrentCharacterWindow : IGbvmCharacterWindow
{
    private const ushort Name = 0x00;
    private const ushort Intelligence = 0x15;
    private const ushort Constitution = 0x18;
    private const ushort Charisma = 0x19;
    private const ushort MaximumHitPoints = 0x76;
    private const ushort FirstCoin = 0xBB;
    private const ushort LastCoin = 0xC3;
    private const ushort Status = 0x100;
    private const ushort CurrentHitPoints = 0x119;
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
