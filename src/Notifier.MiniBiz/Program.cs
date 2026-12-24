using Notifier.Core.Logging;
using Notifier.Core.Settings;
using Notifier.MiniBiz.Tray;

namespace Notifier.MiniBiz;

internal static class Program
{
    public const string AppTitle = "MiniBiz Notifier";

    /// <summary>Folder u %AppData% za podešavanja, viđene fakture i log.</summary>
    public const string AppFolder = "MiniBizNotifier";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\MiniBizNotifier", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("MiniBiz Notifier je već pokrenut.", AppTitle);
            return;
        }

        var log = new AppLog(JsonFile.PathInAppData(AppFolder, "minibiz-notifier.log"));

        System.Windows.Forms.Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        System.Windows.Forms.Application.ThreadException += (_, e) =>
            log.Write($"Neobrađena greška: {e.Exception}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            log.Write($"Neobrađena greška: {e.ExceptionObject}");

        System.Windows.Forms.Application.EnableVisualStyles();
        System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);

        // Mora pre petlje provere, da bi se njeni rezultati vraćali na UI nit.
        var ui = new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(ui);

        System.Windows.Forms.Application.Run(new TrayApplicationContext(log, ui));
    }
}
