using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;

namespace Krynn.Core.Combat;

/// <summary>What <see cref="AgingDeaths.Walk"/> found about one member: a warning, or a death from age with who saw it.</summary>
/// <param name="Creature">The member.</param>
/// <param name="Died">True when the member died of age (status Gone); false for a warning.</param>
/// <param name="Witnesses">How many members the source counted watching; 0 for none, 1 for the witness, more for many.</param>
/// <param name="Witness">The last member counted, the one the single witness line names.</param>
public sealed record AgeEvent<T>(T Creature, bool Died, int Witnesses, T? Witness)
    where T : class
{
    /// <summary>True just before the member dies: the source shows two windows first (combat.pas:148-163).</summary>
    public bool Collapsing { get; init; }
}

/// <summary>How a page of <see cref="AgingDeaths.Pages"/> is shown (DKK combat.pas:148-178).</summary>
public enum AgingPageKind
{
    /// <summary>charhlp.pas:PrintCreatureMessage: the member's name, then the text, from row 10.</summary>
    Creature,

    /// <summary>
    /// KillCreature's "dies from age" message (combat.pas:164). A screen that shows the kill's own message and fall leaves this page out.
    /// </summary>
    Death,

    /// <summary>A white message window in columns 23-38, rows 14-21.</summary>
    Window,

    /// <summary>The same window in yellow: the witness line.</summary>
    Witness,
}

/// <summary>One message of the aging deaths, shown until a key.</summary>
public sealed record AgingPage<T>(AgingPageKind Kind, T Creature, string Text);

/// <summary>
/// combat.pas:AgingDeaths (DKK 123-185): after a fight in which someone aged, a living member of the party's roster within 10 years of
/// its race's age limit is warned and one past it dies of age. The limits: elves 1600, half-elves 325, dwarves 525, kender 199,
/// humans 120.
/// </summary>
// DECIDED (user, 2026-12-25, CB-10): both games follow Death Knights of Krynn (combat.pas:116, 123-185; effhndlr.pas:1057); Champions of
// Krynn's source ages a hasted creature a year (effhndlr.pas:1124-1132) and has no death from age.
public static class AgingDeaths
{
    public const string Warning = "who is looking very old";
    public const string Strain = "the strain of the last battle has worn heavily on ";
    public const string LastBreath = "breathes deeply one last time and crumples to the ground.";
    public const string Death = "dies from age";
    public const string NoWitness = "Sadly, no party member witnesses the passing of the champion.";
    public const string OneWitness = " weeps at the loss of such a venerable companion.";
    public const string ManyWitnesses = " The remaining party members are overcome with grief as they search ";
    public const string BodySearch = "'s body for valuables.";

    /// <summary>The warnings and deaths of <see cref="Walk"/>, all at once.</summary>
    public static IReadOnlyList<AgeEvent<T>> Resolve<T>(
        IReadOnlyList<T> creatures,
        Func<T, bool> isMember,
        Func<T, CreatureStatus> status,
        Func<T, (Race Race, int Age)> raceAndAge,
        Func<T, bool> isWitness,
        Action<T> kill)
        where T : class =>
        Walk(creatures, isMember, status, raceAndAge, isWitness, kill).Where(found => !found.Collapsing).ToList();

    /// <summary>
    /// The warnings and deaths, in party-list order, as they are asked for: a member who dies is reported as collapsing, is killed
    /// when the next event is asked for, and is then reported dead.
    /// </summary>
    /// <param name="creatures">The combatants in party-list order.</param>
    /// <param name="isMember">combat.notPcNpc &lt;&gt; 1: the party's roster holds it.</param>
    /// <param name="status">The creature's status.</param>
    /// <param name="raceAndAge">The creature's race and age.</param>
    /// <param name="isWitness">Enabled, Okay and not an enemy, asked after the death.</param>
    /// <param name="kill">FxEngine.KillCreature(creature, Gone).</param>
    // SOURCE DEFECT: combat.pas:123-182 never zero `count`, the witness count: the Pascal starts from whatever the stack held and adds to
    // it across deaths. C# starts it at 0 (C# requires a value) and, as the source does, does not reset it between deaths.
    public static IEnumerable<AgeEvent<T>> Walk<T>(
        IReadOnlyList<T> creatures,
        Func<T, bool> isMember,
        Func<T, CreatureStatus> status,
        Func<T, (Race Race, int Age)> raceAndAge,
        Func<T, bool> isWitness,
        Action<T> kill)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(creatures);
        var count = 0;
        foreach (var current in creatures)
        {
            // The source compares the status as a ShortInt.
            if ((sbyte)status(current) >= (sbyte)CreatureStatus.Dead || !isMember(current))
            {
                continue;
            }

            var (race, age) = raceAndAge(current);
            var limit = race switch
            {
                Race.QualinestiElf or Race.SilvanestiElf => 1600,
                Race.HalfElf => 325,
                Race.MountainDwarf or Race.HillDwarf => 525,
                Race.Kender => 199,
                Race.Human => 120,
                _ => int.MaxValue,
            };
            if (age > limit)
            {
                yield return new(current, false, 0, null) { Collapsing = true };
                kill(current);
                T? witness = null;
                foreach (var other in creatures.Where(isWitness))
                {
                    count++;
                    witness = other;
                }

                yield return new(current, true, count, witness);
            }
            else if (limit != int.MaxValue && age > limit - 10)
            {
                yield return new(current, false, 0, null);
            }
        }
    }

    /// <summary>
    /// The messages the player steps through, in the order the source shows them, made as they are asked for: over
    /// <see cref="Walk"/>, the death happens between the second window and the death message, as in the source.
    /// </summary>
    // DECIDED (user, 2026-12-25): a space goes between the pronoun and lastBreathMsg; the source (combat.pas:160, gdconsts.pas:914) joins
    // them: "hebreathes deeply".
    public static IEnumerable<AgingPage<T>> Pages<T>(
        IEnumerable<AgeEvent<T>> events, Func<T, string> name, Func<T, bool> isFemale)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(events);
        foreach (var ageEvent in events)
        {
            var creature = ageEvent.Creature;
            if (ageEvent.Collapsing)
            {
                yield return new(AgingPageKind.Window, creature, Strain + name(creature) + ".  ");
                yield return new(AgingPageKind.Window, creature, (isFemale(creature) ? "she " : "he ") + LastBreath);
            }
            else if (!ageEvent.Died)
            {
                yield return new(AgingPageKind.Creature, creature, Warning);
            }
            else
            {
                yield return new(AgingPageKind.Death, creature, Death);
                yield return new(AgingPageKind.Witness, creature, ageEvent.Witnesses switch
                {
                    0 => NoWitness,
                    1 => name(ageEvent.Witness!) + OneWitness,
                    _ => ManyWitnesses + name(creature) + BodySearch,
                });
            }
        }
    }
}
