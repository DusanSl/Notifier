using Notifier.Zk.Api;
using Notifier.Zk.Models;

namespace Notifier.Zk.Logic;

public sealed class PollService
{
    private readonly NotificationApiClient _client;
    private readonly Func<DateTimeOffset> _now;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private NotificationPolicy _policy;
    private string? _baseUrl;

    public PollService(NotificationApiClient client, Func<DateTimeOffset> now)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _now = now ?? throw new ArgumentNullException(nameof(now));
        _policy = new NotificationPolicy(now);
    }

    public async Task<PollResult> CheckAsync(string baseUrl, CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_baseUrl is not null && _baseUrl != baseUrl)
                _policy = new NotificationPolicy(_now);
            _baseUrl = baseUrl;

            var payload = await _client.GetNotificationsAsync(baseUrl, cancellationToken).ConfigureAwait(false);

            return new PollResult(PollStatus.Ok, _now())
            {
                Count = payload.Count,
                TargetUrl = payload.TargetUrl,
                Notification = _policy.Evaluate(payload.Count, payload.ItemIds)
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new PollResult(ErrorClassifier.Classify(ex), _now()) { ErrorMessage = ex.Message };
        }
        finally
        {
            _lock.Release();
        }
    }
}