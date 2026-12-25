using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class YellTauntService
{
    private readonly SavingThrowService saves;

    public YellTauntService(
        SavingThrowService saves)
    {
        this.saves =
            saves ?? throw new ArgumentNullException(nameof(saves));
    }

    public TauntResult Execute(
        Party party,
        Character yeller)
    {
        ArgumentNullException.ThrowIfNull(party);
        return Execute(party.Members, yeller);
    }

    public TauntResult Execute(
        IEnumerable<Character> characters,
        Character yeller)
    {
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(yeller);
        var affected = new List<Character>();
        var messages = new List<string>();
        foreach (var character in characters)
        {
            if (character.Status != CreatureStatus.Okay ||
                character.Abilities[Ability.Intelligence].Current <= 3 ||
                character.Runtime.Hostile ==
                    yeller.Runtime.Hostile ||
                character.IsHelpless() ||
                // fxengine.pas:239: curChar is the yeller (combat.pas:204,
                // 269), the opposing creature for effects 8/9/45/46.
                saves.Roll(character, 4, 0, yeller).Saved)
            {
                continue;
            }

            // fxengine.pas:240 AddEffectWithMessage. Effect 91 is only
            // ever added with duration 0, so its replacement step
            // (lines 1046-1048) never removes a copy; a plain add is the
            // same.
            character.AddEffect(new(
                KnownEffectIds.Taunted,
                0,
                255,
                0));
            affected.Add(character);
            messages.Add(
                $"{character.Identity.Name} wants to kill " +
                yeller.Identity.Name);
        }
        return new(affected, messages);
    }
}
