using Notifier.Core.Settings;

namespace Notifier.Core.Logic;

/// <summary>
/// Vreme do sledeće provere. Posle uzastopnih neuspeha čeka se 2, 4, pa najviše 8 puta duže,
/// a ±10% razlike sprečava da svi klijenti pozovu server u istom trenutku.
/// </summary>
public static class PollingDelay
{
    /// <param name="random">Broj od 0 do 1, npr. Random.Shared.NextDouble().</param>
    public static TimeSpan Compute(int intervalSeconds, int consecutiveFailures, double random)
    {
        var backoff = consecutiveFailures switch
        {
            <= 0 => 1,
            1 => 2,
            2 => 4,
            _ => 8
        };

        var seconds = intervalSeconds * backoff * (0.9 + random * 0.2);

        return TimeSpan.FromSeconds(Math.Clamp(
            seconds,
            NotifierSettings.MinIntervalSeconds,
            NotifierSettings.MaxIntervalSeconds));
    }
}
