using System.Net;
using System.Text.Json;
using Notifier.Core.Api;
using Notifier.Core.Logic;
using Notifier.Core.Models;

namespace Notifier.Core.Tests;

public class ErrorClassifierTests
{
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, PollStatus.ServerUnavailable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, PollStatus.ServerUnavailable)]
    [InlineData(HttpStatusCode.RequestTimeout, PollStatus.ServerUnavailable)]
    [InlineData(HttpStatusCode.TooManyRequests, PollStatus.ServerUnavailable)]
    [InlineData(HttpStatusCode.BadRequest, PollStatus.Error)]
    [InlineData(HttpStatusCode.Unauthorized, PollStatus.Error)]
    [InlineData(HttpStatusCode.NotFound, PollStatus.Error)]
    public void ApiError_IsClassifiedByStatusCode(HttpStatusCode code, PollStatus expected)
    {
        Assert.Equal(expected, ErrorClassifier.Classify(new NotificationApiException(code, "greška")));
    }

    [Fact]
    public void NetworkErrorAndTimeout_AreServerUnavailable()
    {
        Assert.Equal(PollStatus.ServerUnavailable, ErrorClassifier.Classify(new HttpRequestException()));
        Assert.Equal(PollStatus.ServerUnavailable, ErrorClassifier.Classify(new TaskCanceledException()));
    }

    [Fact]
    public void BadResponse_IsError()
    {
        Assert.Equal(PollStatus.Error, ErrorClassifier.Classify(new JsonException()));
        Assert.Equal(PollStatus.Error, ErrorClassifier.Classify(new InvalidDataException()));
    }
}
