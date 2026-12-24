using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Notifier.Core.Api;
using Notifier.Core.Logic;
using Notifier.Core.Models;
using Notifier.MiniBiz.Logic;
using Notifier.MockApi;

namespace Notifier.MiniBiz.Tests;

/// <summary>
/// Ceo put bez prozora: mock stanje → HTTP odgovor → provera → pravilo → sačuvano stanje.
/// </summary>
public sealed class MiniBizFlowTests : IDisposable
{
    private const string Url = "http://localhost:5170";

    private sealed class MockServer : HttpMessageHandler
    {
        public MiniBizState State { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var snapshot = State.Get();
            var body = JsonSerializer.Serialize(new { count = snapshot.ItemIds.Count, itemIds = snapshot.ItemIds, targetUrl = Url + "/minibiz" });

            return Task.FromResult(new HttpResponseMessage(snapshot.Available ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "minibiz-" + Guid.NewGuid().ToString("N"));
    private readonly MockServer _server = new();
    private DateTimeOffset _now = new(2026, 12, 24, 23, 59, 0, TimeSpan.FromHours(1));
    private SeenInvoicesStore _store = null!;
    private PollService _service = null!;

    public MiniBizFlowTests() => StartApp();

    private string StatePath => Path.Combine(_folder, "state.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    /// <summary>Isto što i pokretanje aplikacije: sve novo, osim fajla na disku.</summary>
    private void StartApp()
    {
        _store = new SeenInvoicesStore(StatePath);
        _service = new PollService(
            new NotificationApiClient(new HttpClient(_server), "/api/notifications/minibiz"),
            baseUrl => new MiniBizPolicy(_store.Load(baseUrl)),
            () => _now);
    }

    private async Task<string?> CheckAsync(string url = Url)
    {
        var result = await _service.CheckAsync(url);
        if (result.Status == PollStatus.Ok)
            _store.Save(result.BaseUrl, result.ItemIds);
        return InvoiceText.ForNotification(result.Notification, result.Count);
    }

    [Fact]
    public async Task FirstStart_ReportsWaitingInvoices_Once()
    {
        Assert.Equal("3 fakture čekaju odluku.", await CheckAsync());
        Assert.Null(await CheckAsync());
    }

    [Fact]
    public async Task ReplacedInvoice_IsReported_EvenThoughCountIsTheSame()
    {
        await CheckAsync();

        _server.State.Replace(201, 204);

        Assert.Equal("1 nova faktura čeka odluku. Ukupno na čekanju: 3.", await CheckAsync());
        Assert.Null(await CheckAsync());
    }

    [Fact]
    public async Task Midnight_DoesNotHideNewInvoice_AndDoesNotRepeatOldOnes()
    {
        await CheckAsync();

        _now = _now.AddMinutes(2);
        Assert.Null(await CheckAsync());

        _now = _now.AddDays(1);
        _server.State.Add();
        Assert.Equal("1 nova faktura čeka odluku. Ukupno na čekanju: 4.", await CheckAsync());
    }

    [Fact]
    public async Task InvoiceThatArrivesWhileAppIsOff_IsReportedAtStart()
    {
        await CheckAsync();

        _server.State.Add();
        StartApp();

        Assert.Equal("1 nova faktura čeka odluku. Ukupno na čekanju: 4.", await CheckAsync());
    }

    [Fact]
    public async Task RestartWithoutChanges_IsSilent()
    {
        await CheckAsync();
        StartApp();

        Assert.Null(await CheckAsync());
    }

    [Fact]
    public async Task Outage_IsSilent_AndInvoiceFromOutageIsReportedAfterRecovery()
    {
        await CheckAsync();

        _server.State.SetAvailability(false);
        Assert.Null(await CheckAsync());
        _server.State.Add();
        StartApp();
        Assert.Null(await CheckAsync());

        _server.State.SetAvailability(true);
        Assert.Equal("1 nova faktura čeka odluku. Ukupno na čekanju: 4.", await CheckAsync());
    }

    [Fact]
    public async Task OtherService_StartsFromSummary()
    {
        await CheckAsync();

        Assert.Equal("3 fakture čekaju odluku.", await CheckAsync("http://drugi-server"));
    }

    [Fact]
    public async Task DamagedStateFile_IsTreatedAsFirstStart()
    {
        await CheckAsync();
        File.WriteAllText(StatePath, "{ nije json");
        StartApp();

        Assert.Equal("3 fakture čekaju odluku.", await CheckAsync());
    }

    [Fact]
    public async Task UnchangedInvoices_AreNotWrittenAgain()
    {
        await CheckAsync();
        File.Delete(StatePath);

        await CheckAsync();
        Assert.False(File.Exists(StatePath));

        _server.State.Add();
        await CheckAsync();
        Assert.True(File.Exists(StatePath));
    }
}
