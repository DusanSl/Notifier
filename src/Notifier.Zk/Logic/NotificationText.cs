namespace Notifier.Zk.Logic;

public static class NotificationText
{
    public static string? For(NotificationDecision? decision) => decision?.Kind switch
    {
        NotificationKind.NewItems => $"Novih zadataka kojima danas ističe rok: {decision.Count}",
        NotificationKind.DailySummary => $"Danas ističe rok: {decision.Count} {Noun(decision.Count)}",
        _ => null
    };

    private static string Noun(int count)
    {
        if (count % 100 is >= 11 and <= 14)
            return "zadataka";

        return (count % 10) switch
        {
            1 => "zadatak",
            2 or 3 or 4 => "zadatka",
            _ => "zadataka"
        };
    }
}