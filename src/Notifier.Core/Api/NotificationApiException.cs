using System.Net;

namespace Notifier.Core.Api;

public sealed class NotificationApiException : Exception
{
    public HttpStatusCode StatusCode { get; }

    public NotificationApiException(HttpStatusCode statusCode, string message)
        : base(message)
    {
        StatusCode = statusCode;
    }
}
