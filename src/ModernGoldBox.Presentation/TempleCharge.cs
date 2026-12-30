using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>
/// A temple service that is paid for: CoK temple.pas:ConfirmCureAnyway and ConfirmCureCost (36-79) and Pool of Radiance
/// OVL04.PAS:AskCastAnyway and ChargeForCure (80-135). Death Knights of Krynn's temple takes no payment.
/// </summary>
public static class TempleCharge
{
    public const string PayQuery = "pay for cure ";

    /// <summary>The steps of one service on <paramref name="patient"/>.</summary>
    /// <param name="notNeeded">Why the patient does not need the service, which is asked about first; null when they do.</param>
    /// <param name="coins">The word for the coins the price is in.</param>
    /// <param name="cure">Takes the price and does the service: the messages about the patient, or null when the price
    /// cannot be paid, with nothing done.</param>
    public static IEnumerable<TempleStep> Steps(
        CanvasText text, PartyRosterPanel panel, IPartyMember patient, string? notNeeded, string service, long price,
        string coins, Func<IReadOnlyList<string>?> cure)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(patient);
        ArgumentNullException.ThrowIfNull(cure);
        return Run();

        IEnumerable<TempleStep> Run()
        {
            var yes = true;
            if (notNeeded is not null)
            {
                yield return new TempleQuestion(
                    canvas => Say(canvas, notNeeded), ShopTempleScreen.CastAnywayPrompt, answer => yes = answer);
                if (!yes)
                {
                    yield break;
                }
            }

            // A declined or unaffordable price stays in the window: it is cleared only after a payment.
            yield return new TempleQuestion(
                canvas =>
                {
                    CanvasText.ClearRect(canvas, 1, 17, 38, 22);
                    new MessageWindow(text).Print(
                        canvas, 1, 17, 38, 22, 10, 0, true, $"{service} will only cost {price} {coins} pieces.");
                },
                PayQuery, answer => yes = answer, ClearsAfter: false);
            if (!yes)
            {
                yield break;
            }

            if (cure() is not { } messages)
            {
                yield return new TempleRefusal(ShopTempleScreen.NotEnoughMoneyText);
                yield break;
            }

            foreach (var message in messages)
            {
                yield return new TempleNotice(canvas => Say(canvas, message));
            }
        }

        void Say(IndexedCanvas canvas, string message) =>
            panel.PrintCreatureMessage(canvas, patient, message, InterfaceState.ShopTemple);
    }
}
