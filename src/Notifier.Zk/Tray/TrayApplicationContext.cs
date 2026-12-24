using System.Diagnostics;
using System.Net.Http;
using CommunityToolkit.WinUI.Notifications;
using Notifier.Zk.Api;
using Notifier.Zk.Logic;
using Notifier.Zk.Models;
using Notifier.Zk.Settings;
using System.IO;

namespace Notifier.Zk.Tray;

public sealed class TrayApplicationContext : ApplicationContext
{
    private const string EndpointPath = "/api/notifications/zk";
    private const string AppTitle = "ZK Notifier";

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly CancellationTokenSource _cts = new();
    private readonly PollService _pollService;
    private readonly SettingsStore _store = new(SettingsStore.DefaultPath);
    private AppSettings _settings;
    private SettingsWindow? _settingsWindow;
    private readonly NotifyIcon _icon;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly ToolStripMenuItem _countItem = new("Broj zadataka: -") { Enabled = false };
    private readonly ToolStripMenuItem _checkedItem = new("Poslednja provera: -") { Enabled = false };
    private readonly ToolStripMenuItem _openItem = new("Otvori ZK") { Enabled = false };
    private string _targetUrl = string.Empty;

    public TrayApplicationContext()
    {
        _settings = _store.Load();
        _pollService = new PollService(new NotificationApiClient(_http, EndpointPath), () => DateTimeOffset.Now);

        _openItem.Click += (_, _) => OpenUrl(_targetUrl);

        var menu = new ContextMenuStrip();
        menu.Items.Add(_countItem);
        menu.Items.Add(_checkedItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Proveri sada", null, async (_, _) => await CheckAsync());
        menu.Items.Add(_openItem);
        menu.Items.Add("Podešavanja", null, (_, _) => OpenSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Izlaz", null, (_, _) => ExitThread());

        _icon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = AppTitle,
            ContextMenuStrip = menu,
            Visible = true
        };
        _icon.BalloonTipClicked += (_, _) => OpenUrl(_targetUrl);

        ToastNotificationManagerCompat.OnActivated += OnToastActivated;

        _timer = new System.Windows.Forms.Timer { Interval = _settings.IntervalSeconds * 1000 };
        _timer.Tick += async (_, _) => await CheckAsync();
        _timer.Start();

        _ = CheckAsync();
    }

    private void OpenSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_settings);
        var saved = _settingsWindow.ShowDialog() == true;
        var result = _settingsWindow.Result;
        _settingsWindow = null;

        if (!saved)
            return;

        try
        {
            _store.Save(result!);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("Podešavanja nisu sačuvana: " + ex.Message, AppTitle);
            return;
        }

        _settings = _store.Load();
        _timer.Interval = _settings.IntervalSeconds * 1000;
        _ = CheckAsync();
    }

    private async Task CheckAsync()
    {
        try
        {
            var result = await _pollService.CheckAsync(_settings.BaseUrl, _cts.Token);
            ShowResult(result);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void ShowResult(PollResult result)
    {
        var time = result.CheckedAt.ToString("HH:mm:ss");

        if (result.Status == PollStatus.Ok)
        {
            _targetUrl = result.TargetUrl;
            _openItem.Enabled = true;
            _countItem.Text = $"Broj zadataka: {result.Count}";
            _checkedItem.Text = $"Poslednja provera: {time}";
            _icon.Text = $"{AppTitle}: zadataka danas {result.Count}";

            var message = NotificationText.For(result.Notification);
            if (message is not null)
                ShowToast(message, result.TargetUrl);
            return;
        }

        var problem = result.Status == PollStatus.ServerUnavailable
            ? "Server nije dostupan"
            : "Greška pri proveri";
        _checkedItem.Text = $"{problem} ({time})";
        _icon.Text = $"{AppTitle}: {problem}";
    }

    private void ShowToast(string message, string url)
    {
        try
        {
            new ToastContentBuilder()
                .AddArgument("url", url)
                .AddText(AppTitle)
                .AddText(message)
                .Show();
        }
        catch (Exception)
        {
            _icon.ShowBalloonTip(8000, AppTitle, message, ToolTipIcon.Info);
        }
    }

    private void OnToastActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        var args = ToastArguments.Parse(e.Argument);
        if (args.TryGetValue("url", out string? url))
            OpenUrl(url);
    }

    private static void OpenUrl(string? url)
    {
        if (UrlPolicy.TryCreateSafeBrowserUri(url, out var uri))
            Process.Start(new ProcessStartInfo(uri!.AbsoluteUri) { UseShellExecute = true });
    }

    protected override void ExitThreadCore()
    {
        ToastNotificationManagerCompat.OnActivated -= OnToastActivated;
        _cts.Cancel();
        _timer.Dispose();
        _icon.Visible = false;
        _icon.Dispose();
        _http.Dispose();
        base.ExitThreadCore();
    }
}