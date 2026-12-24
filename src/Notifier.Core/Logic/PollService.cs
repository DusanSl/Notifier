using Notifier.Core.Api;
using Notifier.Core.Models;

namespace Notifier.Core.Logic;

/// <summary>
/// Jedna provera: poziv API-ja, pa pravilo obaveštavanja. Greška nikad ne dira pravilo,
/// pa se posle oporavka nastavlja od poslednjeg uspešnog stanja.
/// </summary>
public sealed class PollService
{
    private readonly NotificationApiClient _client;
    private readonly Func<string, INotificationPolicy> _createPolicy;
    private readonly Func<DateTimeOffset> _now;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private INotificationPolicy? _policy;
    private string? _policyBaseUrl;

    /// <param name="createPolicy">
    /// Pravi pravilo za datu adresu servisa. Poziva se za prvu proveru i posle svake promene
    /// adrese, jer ID-jevi sa jednog servera ne znače ništa na drugom.
    /// </param>
    public PollService(
        NotificationApiClient client,
        Func<string, INotificationPolicy> createPolicy,
        Func<DateTimeOffset> now)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _createPolicy = createPolicy ?? throw new ArgumentNullException(nameof(createPolicy));
        _now = now ?? throw new ArgumentNullException(nameof(now));
    }

    public async Task<PollResult> CheckAsync(string baseUrl, CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_policy is null || _policyBaseUrl != baseUrl)
            {
                _policy = _createPolicy(baseUrl);
                _policyBaseUrl = baseUrl;
            }

            var payload = await _client.GetNotificationsAsync(baseUrl, cancellationToken).ConfigureAwait(false);

            return new PollResult(PollStatus.Ok, baseUrl, _now())
            {
                Count = payload.Count,
                ItemIds = payload.ItemIds,
                TargetUrl = payload.TargetUrl ?? string.Empty,
                Notification = _policy.Evaluate(payload.Count, payload.ItemIds)
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new PollResult(ErrorClassifier.Classify(ex), baseUrl, _now())
            {
                ErrorMessage = ErrorClassifier.Describe(ex)
            };
        }
        finally
        {
            _lock.Release();
        }
    }
}
