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
                saves.Roll(character, 4).Saved)
            {
                continue;
            }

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
