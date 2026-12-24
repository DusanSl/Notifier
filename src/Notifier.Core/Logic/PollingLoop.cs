namespace Notifier.Core.Logic;

/// <summary>
/// Ponavlja proveru dok se ne otkaže. Interval se meri od kraja prethodne provere, pa se
/// provere ne gomilaju ni kad server ne odgovara.
/// Provera se nastavlja na niti sa koje je pozvan RunAsync: ako je to UI nit, provera sme
/// direktno da menja ikonicu i meni.
/// </summary>
public sealed class PollingLoop
{
    private readonly Func<CancellationToken, Task<bool>> _check;
    private readonly Func<int, TimeSpan> _delay;
    private readonly Action<Exception> _onUnexpectedError;
    private readonly SemaphoreSlim _checkNow = new(0, 1);

    /// <param name="check">Jedna provera; vraća true ako je uspela.</param>
    /// <param name="delay">Vreme čekanja za dati broj uzastopnih neuspeha.</param>
    /// <param name="onUnexpectedError">Izuzetak iz provere ne prekida petlju, nego dolazi ovde.</param>
    public PollingLoop(
        Func<CancellationToken, Task<bool>> check,
        Func<int, TimeSpan> delay,
        Action<Exception> onUnexpectedError)
    {
        _check = check ?? throw new ArgumentNullException(nameof(check));
        _delay = delay ?? throw new ArgumentNullException(nameof(delay));
        _onUnexpectedError = onUnexpectedError ?? throw new ArgumentNullException(nameof(onUnexpectedError));
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var failures = 0;

        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                failures = await TryCheckAsync(cancellationToken) ? 0 : failures + 1;
                await _checkNow.WaitAsync(_delay(failures), cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // redovan izlaz iz aplikacije
        }
    }

    /// <summary>
    /// Prekida čekanje i odmah pokreće sledeću proveru. Sme da se pozove sa bilo koje niti.
    /// </summary>
    public void CheckNow()
    {
        lock (_checkNow)
        {
            if (_checkNow.CurrentCount == 0)
                _checkNow.Release();
        }
    }

    private async Task<bool> TryCheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _check(cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _onUnexpectedError(ex);
            return false;
        }
    }
}
