using System.Net;
using System.Text.Json;
using Notifier.Core.Api;

namespace Notifier.Core.Tests;

public class NotificationApiClientTests
{
    private const string Url = "http://localhost:5170";

    private readonly FakeServer _server = new();

    private NotificationApiClient CreateClient() =>
        new(new HttpClient(_server), "/api/notifications/minibiz");

    [Fact]
    public async Task ReadsPayload_AndBuildsUrl()
    {
        _server.Returns(201, 202);

        var payload = await CreateClient().GetNotificationsAsync(Url + "/");

        Assert.Equal(2, payload.Count);
        Assert.Equal(new long[] { 201, 202 }, payload.ItemIds);
        Assert.Equal("http://localhost:5170/stranica", payload.TargetUrl);
        Assert.Equal("http://localhost:5170/api/notifications/minibiz", _server.LastRequestUri!.ToString());
    }

    [Fact]
    public async Task ErrorStatus_ThrowsApiException()
    {
        _server.Status = HttpStatusCode.ServiceUnavailable;

        var ex = await Assert.ThrowsAsync<NotificationApiException>(
            () => CreateClient().GetNotificationsAsync(Url));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ex.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ nije json")]
    [InlineData("{}")]
    [InlineData("""{"count":1,"itemIds":null}""")]
    public async Task BadBody_ThrowsJsonException(string body)
    {
        _server.Body = body;

        await Assert.ThrowsAsync<JsonException>(() => CreateClient().GetNotificationsAsync(Url));
    }

    [Theory]
    [InlineData("""{"count":-1,"itemIds":[]}""")]
    [InlineData("""{"count":5,"itemIds":[]}""")]
    public async Task InconsistentCount_IsRejected(string body)
    {
        _server.Body = body;

        await Assert.ThrowsAsync<InvalidDataException>(() => CreateClient().GetNotificationsAsync(Url));
    }

    [Fact]
    public async Task TooManyItems_AreRejected()
    {
        _server.Returns(Enumerable.Range(1, NotificationApiClient.MaxItemIds + 1).Select(i => (long)i).ToArray());

        await Assert.ThrowsAsync<InvalidDataException>(() => CreateClient().GetNotificationsAsync(Url));
    }

    [Fact]
    public async Task TooLargeResponse_IsRejected()
    {
        _server.Body = new string('a', NotificationApiClient.MaxResponseBytes + 1);

        await Assert.ThrowsAsync<InvalidDataException>(() => CreateClient().GetNotificationsAsync(Url));
    }
}
