using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Windows.Forms;
using CommunityToolkit.WinUI.Notifications;
using Microsoft.Win32;
using Notifier.Licence.Api;
using Notifier.Licence.Logging;
using Notifier.Licence.Logic;
using Notifier.Licence.Models;
using Notifier.Licence.Settings;

namespace Notifier.Licence.Tray;

/// <summary>
/// Srce Licence Notifier aplikacije: tray ikonica, meni, polling loop,
/// detekcija novih licenci, notifikacije, podešavanja i ponašanje na greške.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private const string AppTitle = "Licence Notifier";
    private const int MaxItemIds = 10_000;

    private static readonly TimeSpan MorningSummaryStart = new(8, 0, 0);

    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _countItem;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _nextCheckItem;
    private readonly ToolStripMenuItem _muteStatusItem;
    private readonly ToolStripMenuItem _pauseItem;
    private readonly ToolStripMenuItem _historyItem;
    private readonly ToolStripMenuItem _disableNotificationsItem;
    private readonly ToolStripMenuItem _enableNotificationsItem;
    private readonly ToolStripMenuItem _scheduleStatusItem;
    private readonly ToolStripMenuItem _stopScheduleItem;
    private readonly ToolStripMenuItem _serverHelpItem;
    private readonly NotificationHistory _history;
    private readonly HttpClient _httpClient;
    private readonly NotificationApiClient _api;
    private readonly SettingsStore _settingsStore;
    private readonly ChangeDetector _detector = new();
    private readonly DateRolloverWatcher _rollover;
    private readonly AppStateStore _stateStore;
    private readonly MorningSummaryPolicy _morningSummary;
    private readonly System.Windows.Forms.Timer _scheduleTimer;
    private readonly SynchronizationContext _uiContext;
    private readonly SemaphoreSlim _pollLock = new(1, 1);
    private readonly CancellationTokenSource _lifetimeCts = new();
    private readonly object _delayLock = new();
    private readonly Task _loopTask;

    private volatile AppSettings _settings;
    private volatile bool _wakeRequested;
    private volatile bool _paused;
    private Icon? _currentIcon;
    private CancellationTokenSource? _delayCts;
    private int? _lastCount;
    private string _lastTargetUrl = string.Empty;
    private int _consecutiveFailures;
    private TrayIconState _shownIconState;
    private string? _shownIconBadge;
    private bool _iconInitialized;
    private bool _lastPollFailed;
    private DateTimeOffset? _muteUntil;
    private DateTimeOffset? _nextCheckAt;
    private CancellationTokenSource? _scheduleCts;
    private string _scheduleLabel = string.Empty;
    private TimeSpan _scheduleDelay;
    private bool _scheduleRepeat;
    private DateTimeOffset _scheduleEndAt;
    private bool _hasSuccessfulPoll;
    private bool _exiting;
    private bool _disposed;

    public TrayApplicationContext()
    {
        _settingsStore = new SettingsStore(SettingsStore.DefaultPath);
        var loaded = _settingsStore.Load();
        _settings = SettingsStore.TryValidate(loaded, out _)
            ? SettingsStore.Normalize(loaded)
            : new AppSettings();

        // Uskladi Windows auto-start sa sačuvanim podešavanjem (npr. ako se exe pomerio).
        try
        {
            AutoStartManager.SetEnabled(_settings.StartWithWindows);
        }
        catch
        {
            // registry nije kritičan za rad aplikacije
        }

        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        _api = new NotificationApiClient(_httpClient);
        _rollover = new DateRolloverWatcher(() => DateTimeOffset.Now);
        var appDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "LicenceNotifier");
        _history = new NotificationHistory(Path.Combine(appDataDirectory, "history.json"));
        _stateStore = new AppStateStore(Path.Combine(appDataDirectory, "state.json"));
        _morningSummary = new MorningSummaryPolicy(MorningSummaryStart, _stateStore.Load().MorningSummaryShownDate);
        _scheduleTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _scheduleTimer.Tick += (_, _) => UpdateScheduleLabel();

        foreach (var warning in SettingsStore.GetWarnings(_settings))
            AppLog.Write("Upozorenje: " + warning);

        _icon = new NotifyIcon { Visible = true, Text = AppTitle };
        UpdateIcon(null, TrayIconState.Initial);

        _countItem = new ToolStripMenuItem("Broj licenci: -") { Enabled = false };
        _statusItem = new ToolStripMenuItem("Provera nije izvršena") { Enabled = false };
        _nextCheckItem = new ToolStripMenuItem("Sledeća provera: -") { Enabled = false, Image = MenuIcons.Glyph("\uE823") };
        _muteStatusItem = new ToolStripMenuItem("Notifikacije utišane") { Enabled = false, Visible = false, Image = MenuIcons.Glyph("\uE74F") };
        _scheduleStatusItem = new ToolStripMenuItem("Simulacija nove licence") { Enabled = false, Visible = false, Image = MenuIcons.Glyph("\uE823") };
        _serverHelpItem = new ToolStripMenuItem("Server nedostupan: otvori Podešavanja...")
        {
            Visible = false,
            Image = MenuIcons.Glyph("\uE713")
        };
        _serverHelpItem.Click += (_, _) => OpenSettings();

        var refreshItem = new ToolStripMenuItem("Osveži sada") { Image = MenuIcons.Glyph("\uE72C") };
        refreshItem.Click += async (_, _) => await RefreshNowAsync();

        _pauseItem = new ToolStripMenuItem("Pauziraj provere") { Image = MenuIcons.Glyph("\uE769") };
        _pauseItem.Click += (_, _) => TogglePause();

        var testItem = new ToolStripMenuItem("Test notifikacije") { Image = MenuIcons.Glyph("\uE7E7") };
        var test1 = new ToolStripMenuItem("1 notifikacija") { Image = MenuIcons.Glyph("\uE7E7") };
        test1.Click += async (_, _) => await SendTestNotificationsAsync(1);
        var test5 = new ToolStripMenuItem("5 notifikacija") { Image = MenuIcons.Glyph("\uE7E7") };
        test5.Click += async (_, _) => await SendTestNotificationsAsync(5);
        var test10 = new ToolStripMenuItem("10 notifikacija") { Image = MenuIcons.Glyph("\uE7E7") };
        test10.Click += async (_, _) => await SendTestNotificationsAsync(10);
        var testCustom = new ToolStripMenuItem("Prilagođeno...") { Image = MenuIcons.Glyph("\uE70F") };
        testCustom.Click += (_, _) => OpenTestNotificationDialog();
        var testMore = new ToolStripMenuItem("Više...") { Image = MenuIcons.Glyph("\uE712") };
        testMore.Click += (_, _) => OpenScheduleLicenceDialog();
        _stopScheduleItem = new ToolStripMenuItem("Zaustavi zakazano") { Image = MenuIcons.Glyph("\uE71A"), Enabled = false };
        _stopScheduleItem.Click += (_, _) => StopLicenceSimulation();
        testItem.DropDownItems.AddRange(new ToolStripItem[]
        {
            test1,
            test5,
            test10,
            new ToolStripSeparator(),
            testCustom,
            new ToolStripSeparator(),
            testMore,
            _stopScheduleItem
        });

        var openItem = new ToolStripMenuItem("Otvori stranicu licenci") { Image = MenuIcons.Glyph("\uE774") };
        openItem.Click += (_, _) => OpenUrl(_lastTargetUrl);

        _historyItem = new ToolStripMenuItem("Notifikacije (0)") { Image = MenuIcons.Glyph("\uE7E7") };
        RebuildHistoryMenu();

        var muteMenu = new ToolStripMenuItem("Utišaj notifikacije") { Image = MenuIcons.Glyph("\uE74F") };

        var mute15m = new ToolStripMenuItem("15 minuta") { Image = MenuIcons.Glyph("\uE823") };
        mute15m.Click += (_, _) => Mute(TimeSpan.FromMinutes(15));
        var mute30m = new ToolStripMenuItem("30 minuta") { Image = MenuIcons.Glyph("\uE823") };
        mute30m.Click += (_, _) => Mute(TimeSpan.FromMinutes(30));
        var mute1h = new ToolStripMenuItem("1 sat") { Image = MenuIcons.Glyph("\uE823") };
        mute1h.Click += (_, _) => Mute(TimeSpan.FromHours(1));
        var mute2h = new ToolStripMenuItem("2 sata") { Image = MenuIcons.Glyph("\uE823") };
        mute2h.Click += (_, _) => Mute(TimeSpan.FromHours(2));
        var mute4h = new ToolStripMenuItem("4 sata") { Image = MenuIcons.Glyph("\uE823") };
        mute4h.Click += (_, _) => Mute(TimeSpan.FromHours(4));
        var mute8h = new ToolStripMenuItem("8 sati") { Image = MenuIcons.Glyph("\uE823") };
        mute8h.Click += (_, _) => Mute(TimeSpan.FromHours(8));
        var muteCustom = new ToolStripMenuItem("Prilagođeno...") { Image = MenuIcons.Glyph("\uE70F") };
        muteCustom.Click += (_, _) => OpenMuteDialog();
        _disableNotificationsItem = new ToolStripMenuItem("Isključi notifikacije (trajno)") { Image = MenuIcons.Glyph("\uE74F") };
        _disableNotificationsItem.Click += (_, _) => DisableNotificationsPermanently();
        _enableNotificationsItem = new ToolStripMenuItem("Uključi notifikacije (trajno)") { Image = MenuIcons.Glyph("\uE767") };
        _enableNotificationsItem.Click += (_, _) => EnableNotifications();

        muteMenu.DropDownItems.AddRange(new ToolStripItem[]
        {
            mute15m,
            mute30m,
            mute1h,
            mute2h,
            mute4h,
            mute8h,
            new ToolStripSeparator(),
            muteCustom,
            new ToolStripSeparator(),
            _disableNotificationsItem,
            _enableNotificationsItem
        });

        var settingsItem = new ToolStripMenuItem("Podešavanja...") { Image = MenuIcons.Glyph("\uE713") };
        settingsItem.Click += (_, _) => OpenSettings();

        var openLogItem = new ToolStripMenuItem("Otvori log") { Image = MenuIcons.Glyph("\uE8A5") };
        openLogItem.Click += (_, _) => OpenLog();

        var aboutItem = new ToolStripMenuItem("O aplikaciji...") { Image = MenuIcons.Glyph("\uE946") };
        aboutItem.Click += (_, _) => new AboutWindow().ShowDialog();

        var exitItem = new ToolStripMenuItem("Izlaz") { Image = MenuIcons.Glyph("\uE8BB") };
        exitItem.Click += (_, _) => ExitApplication();

        _menu = new ContextMenuStrip();
        var titleItem = new ToolStripMenuItem(AppTitle)
        {
            Enabled = false,
            Font = new Font(_menu.Font, FontStyle.Bold)
        };
        _menu.Items.AddRange(new ToolStripItem[]
        {
            titleItem,
            new ToolStripSeparator(),
            _countItem,
            _statusItem,
            _nextCheckItem,
            _muteStatusItem,
            _scheduleStatusItem,
            _serverHelpItem,
            new ToolStripSeparator(),
            refreshItem,
            _pauseItem,
            testItem,
            new ToolStripSeparator(),
            openItem,
            _historyItem,
            muteMenu,
            settingsItem,
            openLogItem,
            aboutItem,
            new ToolStripSeparator(),
            exitItem
        });

        _icon.ContextMenuStrip = _menu;
        _icon.BalloonTipClicked += (_, _) => OpenUrl(_lastTargetUrl);
        _icon.DoubleClick += (_, _) => OpenUrl(_lastTargetUrl);

        // Windows toast notifikacije: klik aktivira aplikaciju i otvara targetUrl.
        ToastNotificationManagerCompat.OnActivated += OnToastActivated;

        // Posle sleep/resume i vraćanja mreže ne čekamo interval, odmah proveravamo.
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        NetworkChange.NetworkAvailabilityChanged += OnNetworkAvailabilityChanged;

        if (!_settings.NotificationsEnabled)
            ClearWindowsToastHistory();

        UpdateMuteUi();
        UpdateScheduleUi();
        AppLog.Write("Aplikacija pokrenuta");
        _loopTask = Task.Run(() => PollingLoopAsync(_lifetimeCts.Token));
    }

    // ---------- Polling ----------

    private async Task PollingLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (_paused)
            {
                // Pauzirano: čekamo dok se ne otpauzira (ili ne izađe).
                SetNextCheck(null);
                var pauseCts = CancellationTokenSource.CreateLinkedTokenSource(token);
                lock (_delayLock)
                    _delayCts = pauseCts;

                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, pauseCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    // otpauzirano
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                finally
                {
                    lock (_delayLock)
                    {
                        if (ReferenceEquals(_delayCts, pauseCts))
                            _delayCts = null;
                    }
                    pauseCts.Dispose();
                }
                continue;
            }

            _wakeRequested = false;
            SetNextCheck(null);
            PollResult? result = null;

            try
            {
                result = await RefreshAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                break;
            }
            catch
            {
                // RefreshAsync već hvata greške; ovo je samo zaštita za loop.
            }

            if (result is not null)
            {
                if (result.IsSuccess)
                    _consecutiveFailures = 0;
                else
                    _consecutiveFailures = Math.Min(_consecutiveFailures + 1, 3);
            }

            if (token.IsCancellationRequested)
                break;

            if (_paused || _wakeRequested)
                continue;

            var delay = ComputeDelay();
            SetNextCheck(DateTimeOffset.Now + delay);

            var delayCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            lock (_delayLock)
                _delayCts = delayCts;

            try
            {
                await Task.Delay(delay, delayCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                // podešavanja / resume / mreža / pauza → odmah obraduj stanje
            }
            catch (OperationCanceledException)
            {
                // zaustavljanje
            }
            finally
            {
                lock (_delayLock)
                {
                    if (ReferenceEquals(_delayCts, delayCts))
                        _delayCts = null;
                }
                delayCts.Dispose();
            }
        }
    }

    /// <summary>
    /// Interval iz podešavanja, sa backoff-om kad server nije dostupan i ±10% jitter-a.
    /// </summary>
    private TimeSpan ComputeDelay()
    {
        var baseInterval = Math.Clamp(
            _settings.IntervalSeconds,
            SettingsStore.MinIntervalSeconds,
            SettingsStore.MaxIntervalSeconds);

        var backoffFactor = _consecutiveFailures switch
        {
            <= 0 => 1,
            1 => 2,
            2 => 4,
            _ => 8
        };

        var jitter = 0.9 + Random.Shared.NextDouble() * 0.2;
        var seconds = Math.Clamp(
            baseInterval * backoffFactor * jitter,
            SettingsStore.MinIntervalSeconds,
            SettingsStore.MaxIntervalSeconds);

        return TimeSpan.FromSeconds(seconds);
    }

    private void SetNextCheck(DateTimeOffset? next)
    {
        _uiContext.Post(_ =>
        {
            _nextCheckAt = next;
            UpdateNextCheckText();
        }, null);
    }

    private void UpdateNextCheckText()
    {
        if (_paused)
            _nextCheckItem.Text = "Sledeća provera: pauzirano";
        else if (_nextCheckAt is { } next)
            _nextCheckItem.Text = $"Sledeća provera: {next:HH:mm:ss}";
        else
            _nextCheckItem.Text = "Sledeća provera: -";
    }

    private async Task RefreshNowAsync()
    {
        try
        {
            var result = await RefreshAsync(_lifetimeCts.Token);
            if (result.IsSuccess)
                _consecutiveFailures = 0;
        }
        catch (OperationCanceledException)
        {
            // zanemari
        }
    }

    private async Task<PollResult> RefreshAsync(CancellationToken cancellationToken)
    {
        await _pollLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Novi dan (ponoć): prva provera novog dana je tihi baseline (bez notifikacije).
            if (_rollover.HasDateChanged())
                _detector.Reset();

            var settings = _settings;
            var checkedAt = DateTimeOffset.Now;
            PollResult result;

            try
            {
                var payload = await _api
                    .GetLicenceNotificationsAsync(settings.BaseUrl, cancellationToken)
                    .ConfigureAwait(false);

                // Ako su podešavanja promenjena dok je zahtev bio u toku, ignoriši zastareo odgovor.
                if (!ReferenceEquals(settings, _settings))
                    return Fail(PollStatus.Error, "Podešavanja su promenjena u toku provere.", checkedAt);

                var ids = payload.ItemIds ?? Array.Empty<long>();

                if (payload.Count < 0)
                    throw new InvalidDataException("Server je vratio negativan count.");
                if (ids.Count > MaxItemIds)
                    throw new InvalidDataException("Server je vratio previše itemIds.");
                if (ids.Count == 0 && payload.Count > 0)
                    throw new InvalidDataException("Server je vratio count > 0 bez itemIds.");

                if (payload.Count != ids.Count)
                    AppLog.Write($"Upozorenje: count={payload.Count} se ne poklapa sa brojem itemIds={ids.Count}.");

                var newIds = _detector.Process(ids);

                result = new PollResult
                {
                    Status = PollStatus.Ok,
                    Count = payload.Count,
                    NewItemIds = newIds,
                    TargetUrl = payload.TargetUrl ?? string.Empty,
                    CheckedAt = checkedAt
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                // HttpClient timeout
                result = Fail(PollStatus.ServerUnavailable, "Isteklo je vreme za odgovor servera.", checkedAt);
            }
            catch (HttpRequestException ex)
            {
                result = Fail(PollStatus.ServerUnavailable, ex.Message, checkedAt);
            }
            catch (NotificationApiException ex)
            {
                var unavailable = (int)ex.StatusCode >= 500
                                  || ex.StatusCode == HttpStatusCode.RequestTimeout
                                  || (int)ex.StatusCode == 429;

                result = Fail(unavailable ? PollStatus.ServerUnavailable : PollStatus.Error, ex.Message, checkedAt);
            }
            catch (Exception ex)
            {
                // neispravan JSON, prevelik odgovor, nekonzistentan payload, nevalidan URL i sl.
                result = Fail(PollStatus.Error, ex.Message, checkedAt);
            }

            _uiContext.Post(_ => HandlePollResult(result), null);
            return result;
        }
        finally
        {
            _pollLock.Release();
        }
    }

    private static PollResult Fail(PollStatus status, string message, DateTimeOffset checkedAt)
    {
        return new PollResult
        {
            Status = status,
            CheckedAt = checkedAt,
            ErrorMessage = message
        };
    }

    // ---------- UI (uvek na UI thread-u) ----------

    private void HandlePollResult(PollResult result)
    {
        if (_exiting)
            return;

        if (result.IsSuccess)
        {
            _lastPollFailed = false;
            _hasSuccessfulPoll = true;
            _serverHelpItem.Visible = false;
            _lastCount = result.Count;
            if (!string.IsNullOrWhiteSpace(result.TargetUrl))
                _lastTargetUrl = result.TargetUrl;

            _countItem.Text = $"Broj licenci: {result.Count}";
            _statusItem.Text = _paused
                ? $"Pauzirano · poslednja provera: {result.CheckedAt:HH:mm:ss}"
                : $"Poslednja provera: {result.CheckedAt:HH:mm:ss}";
            UpdateIconCurrent();
            _icon.Text = Truncate($"{AppTitle}: {result.Count} (ističe danas)", 63);

            AppLog.Write($"OK count={result.Count} new={result.NewCount}");

            var now = DateTimeOffset.Now;
            if (_muteUntil is { } until && until <= now)
                _muteUntil = null;
            UpdateMuteUi();
            var muted = _muteUntil is not null;

            if (result.NewCount > 0)
            {
                if (!muted)
                {
                    var shown = ShowToast(
                        AppTitle,
                        $"Novih licenci kojima danas ističe važnost: {result.NewCount} (ukupno {result.Count}).",
                        result.TargetUrl);
                    if (shown && _settings.MorningSummaryEnabled && _morningSummary.IsAfterStart(now))
                        MarkMorningSummaryShown(now);
                }
            }
            else
            {
                MaybeShowMorningSummary(result.Count, now, muted);
            }
        }
        else
        {
            _lastPollFailed = true;
            if (!_hasSuccessfulPoll)
                _serverHelpItem.Visible = true;

            _statusItem.Text = result.Status == PollStatus.ServerUnavailable
                ? $"Server nedostupan ({result.CheckedAt:HH:mm:ss})"
                : $"Greška ({result.CheckedAt:HH:mm:ss})";

            UpdateIconCurrent();
            _icon.Text = Truncate(
                AppTitle + (result.Status == PollStatus.ServerUnavailable
                    ? ": server nedostupan"
                    : ": greška"),
                63);

            AppLog.Write($"{result.Status} error={result.ErrorMessage}");
        }
    }

    // ---------- Jutarnji pregled ----------

    private void MaybeShowMorningSummary(int count, DateTimeOffset now, bool muted)
    {
        if (!_settings.MorningSummaryEnabled)
            return;

        if (!_morningSummary.ShouldShow(now, muted))
            return;

        var shown = ShowToast(AppTitle, $"Jutarnji pregled: danas ističe licenci: {count}.", _lastTargetUrl);
        if (shown)
        {
            MarkMorningSummaryShown(now);
            AppLog.Write($"Jutarnji pregled prikazan count={count}");
        }
    }

    private void MarkMorningSummaryShown(DateTimeOffset now)
    {
        _morningSummary.MarkShown(now);
        _stateStore.Save(new AppState { MorningSummaryShownDate = _morningSummary.ShownDate });
    }

    // ---------- Meni akcije ----------

    private async Task SendTestNotificationsAsync(int count)
    {
        if (!_settings.NotificationsEnabled)
        {
            AppLog.Write("Test notifikacije preskočen: notifikacije su isključene");
            MessageBox.Show(
                "Notifikacije su isključene u Podešavanjima (Prikazuj notifikacije).",
                AppTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        AppLog.Write($"Test notifikacije: saljem {count}");

        for (var i = 1; i <= count; i++)
        {
            var message = count == 1
                ? "Test notifikacija: sve radi."
                : $"Test notifikacija {i}/{count}: sve radi.";
            var tag = "test-" + Guid.NewGuid().ToString("N")[..8];
            ShowToast(AppTitle, message, _lastTargetUrl, tag);
            AppLog.Write($"Test notifikacija {i}/{count}");

            if (i < count)
                await Task.Delay(300);
        }
    }

    private async void OpenTestNotificationDialog()
    {
        var dialog = new TestNotificationDialog();
        if (dialog.ShowDialog() == true && dialog.Count is int count)
            await SendTestNotificationsAsync(count);
    }

    private void OpenScheduleLicenceDialog()
    {
        var dialog = new ScheduleLicenceDialog();
        if (dialog.ShowDialog() == true && dialog.Delay is { } delay)
            StartLicenceSimulation(delay, dialog.Repeat);
    }

    private void StartLicenceSimulation(TimeSpan delay, bool repeat)
    {
        if (!IsLoopbackBaseUrl(_settings.BaseUrl))
        {
            MessageBox.Show(
                "Zakazivanje nove licence radi samo sa lokalnim mock serverom (BaseUrl mora biti localhost).",
                AppTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        StopLicenceSimulation();

        var cts = new CancellationTokenSource();
        _scheduleCts = cts;
        _scheduleDelay = delay;
        _scheduleRepeat = repeat;
        _scheduleEndAt = DateTimeOffset.Now + delay;
        _scheduleTimer.Start();
        UpdateScheduleLabel();
        UpdateScheduleUi();

        var baseUrl = _settings.BaseUrl;
        AppLog.Write($"Zakazana nova licenca za {FormatDelay(delay)} (ponavljanje={repeat})");
        _ = RunLicenceSimulationAsync(baseUrl, delay, repeat, cts);
    }

    private async Task RunLicenceSimulationAsync(
        string baseUrl,
        TimeSpan delay,
        bool repeat,
        CancellationTokenSource cts)
    {
        try
        {
            do
            {
                await Task.Delay(delay, cts.Token).ConfigureAwait(false);

                if (!await TryAddLicenceToMockAsync(baseUrl, cts.Token).ConfigureAwait(false))
                {
                    AppLog.Write("Simulacija nove licence: mock nije dostupan, prekidam.");
                    break;
                }

                await RefreshAsync(cts.Token).ConfigureAwait(false);
            }
            while (repeat && !cts.Token.IsCancellationRequested);
        }
        catch (OperationCanceledException)
        {
            // zaustavljeno
        }
        catch (Exception ex)
        {
            AppLog.Write($"Simulacija nove licence greska: {ex.Message}");
        }
        finally
        {
            cts.Dispose();
            _uiContext.Post(_ =>
            {
                if (ReferenceEquals(_scheduleCts, cts))
                {
                    _scheduleCts = null;
                    _scheduleTimer.Stop();
                    UpdateScheduleUi();
                }
            }, null);
        }
    }

    private async Task<bool> TryAddLicenceToMockAsync(string baseUrl, CancellationToken cancellationToken)
    {
        try
        {
            var url = baseUrl.TrimEnd('/') + "/dev/licence/add";
            using var response = await _httpClient
                .PostAsync(url, content: null, cancellationToken)
                .ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }

    private void StopLicenceSimulation()
    {
        var cts = _scheduleCts;
        if (cts is null)
            return;

        _scheduleCts = null;
        _scheduleTimer.Stop();
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // već završena
        }

        UpdateScheduleUi();
        AppLog.Write("Simulacija nove licence zaustavljena");
    }

    private void UpdateScheduleUi()
    {
        var active = _scheduleCts is not null;
        _stopScheduleItem.Enabled = active;
        _scheduleStatusItem.Visible = active;
        if (active && !string.IsNullOrWhiteSpace(_scheduleLabel))
            _scheduleStatusItem.Text = _scheduleLabel;
    }

    private void UpdateScheduleLabel()
    {
        if (_scheduleCts is null)
        {
            _scheduleTimer.Stop();
            return;
        }

        if (_scheduleRepeat)
        {
            _scheduleLabel = $"Nova licenca: ponavlja se svakih {FormatDelay(_scheduleDelay)}";
        }
        else
        {
            var remaining = _scheduleEndAt - DateTimeOffset.Now;
            if (remaining < TimeSpan.Zero)
                remaining = TimeSpan.Zero;
            _scheduleLabel = $"Nova licenca za {FormatCountdown(remaining)}";
        }

        _scheduleStatusItem.Text = _scheduleLabel;
    }

    private static string FormatCountdown(TimeSpan time)
    {
        return time.TotalHours >= 1
            ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
            : $"{time.Minutes:00}:{time.Seconds:00}";
    }

    private static bool IsLoopbackBaseUrl(string baseUrl)
    {
        return Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) && uri.IsLoopback;
    }

    private static string FormatDelay(TimeSpan delay)
    {
        if (delay.TotalHours >= 1)
            return $"{(int)delay.TotalHours} h {delay.Minutes} min {delay.Seconds} s";
        if (delay.TotalMinutes >= 1)
            return $"{delay.Minutes} min {delay.Seconds} s";
        return $"{delay.Seconds} s";
    }

    /// <summary>
    /// Prava Windows toast notifikacija; ako iz nekog razloga ne uspe, fallback je balloon.
    /// </summary>
    private bool ShowToast(string title, string message, string targetUrl, string? tag = null)
    {
        if (!_settings.NotificationsEnabled)
        {
            AppLog.Write($"Notifikacije su isključene, preskočen toast: {message}");
            return false;
        }

        try
        {
            var builder = new ToastContentBuilder()
                .AddArgument("action", "open")
                .AddArgument("url", targetUrl ?? string.Empty)
                .AddText(title)
                .AddText(message);

            if (!_settings.SoundEnabled)
                builder.AddAudio(new ToastAudio { Silent = true });

            if (tag is null)
            {
                builder.Show();
            }
            else
            {
                builder.Show(toast =>
                {
                    toast.Tag = tag;
                    toast.Group = "licencetest";
                });
            }

            AppLog.Write($"Toast prikazan: {message}");
        }
        catch (Exception ex)
        {
            AppLog.Write($"Toast greska: {ex.Message}");
            _icon.ShowBalloonTip(8000, title, message, ToolTipIcon.Info);
        }

        AddNotificationToHistory(title, message, string.IsNullOrWhiteSpace(targetUrl) ? _lastTargetUrl : targetUrl);
        return true;
    }

    private void ClearWindowsToastHistory()
    {
        try
        {
            ToastNotificationManagerCompat.History.Clear();
            AppLog.Write("Windows notifikacije su obrisane.");
        }
        catch (Exception ex)
        {
            AppLog.Write($"Brisanje Windows notifikacija nije uspelo: {ex.Message}");
        }
    }

    private void AddNotificationToHistory(string title, string message, string targetUrl)
    {
        _history.Add(new NotificationHistoryEntry(DateTimeOffset.Now, title, message, targetUrl));
        RebuildHistoryMenu();
    }

    private void RebuildHistoryMenu()
    {
        _historyItem.DropDownItems.Clear();
        _historyItem.Text = $"Notifikacije ({_history.Entries.Count})";

        if (_history.Entries.Count == 0)
        {
            _historyItem.DropDownItems.Add(new ToolStripMenuItem("Još nema notifikacija") { Enabled = false });
            return;
        }

        foreach (var entry in _history.Entries)
        {
            var text = entry.Message.Length > 70
                ? entry.Message[..67] + "..."
                : entry.Message;
            var item = new ToolStripMenuItem($"{entry.Time:HH:mm:ss}  {text}")
            {
                Image = MenuIcons.Glyph("\uE7E7")
            };
            var targetUrl = entry.TargetUrl;
            item.ToolTipText = string.IsNullOrWhiteSpace(entry.TargetUrl) ? null : entry.TargetUrl;
            item.Click += (_, _) => OpenUrl(string.IsNullOrWhiteSpace(targetUrl) ? _lastTargetUrl : targetUrl);
            _historyItem.DropDownItems.Add(item);
        }

        _historyItem.DropDownItems.Add(new ToolStripSeparator());
        var clearItem = new ToolStripMenuItem("Očisti istoriju") { Image = MenuIcons.Glyph("\uE74D") };
        clearItem.Click += (_, _) =>
        {
            _history.Clear();
            RebuildHistoryMenu();
        };
        _historyItem.DropDownItems.Add(clearItem);
    }

    private void OnToastActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        try
        {
            var args = ToastArguments.Parse(e.Argument);
            if (args.TryGetValue("url", out string? url) && !string.IsNullOrWhiteSpace(url))
            {
                AppLog.Write($"Toast kliknut: {url}");
                OpenUrl(url);
            }
            else
            {
                OpenUrl(_lastTargetUrl);
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"Toast aktivacija greska: {ex.Message}");
        }
    }

    private void TogglePause()
    {
        _paused = !_paused;
        _pauseItem.Checked = _paused;
        _pauseItem.Text = _paused ? "Nastavi provere" : "Pauziraj provere";
        _pauseItem.Image = MenuIcons.Glyph(_paused ? "\uE768" : "\uE769");

        if (_paused)
        {
            _statusItem.Text = "Provere pauzirane";
            _icon.Text = Truncate($"{AppTitle}: pauzirano", 63);
            AppLog.Write("Provere pauzirane");
            UpdateIconCurrent();
            UpdateNextCheckText();
            WakePollingLoop();
        }
        else
        {
            _icon.Text = _lastCount is int count
                ? Truncate($"{AppTitle}: {count} (ističe danas)", 63)
                : Truncate($"{AppTitle}: provera...", 63);
            AppLog.Write("Provere nastavljene");
            UpdateIconCurrent();
            RequestImmediateRefresh();
        }
    }

    private void Mute(TimeSpan duration)
    {
        _muteUntil = DateTimeOffset.Now + duration;
        AppLog.Write($"Notifikacije utišane do {FormatMuteUntil(_muteUntil.Value)}");
        UpdateMuteUi();
    }

    private void OpenMuteDialog()
    {
        var dialog = new MuteDialog();
        if (dialog.ShowDialog() == true && dialog.Result is { } duration)
            Mute(duration);
    }

    private void DisableNotificationsPermanently()
    {
        if (!_settings.NotificationsEnabled)
            return;

        if (!TrySaveNotificationsEnabled(false))
            return;

        _muteUntil = null;
        AppLog.Write("Notifikacije trajno isključene");
        ClearWindowsToastHistory();
        UpdateMuteUi();
    }

    private void EnableNotifications()
    {
        var changed = false;

        if (!_settings.NotificationsEnabled)
        {
            if (!TrySaveNotificationsEnabled(true))
                return;
            AppLog.Write("Notifikacije trajno uključene");
            changed = true;
        }

        if (_muteUntil is not null)
        {
            _muteUntil = null;
            AppLog.Write("Notifikacije ponovo uključene");
            changed = true;
        }

        if (changed)
            UpdateMuteUi();
    }

    private bool TrySaveNotificationsEnabled(bool enabled)
    {
        var updated = new AppSettings
        {
            BaseUrl = _settings.BaseUrl,
            IntervalSeconds = _settings.IntervalSeconds,
            StartWithWindows = _settings.StartWithWindows,
            MorningSummaryEnabled = _settings.MorningSummaryEnabled,
            NotificationsEnabled = enabled
        };

        try
        {
            _settingsStore.Save(updated);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Greska pri cuvanju podesavanja: {ex.Message}");
            MessageBox.Show(
                "Greška pri čuvanju podešavanja: " + ex.Message,
                AppTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return false;
        }

        _settings = updated;
        return true;
    }

    private void UpdateMuteUi()
    {
        var now = DateTimeOffset.Now;
        var permanentlyOff = !_settings.NotificationsEnabled;
        var muted = _muteUntil is { } until && until > now;

        if (!muted)
            _muteUntil = null;

        if (permanentlyOff)
        {
            _muteStatusItem.Visible = true;
            _muteStatusItem.Text = "Notifikacije trajno isključene";
        }
        else if (muted)
        {
            _muteStatusItem.Visible = true;
            _muteStatusItem.Text = $"Notifikacije utišane do {FormatMuteUntil(_muteUntil!.Value)}";
        }
        else
        {
            _muteStatusItem.Visible = false;
        }

        _disableNotificationsItem.Enabled = !permanentlyOff;
        _enableNotificationsItem.Enabled = permanentlyOff || muted;
    }

    private static string FormatMuteUntil(DateTimeOffset until)
    {
        return until.Date == DateTimeOffset.Now.Date
            ? until.ToString("HH:mm")
            : until.ToString("dd.MM. HH:mm");
    }

    private void OpenSettings()
    {
        var window = new SettingsWindow(_settings);
        if (window.ShowDialog() != true || window.Result is null)
            return;

        var previousBaseUrl = _settings.BaseUrl;

        try
        {
            _settingsStore.Save(window.Result);
            _settings = window.Result;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Greška pri čuvanju podešavanja: " + ex.Message,
                AppTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        try
        {
            AutoStartManager.SetEnabled(window.Result.StartWithWindows);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Podešavanja su sačuvana, ali auto-start nije mogao da se upiše: " + ex.Message,
                AppTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        AppLog.Write(
            $"Podešavanja sačuvana interval={window.Result.IntervalSeconds} " +
            $"autoStart={window.Result.StartWithWindows} morningSummary={window.Result.MorningSummaryEnabled} " +
            $"notifications={window.Result.NotificationsEnabled} sound={window.Result.SoundEnabled}");

        foreach (var warning in SettingsStore.GetWarnings(window.Result))
            AppLog.Write("Upozorenje: " + warning);

        if (!string.Equals(previousBaseUrl, window.Result.BaseUrl, StringComparison.OrdinalIgnoreCase))
        {
            _hasSuccessfulPoll = false;
            _serverHelpItem.Visible = false;
        }

        if (!window.Result.NotificationsEnabled)
            ClearWindowsToastHistory();

        UpdateMuteUi();
        RequestImmediateRefresh();
    }

    private void OpenLog()
    {
        try
        {
            AppLog.EnsureExists();
            Process.Start(new ProcessStartInfo(AppLog.FilePath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Ne mogu da otvorim log: " + ex.Message,
                AppTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void RequestImmediateRefresh()
    {
        _wakeRequested = true;
        WakePollingLoop();
    }

    private void WakePollingLoop()
    {
        lock (_delayLock)
        {
            try
            {
                _delayCts?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // loop je upravo završava sa čekanjem
            }
        }
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            RequestImmediateRefresh();
    }

    private void OnNetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
    {
        if (e.IsAvailable)
            RequestImmediateRefresh();
    }

    private async void ExitApplication()
    {
        if (_exiting)
            return;

        _exiting = true;
        _icon.Visible = false;
        StopLicenceSimulation();
        _lifetimeCts.Cancel();
        WakePollingLoop();

        try
        {
            // Sačekaj loop (i in-flight HTTP) najviše 2 sekunde, pa izađi.
            await Task.WhenAny(_loopTask, Task.Delay(TimeSpan.FromSeconds(2)));
        }
        catch
        {
            // zanemari pri izlasku
        }

        ExitThread();
    }

    // ---------- Ikona ----------

    private void UpdateIconCurrent()
    {
        var state = TrayIconArtwork.ResolveState(_lastCount, _paused, _lastPollFailed);
        UpdateIcon(_lastCount, state);
    }

    /// <summary>
    /// Ikonica se crta samo kada se promeni ono što je zaista nacrtano:
    /// eksplicitno stanje i tekst badge-a. Zato npr. 100 → 101 ne crta ponovo
    /// ikonicu jer su oba prikaza "99+".
    /// </summary>
    private void UpdateIcon(int? count, TrayIconState state)
    {
        var badge = TrayIconArtwork.GetBadgeText(state, count);
        if (_iconInitialized && _shownIconState == state && _shownIconBadge == badge)
            return;

        var icon = TrayIconFactory.Create(count, state);
        var old = _currentIcon;
        _currentIcon = icon;
        _icon.Icon = icon;
        old?.Dispose();
        _shownIconState = state;
        _shownIconBadge = badge;
        _iconInitialized = true;
    }

    private static void OpenUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return;

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return;

        if (uri.Scheme == Uri.UriSchemeHttp && !uri.IsLoopback)
            AppLog.Write($"Upozorenje: otvaram nešifrovan HTTP URL (host: {uri.Host}).");

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch
        {
            // otvaranje browsera nije kritično
        }
    }

    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            ToastNotificationManagerCompat.OnActivated -= OnToastActivated;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            NetworkChange.NetworkAvailabilityChanged -= OnNetworkAvailabilityChanged;
            _scheduleTimer.Stop();
            _scheduleTimer.Dispose();
            _icon.Visible = false;
            _icon.Dispose();
            _menu.Dispose();
            _currentIcon?.Dispose();
            _httpClient.Dispose();
        }

        base.Dispose(disposing);
    }
}
