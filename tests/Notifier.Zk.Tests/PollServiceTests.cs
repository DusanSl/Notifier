using System.Net;
using System.Net.Http;
using System.Text;
using Notifier.Zk.Api;
using Notifier.Zk.Logic;
using Notifier.Zk.Models;

namespace Notifier.Zk.Tests;

public class PollServiceTests
{
    private const string Url = "http://localhost:5170";

    private sealed class FakeServer : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string Body { get; set; } = string.Empty;

        public void Returns(params long[] ids)
        {
            Status = HttpStatusCode.OK;
            Body = $$"""{"count":{{ids.Length}},"itemIds":[{{string.Join(",", ids)}}],"targetUrl":"http://localhost:5170/zk"}""";
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var content = new StringContent(Body, Encoding.UTF8, "application/json");
            return Task.FromResult(new HttpResponseMessage(Status) { Content = content });
        }
    }

    private readonly FakeServer _server = new();
    private DateTimeOffset _now = new(2026, 12, 17, 23, 0, 0, TimeSpan.FromHours(1));

    private PollService CreateService() =>
        new(new NotificationApiClient(new HttpClient(_server), "/api/notifications/zk"), () => _now);

    [Fact]
    public async Task Success_ReturnsCountAndTargetUrl()
    {
        _server.Returns(101, 102);

        var result = await CreateService().CheckAsync(Url);

        Assert.Equal(PollStatus.Ok, result.Status);
        Assert.Equal(2, result.Count);
        Assert.Equal("http://localhost:5170/zk", result.TargetUrl);
    }

    [Fact]
    public async Task ServerError_KeepsPreviousIds()
    {
        var service = CreateService();
        _server.Returns(101);
        await service.CheckAsync(Url);

        _server.Status = HttpStatusCode.ServiceUnavailable;
        var failed = await service.CheckAsync(Url);
        _server.Returns(101, 102);
        var recovered = await service.CheckAsync(Url);

        Assert.Equal(PollStatus.ServerUnavailable, failed.Status);
        Assert.Null(failed.Notification);
        Assert.Equal(new NotificationDecision(NotificationKind.NewItems, 1), recovered.Notification);
    }

    [Fact]
    public async Task BadJson_IsError()
    {
        _server.Body = "{ nije json";

        var result = await CreateService().CheckAsync(Url);

        Assert.Equal(PollStatus.Error, result.Status);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public async Task ServerDownAtMidnight_SummaryOnFirstSuccess()
    {
        var service = CreateService();
        _server.Returns(101);
        await service.CheckAsync(Url);

        _now = _now.AddHours(2);
        _server.Status = HttpStatusCode.ServiceUnavailable;
        await service.CheckAsync(Url);
        _server.Returns(104, 105);
        var result = await service.CheckAsync(Url);

        Assert.Equal(new NotificationDecision(NotificationKind.DailySummary, 2), result.Notification);
    }

    [Fact]
    public async Task ChangedServiceUrl_StartsNewBaseline()
    {
        var service = CreateService();
        _server.Returns(101);
        await service.CheckAsync(Url);

        _server.Returns(201);
        var result = await service.CheckAsync("http://localhost:6000");

        Assert.Equal(NotificationKind.None, result.Notification!.Kind);
    }
}