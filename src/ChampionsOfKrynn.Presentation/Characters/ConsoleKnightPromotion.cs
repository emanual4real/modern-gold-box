using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Presentation.Characters;

public sealed class ConsoleKnightPromotion
{
    private readonly KnightPromotionService promotion;

    public ConsoleKnightPromotion(
        KnightPromotionService? promotion = null)
    {
        this.promotion = promotion ??
            new(new CharacterDerivedStatCalculator());
    }

    public void Run(
        Character character,
        TextReader input,
        TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        var eligibility = promotion.Eligibility(character);
        // chargen.pas:1924-1925: other classes and Knights of the Rose leave
        // without a message.
        if (eligibility == KnightPromotionEligibility.Unavailable)
        {
            return;
        }

        var name = character.Identity.Name;
        var toSword = character.Identity.KnightOrder == 1;
        output.WriteLine(name);
        output.WriteLine("is petitioning to become a");
        output.WriteLine($"Knight Of The {(toSword ? "sword" : "rose")}");
        switch (eligibility)
        {
            case KnightPromotionEligibility.Inexperienced:
                // chargen.pas:1942 and 1962: only the Sword text has a period.
                output.WriteLine(toSword
                    ? $"{name} is too inexperienced."
                    : $"{name} is too inexperienced");
                return;
            case KnightPromotionEligibility.Unqualified:
                output.WriteLine($"{name} does not qualify.");
                return;
        }

        output.WriteLine($"{name} may become a");
        output.WriteLine($"Knight Of The {(toSword ? "Sword" : "Rose")}");
        while (true)
        {
            output.Write("C to change, or Enter to exit: ");
            var answer = input.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(answer) ||
                answer.Equals("E", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (answer.Equals("C", StringComparison.OrdinalIgnoreCase))
            {
                promotion.Advance(character);
                return;
            }

            output.WriteLine("Choose C or Enter.");
        }
    }
}
