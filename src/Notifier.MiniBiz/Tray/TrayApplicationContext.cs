using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.NetworkInformation;
using CommunityToolkit.WinUI.Notifications;
using Microsoft.Win32;
using Notifier.Core.Api;
using Notifier.Core.Logging;
using Notifier.Core.Logic;
using Notifier.Core.Models;
using Notifier.Core.Settings;
using Notifier.MiniBiz.Logic;
using Notifier.MiniBiz.Settings;

namespace Notifier.MiniBiz.Tray;

/// <summary>
/// Ikonica, meni i obaveštenja. Provera, poređenje i pravila su u Notifier.Core i u Logic,
/// a ovde se njihov rezultat samo prikazuje. Sve osim označenih događaja radi na UI niti.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private const string EndpointPath = "/api/notifications/minibiz";

    private readonly AppLog _log;
    private readonly SynchronizationContext _ui;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly CancellationTokenSource _cts = new();
    private readonly SettingsStore<NotifierSettings> _settingsStore;
    private readonly SeenInvoicesStore _seenInvoices;
    private readonly PollService _pollService;
    private readonly PollingLoop _loop;

    private readonly NotifyIcon _icon;
    private readonly ToolStripMenuItem _countItem = new("Broj faktura: -") { Enabled = false };
    private readonly ToolStripMenuItem _statusItem = new("Provera u toku...") { Enabled = false };
    private readonly ToolStripMenuItem _openItem = new("Otvori MiniBiz") { Enabled = false };

    private NotifierSettings _settings;
    private SettingsWindow? _settingsWindow;
    private string _targetUrl = string.Empty;

    /// <param name="ui">Kontekst UI niti; petlja provere i događaji se vraćaju na njega.</param>
    public TrayApplicationContext(AppLog log, SynchronizationContext ui)
    {
        _log = log;
        _ui = ui;

        _settingsStore = new SettingsStore<NotifierSettings>(
            JsonFile.PathInAppData(Program.AppFolder, "settings.json"));
        _seenInvoices = new SeenInvoicesStore(
            JsonFile.PathInAppData(Program.AppFolder, "state.json"));
        _settings = _settingsStore.Load();

        _pollService = new PollService(
            new NotificationApiClient(_http, EndpointPath),
            baseUrl => new MiniBizPolicy(_seenInvoices.Load(baseUrl)),
            () => DateTimeOffset.Now);
        _loop = new PollingLoop(
            CheckAsync,
            failures => PollingDelay.Compute(_settings.IntervalSeconds, failures, Random.Shared.NextDouble()),
            ex => _log.Write($"Neočekivana greška pri proveri: {ex}"));

        _openItem.Click += (_, _) => OpenPage(_targetUrl);

        var menu = new ContextMenuStrip();
        menu.Items.Add(_countItem);
        menu.Items.Add(_statusItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Proveri sada", null, (_, _) => _loop.CheckNow());
        menu.Items.Add(_openItem);
        menu.Items.Add("Podešavanja...", null, (_, _) => OpenSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Izlaz", null, (_, _) => ExitThread());

        _icon = new NotifyIcon
        {
            Icon = TrayIconFactory.CreateUnknown(),
            Text = Program.AppTitle,
            ContextMenuStrip = menu,
            Visible = true
        };
        _icon.DoubleClick += (_, _) => OpenPage(_targetUrl);
        _icon.BalloonTipClicked += (_, _) => OpenPage(_targetUrl);

        // Ova tri događaja ne stižu na UI niti.
        ToastNotificationManagerCompat.OnActivated += OnToastActivated;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;

        _log.Write($"Aplikacija pokrenuta, servis {_settings.BaseUrl}, interval {_settings.IntervalSeconds} s");
        _ = _loop.RunAsync(_cts.Token);
    }

    // ---------- Provera ----------

    private async Task<bool> CheckAsync(CancellationToken cancellationToken)
    {
        var result = await _pollService.CheckAsync(_settings.BaseUrl, cancellationToken);

        // Korisnik je u međuvremenu promenio adresu, pa se ovaj odgovor više ne prikazuje.
        if (result.BaseUrl != _settings.BaseUrl)
            return true;

        if (result.Status == PollStatus.Ok)
            ShowSuccess(result);
        else
            ShowFailure(result);

        return result.Status == PollStatus.Ok;
    }

    private void ShowSuccess(PollResult result)
    {
        _targetUrl = UrlPolicy.TryCreateSafeBrowserUri(result.TargetUrl, out var uri)
            ? uri.AbsoluteUri
            : string.Empty;
        _openItem.Enabled = _targetUrl.Length > 0;

        _countItem.Text = $"Broj faktura: {result.Count}";
        _statusItem.Text = $"Poslednja provera: {result.CheckedAt:HH:mm:ss}";
        ShowIcon(TrayIconFactory.CreateCount(result.Count), InvoiceText.Waiting(result.Count));

        if (InvoiceText.ForNotification(result.Notification, result.Count) is { } message)
        {
            _log.Write($"Obaveštenje: {message}");
            ShowToast(message);
        }

        // Tek posle obaveštenja: ako se aplikacija prekine između, bolje da ga ponovi nego da ga izgubi.
        try
        {
            _seenInvoices.Save(result.BaseUrl, result.ItemIds);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Write($"Viđene fakture nisu sačuvane: {ex.Message}");
        }
    }

    private void ShowFailure(PollResult result)
    {
        var problem = result.Status == PollStatus.ServerUnavailable
            ? "Server nije dostupan"
            : "Greška pri proveri";

        // Broj i stranica ostaju od poslednje uspešne provere.
        _statusItem.Text = $"{problem} ({result.CheckedAt:HH:mm:ss})";
        ShowIcon(TrayIconFactory.CreateError(), problem);
        _log.Write($"{problem}: {result.ErrorMessage}");
    }

    private void ShowIcon(Icon icon, string status)
    {
        var previous = _icon.Icon;
        _icon.Icon = icon;
        _icon.Text = $"{Program.AppTitle}: {status}";
        previous?.Dispose();
    }

    // ---------- Obaveštenje i stranica ----------

    private void ShowToast(string message)
    {
        try
        {
            new ToastContentBuilder()
                .AddArgument("url", _targetUrl)
                .AddText(Program.AppTitle)
                .AddText(message)
                .Show();
        }
        catch (Exception ex)
        {
            _log.Write($"Toast nije uspeo, prikazujem balon: {ex.Message}");
            _icon.ShowBalloonTip(8000, Program.AppTitle, message, ToolTipIcon.Info);
        }
    }

    private void OnToastActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        var arguments = ToastArguments.Parse(e.Argument);
        if (arguments.TryGetValue("url", out string? url))
            _ui.Post(_ => OpenPage(url), null);
    }

    private void OpenPage(string? url)
    {
        if (!UrlPolicy.TryCreateSafeBrowserUri(url, out var uri))
            return;

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _log.Write($"Stranica nije otvorena: {ex.Message}");
        }
    }

    // ---------- Podešavanja ----------

    private void OpenSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_settings);
        _settingsWindow.ShowDialog();
        var changed = _settingsWindow.Result;
        _settingsWindow = null;

        if (changed is null)
            return;

        try
        {
            _settingsStore.Save(changed);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("Podešavanja nisu sačuvana: " + ex.Message, Program.AppTitle);
            return;
        }

        if (changed.BaseUrl != _settings.BaseUrl)
            ForgetLastResult();

        _settings = changed;
        _log.Write($"Podešavanja sačuvana, servis {changed.BaseUrl}, interval {changed.IntervalSeconds} s");
        _loop.CheckNow();
    }

    private void ForgetLastResult()
    {
        _targetUrl = string.Empty;
        _openItem.Enabled = false;
        _countItem.Text = "Broj faktura: -";
        _statusItem.Text = "Provera u toku...";
        ShowIcon(TrayIconFactory.CreateUnknown(), "provera u toku");
    }

    // ---------- Windows događaji i izlaz ----------

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            _loop.CheckNow();
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (e.IsAvailable)
            _loop.CheckNow();
    }

    protected override void ExitThreadCore()
    {
        ToastNotificationManagerCompat.OnActivated -= OnToastActivated;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
        _cts.Cancel();
        _icon.Visible = false;
        _icon.Dispose();
        _http.Dispose();
        _log.Write("Aplikacija ugašena");
        base.ExitThreadCore();
    }
}
