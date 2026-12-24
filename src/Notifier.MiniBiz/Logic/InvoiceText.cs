using Notifier.Core.Logic;

namespace Notifier.MiniBiz.Logic;

/// <summary>
/// Tekstovi sa ispravnom množinom: 1 faktura čeka, 2 fakture čekaju, 5 faktura čeka.
/// </summary>
public static class InvoiceText
{
    /// <summary>Tekst obaveštenja, ili null ako korisnika ne treba obavestiti.</summary>
    public static string? ForNotification(NotificationDecision decision, int total) => decision.Kind switch
    {
        NotificationKind.NewItems => $"{New(decision.Count)} odluku. Ukupno na čekanju: {total}.",
        NotificationKind.Summary => $"{Waiting(decision.Count)}.",
        _ => null
    };

    /// <summary>Npr. „3 fakture čekaju odluku“.</summary>
    public static string Waiting(int count) => count == 0
        ? "Nema faktura na čekanju"
        : Pick(count, "faktura čeka", "fakture čekaju", "faktura čeka") + " odluku";

    private static string New(int count) =>
        Pick(count, "nova faktura čeka", "nove fakture čekaju", "novih faktura čeka");

    private static string Pick(int count, string one, string few, string many)
    {
        var form = (count % 100 is >= 11 and <= 14) ? many : (count % 10) switch
        {
            1 => one,
            2 or 3 or 4 => few,
            _ => many
        };

        return $"{count} {form}";
    }
}
