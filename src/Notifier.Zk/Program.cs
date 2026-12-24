using Notifier.Zk.Tray;

namespace Notifier.Zk;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\ZkNotifier", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("ZK Notifier je već pokrenut.", "ZK Notifier");
            return;
        }

        System.Windows.Forms.Application.EnableVisualStyles();
        System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
        System.Windows.Forms.Application.Run(new TrayApplicationContext());
    }
}