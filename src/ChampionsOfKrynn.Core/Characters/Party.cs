using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Characters;

/// <remarks>
/// The party is the aura scope of its members outside combat
/// (fxengine.pas:322-338): with <c>interfaceState</c> not IN_COMBAT any
/// member carrying effect 21, 45, 46 or 49 reaches every creature, the
/// first such member in party order supplying the node.
/// </remarks>
public sealed class Party : IEffectAuraScope
{
    public const int MaximumMembers = 8;

    private readonly List<Character> members = [];

    public Party(IEnumerable<Character>? members = null)
    {
        if (members is not null)
        {
            foreach (var member in members)
            {
                Add(member);
            }
        }
    }

    public IReadOnlyList<Character> Members => members;

    /// <summary>
    /// zone1^.partySize (types.pas, line 549), the Word scripts read at
    /// GBVM $7F3E (C_Gbvm.PARTY_SIZE). It is a counter, not the member
    /// count: AddCharToParty raises it (saveload.pas, line 620),
    /// RemoveCreature lowers it unless told not to (chargen.pas, lines 1256
    /// and 1264), and scripts and combat may overwrite it. Pascal Word
    /// arithmetic wraps, as here.
    /// </summary>
    public ushort SizeWord { get; set; }

    public Character? Current { get; private set; }

    public void Add(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (members.Count >= MaximumMembers)
        {
            throw new InvalidOperationException(
                $"The party cannot contain more than {MaximumMembers} members.");
        }

        if (members.Any(member => member.Identity.Id == character.Identity.Id))
        {
            throw new InvalidOperationException($"Character {character.Identity.Id.Value} is already in the party.");
        }

        members.Add(character);
        character.AuraScope = this;
        Current ??= character;
        // saveload.pas:AddCharToParty, line 620. A party built from a list
        // (LoadGame, saveload.pas, lines 676-683) starts the counter at 0
        // and so ends at the member count.
        // PORT DEFECT: AddCharToParty makes the added character current
        // (line 606); Add keeps the current character, and the callers
        // that need the source's choice select it (ADD NPC, the add-
        // character menu; LoadGame selects the head, line 699).
        // PORT DEFECT: the order slot (lines 607-619) is not kept: the
        // port has no order-numbered icon slots, and combat builds each
        // icon from the character's appearance.
        SizeWord = unchecked((ushort)(SizeWord + 1));
    }

    /// <inheritdoc/>
    public ActiveEffect? FindAuraCarrierNode(
        Character creature,
        EffectId effectId)
    {
        ArgumentNullException.ThrowIfNull(creature);
        foreach (var member in members)
        {
            var node = member.Effects.FirstOrDefault(
                effect => effect.Id == effectId);
            if (node is not null)
            {
                return node;
            }
        }

        return null;
    }

    private void Detach(Character character)
    {
        if (ReferenceEquals(character.AuraScope, this))
        {
            character.AuraScope = null;
        }
    }

    public PartyAdditionFailure TryAddSourceCompatible(
        Character character)
    {
        var failure = PartyAdditionPolicy.Check(this, character);
        if (failure == PartyAdditionFailure.None)
        {
            Add(character);
        }

        return failure;
    }

    public void Select(CharacterId id)
    {
        Current = members.SingleOrDefault(member => member.Identity.Id == id)
            ?? throw new InvalidOperationException($"Character {id.Value} is not in the party.");
    }

    /// <summary>
    /// Makes <paramref name="character"/> current when it is a member.
    /// </summary>
    public bool TrySelect(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!members.Contains(character))
        {
            return false;
        }

        Current = character;
        return true;
    }

    public bool TrySelectIndex(int index)
    {
        if ((uint)index >= (uint)members.Count)
        {
            return false;
        }

        Current = members[index];
        return true;
    }

    public bool SelectPrevious()
    {
        if (members.Count == 0)
        {
            return false;
        }

        var index = GetCurrentIndex();
        Current = members[index == 0 ? members.Count - 1 : index - 1];
        return true;
    }

    public bool SelectNext()
    {
        if (members.Count == 0)
        {
            return false;
        }

        var index = GetCurrentIndex();
        Current = members[index == members.Count - 1 ? 0 : index + 1];
        return true;
    }

    public bool RemoveAt(int index)
    {
        if ((uint)index >= (uint)members.Count)
        {
            return false;
        }

        if (members.Count == 1)
        {
            return false;
        }

        Detach(members[index]);
        members.RemoveAt(index);
        Current ??= members[Math.Min(index, members.Count - 1)];
        DecrementSize();
        return true;
    }

    public bool MoveCurrentUp()
    {
        var index = GetCurrentIndex();
        var destination = index == 0 ? members.Count - 1 : index - 1;
        return TryMove(index, destination);
    }

    public bool MoveCurrentDown()
    {
        var index = GetCurrentIndex();
        var destination = index == members.Count - 1 ? 0 : index + 1;
        return TryMove(index, destination);
    }

    public bool RemoveCurrent()
    {
        var index = GetCurrentIndex();
        if (members.Count == 1)
        {
            return false;
        }

        Detach(members[index]);
        members.RemoveAt(index);
        Current = members[Math.Min(index, members.Count - 1)];
        // camp.pas:CampDropMenu, line 848: RemoveCreature(False, True).
        DecrementSize();
        return true;
    }

    /// <summary>
    /// chargen.pas:RemoveCreature, lines 1242-1267: the current member
    /// leaves, the one before it (the new head when the first left)
    /// becomes current, and <see cref="SizeWord"/> is lowered unless
    /// <paramref name="suppressSizeDecrement"/> is set.
    /// </summary>
    public bool RemoveCurrentCreature(bool suppressSizeDecrement = false)
    {
        if (Current is null)
        {
            return false;
        }

        var index = GetCurrentIndex();
        Detach(members[index]);
        members.RemoveAt(index);
        Current = members.Count == 0
            ? null
            : index == 0
                ? members[0]
                : members[index - 1];
        if (!suppressSizeDecrement)
        {
            DecrementSize();
        }
        return true;
    }

    private void DecrementSize() =>
        SizeWord = unchecked((ushort)(SizeWord - 1));

    public IReadOnlyList<Character> RemoveWhere(
        Func<Character, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var removed = members.Where(predicate).ToArray();
        if (removed.Length == 0)
        {
            return removed;
        }

        foreach (var member in removed)
        {
            members.Remove(member);
            Detach(member);
            // postcbt.pas, lines 234, 244 and 545: each party member is
            // removed with RemoveCreature(False, True). Only monsters
            // (nonPartyMember, line 545; combatst.pas, line 802) skip the
            // decrement, and they are never party members in the port.
            DecrementSize();
        }

        Current = Current is not null && members.Contains(Current)
            ? Current
            : members.FirstOrDefault();
        return removed;
    }

    public bool HasItem(ItemTypeId type) =>
        members.Any(member =>
            member.Inventory.Any(item => item.Type == type));

    public bool HasEffect(EffectId effect) =>
        members.Any(member => member.HasEffect(effect));

    public (byte Slot, byte PartyIndex)? FindMemorizedSpell(
        SpellId spell)
    {
        for (byte memberIndex = 0;
             memberIndex < members.Count;
             memberIndex++)
        {
            var memorized = members[memberIndex].Spells.Memorized;
            for (byte slot = 0; slot < memorized.Count; slot++)
            {
                if (memorized[slot] is
                    { Pending: false, Spell: var current } &&
                    current == spell)
                {
                    return (slot, memberIndex);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// The fastest and slowest movement in the party, a Hasted member's
    /// doubled and a Slowed one's halved (eclmenu.pas:MoveExtremes,
    /// lines 1101-1120). Haste wins when a member has both (line 1112).
    /// </summary>
    public (byte Maximum, byte Minimum) MovementExtremes()
    {
        // eclmenu.pas:MoveExtremes, lines 1107-1109 dereference the party
        // head unchecked; C# cannot read a missing member, so an empty
        // party is rejected.
        if (members.Count == 0)
        {
            throw new InvalidOperationException(
                "Cannot measure an empty party.");
        }

        // Lines 1108-1109 seed both extremes with the first member's
        // movement before its Haste or Slow is applied.
        var maximum = CurrentMovement(members[0]);
        var minimum = maximum;
        foreach (var member in members)
        {
            var movement = CurrentMovement(member);
            if (member.HasEffect(KnownEffectIds.Hasted))
            {
                // Line 1113: a Byte product stored unchecked ({$R-}).
                movement = unchecked((byte)(movement * 2));
            }
            else if (member.HasEffect(KnownEffectIds.Slowed))
            {
                movement = (byte)(movement / 2);
            }

            maximum = Math.Max(maximum, movement);
            minimum = Math.Min(minimum, movement);
        }

        return (maximum, minimum);
    }

    // movementCur, as the port reads it elsewhere (EclPartyEventHandler,
    // CHECK PARTY $9F; CombatantState).
    private static byte CurrentMovement(Character member) =>
        member.Runtime.CurrentMovement ??
        member.Progression.MovementBase;

    public PartyMetric Measure(Func<Character, byte> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        if (members.Count == 0)
        {
            throw new InvalidOperationException(
                "Cannot measure an empty party.");
        }

        var values = members.Select(selector).ToArray();
        return new(
            values.Min(),
            values.Max(),
            checked((byte)(values.Sum(value => (int)value) / values.Length)));
    }

    public int DestroyItems(ItemTypeId type)
    {
        var removed = 0;
        foreach (var member in members)
        {
            foreach (var item in member.Inventory
                .Where(item => item.Type == type)
                .ToArray())
            {
                item.Equipped = false;
                if (member.RemoveItem(item.Id))
                {
                    removed++;
                }
            }
        }

        return removed;
    }

    public byte Strength()
    {
        var strength = 0;
        foreach (var member in members)
        {
            var frontArmorClass =
                member.Runtime.FrontArmorClass ??
                member.Progression.BaseArmorClass;
            var ac = Math.Max(0, -frontArmorClass);
            var thac0 = member.Runtime.AdjustedThac0 is { } adjustedThac0 &&
                adjustedThac0 > 39
                ? adjustedThac0 - 39
                : 0;
            // PORT DEFECT (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
            var cleric = member.Progression.ClassLevels[0];
            var mage = member.Progression.ClassLevels[5];
            strength += checked(
                (cleric * 4 +
                 member.CurrentHitPoints +
                 ac * 5 +
                 thac0 * 5 +
                 mage * 8) / 10);
        }

        return checked((byte)strength);
    }

    public bool HasRanger() =>
        members.Any(member =>
            member.Identity.CharacterClass is
                CharacterClass.Ranger or
                CharacterClass.ClericRanger);

    public bool HasClass(int classIndex)
    {
        if (classIndex is < 0 or > 7)
        {
            throw new ArgumentOutOfRangeException(nameof(classIndex));
        }

        return members.Any(member =>
            // PORT DEFECT (user decision 2026-12-23): HasClass also counted an active earlier class (classLevels2); not counted.
            member.Progression.ClassLevels[classIndex] > 0);
    }

    public void AwardExperience(
        int total,
        bool partyWide)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(total);
        var recipients = partyWide
            ? members.Where(member => member.InPlay)
            : Current is { InPlay: true }
                ? [Current]
                : [];
        foreach (var member in recipients)
        {
            if (member.Progression.ClassCount <= 0)
            {
                throw new InvalidOperationException(
                    $"Character {member.Identity.Id.Value} has no class levels.");
            }

            member.Progression.Experience = checked(
                member.Progression.Experience +
                total / member.Progression.ClassCount);
        }
    }

    public void Move(int sourceIndex, int destinationIndex)
    {
        if ((uint)sourceIndex >= (uint)members.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceIndex));
        }

        if ((uint)destinationIndex >= (uint)members.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(destinationIndex));
        }

        var member = members[sourceIndex];
        members.RemoveAt(sourceIndex);
        members.Insert(destinationIndex, member);
    }

    private bool TryMove(int sourceIndex, int destinationIndex)
    {
        if (members.Count < 2 || sourceIndex == destinationIndex)
        {
            return false;
        }

        Move(sourceIndex, destinationIndex);
        return true;
    }

    private int GetCurrentIndex()
    {
        if (Current is null)
        {
            throw new InvalidOperationException("The party has no current character.");
        }

        var index = members.IndexOf(Current);
        if (index < 0)
        {
            throw new InvalidOperationException("The current character is not in the party.");
        }

        return index;
    }
}
