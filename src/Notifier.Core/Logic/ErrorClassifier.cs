using System.Net;
using Notifier.Core.Api;
using Notifier.Core.Models;

namespace Notifier.Core.Logic;

/// <summary>
/// Razlikuje privremenu nedostupnost servera od greške koju ponovni pokušaj neće rešiti.
/// </summary>
public static class ErrorClassifier
{
    public static PollStatus Classify(Exception exception) => exception switch
    {
        HttpRequestException => PollStatus.ServerUnavailable,
        OperationCanceledException => PollStatus.ServerUnavailable,
        NotificationApiException api when IsTemporary(api.StatusCode) => PollStatus.ServerUnavailable,
        _ => PollStatus.Error
    };

    public static string Describe(Exception exception) => exception is OperationCanceledException
        ? "Isteklo je vreme za odgovor servera."
        : exception.Message;

    private static bool IsTemporary(HttpStatusCode code) =>
        (int)code >= 500
        || code == HttpStatusCode.RequestTimeout
        || code == HttpStatusCode.TooManyRequests;
}
