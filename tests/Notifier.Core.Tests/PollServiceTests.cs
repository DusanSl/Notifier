using System.Net;
using Notifier.Core.Api;
using Notifier.Core.Logic;
using Notifier.Core.Models;

namespace Notifier.Core.Tests;

public class PollServiceTests
{
    private const string Url = "http://localhost:5170";
    private const string OtherUrl = "http://localhost:6000";

    /// <summary>Najjednostavnije pravilo: javlja samo broj novih stavki.</summary>
    private sealed class NewItemsPolicy : INotificationPolicy
    {
        private readonly ChangeDetector _detector = new();

        public NotificationDecision Evaluate(int count, IReadOnlyList<long> itemIds)
        {
            var newIds = _detector.Process(itemIds);
            return newIds.Count > 0
                ? new NotificationDecision(NotificationKind.NewItems, newIds.Count)
                : NotificationDecision.Silent;
        }
    }

    private readonly FakeServer _server = new();
    private readonly List<string> _policiesCreatedFor = new();
    private readonly PollService _service;

    public PollServiceTests()
    {
        var http = new HttpClient(_server) { Timeout = TimeSpan.FromMilliseconds(200) };
        _service = new PollService(
            new NotificationApiClient(http, "/api/notifications/test"),
            baseUrl =>
            {
                _policiesCreatedFor.Add(baseUrl);
                return new NewItemsPolicy();
            },
            () => new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.FromHours(1)));
    }

    [Fact]
    public async Task Success_ReturnsEverythingTheAppNeeds()
    {
        _server.Returns(101, 102);

        var result = await _service.CheckAsync(Url);

        Assert.Equal(PollStatus.Ok, result.Status);
        Assert.Equal(Url, result.BaseUrl);
        Assert.Equal(2, result.Count);
        Assert.Equal(new long[] { 101, 102 }, result.ItemIds);
        Assert.Equal("http://localhost:5170/stranica", result.TargetUrl);
    }

    [Fact]
    public async Task MissingTargetUrl_IsEmptyString()
    {
        _server.Body = """{"count":0,"itemIds":[],"targetUrl":null}""";

        var result = await _service.CheckAsync(Url);

        Assert.Equal(PollStatus.Ok, result.Status);
        Assert.Equal(string.Empty, result.TargetUrl);
    }

    [Fact]
    public async Task ServerError_IsSilent_AndKeepsPreviousIds()
    {
        _server.Returns(101);
        await _service.CheckAsync(Url);

        _server.Status = HttpStatusCode.ServiceUnavailable;
        var failed = await _service.CheckAsync(Url);
        _server.Returns(101, 102);
        var recovered = await _service.CheckAsync(Url);

        Assert.Equal(PollStatus.ServerUnavailable, failed.Status);
        Assert.Equal(NotificationDecision.Silent, failed.Notification);
        Assert.Equal(new NotificationDecision(NotificationKind.NewItems, 1), recovered.Notification);
    }

    [Fact]
    public async Task ServerThatNeverResponds_TimesOut()
    {
        _server.NeverResponds = true;

        var result = await _service.CheckAsync(Url);

        Assert.Equal(PollStatus.ServerUnavailable, result.Status);
        Assert.Equal("Isteklo je vreme za odgovor servera.", result.ErrorMessage);
    }

    [Fact]
    public async Task ChangedServiceUrl_GetsNewPolicy()
    {
        _server.Returns(101);
        await _service.CheckAsync(Url);
        await _service.CheckAsync(Url);

        _server.Returns(201);
        var result = await _service.CheckAsync(OtherUrl);

        Assert.Equal(new[] { Url, OtherUrl }, _policiesCreatedFor);
        Assert.Equal(NotificationDecision.Silent, result.Notification);
    }

    [Fact]
    public async Task CancelledCheck_Throws_InsteadOfReportingServerError()
    {
        _server.NeverResponds = true;
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));

        var cancelled = false;
        try
        {
            await _service.CheckAsync(Url, cts.Token);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }

        Assert.True(cancelled);
    }
}
