using System.Windows;

namespace Notifier.Zk.Settings;

public sealed partial class SettingsWindow : Window
{
    public SettingsWindow(AppSettings current)
    {
        InitializeComponent();
        BaseUrlBox.Text = current.BaseUrl;
        IntervalBox.Text = current.IntervalSeconds.ToString();
    }

    public AppSettings? Result { get; private set; }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        int.TryParse(IntervalBox.Text, out var seconds);

        var settings = new AppSettings { BaseUrl = BaseUrlBox.Text.Trim(), IntervalSeconds = seconds };

        if (!SettingsStore.TryValidate(settings, out var errors))
        {
            ErrorText.Text = string.Join(Environment.NewLine, errors);
            return;
        }

        Result = settings;
        DialogResult = true;
    }
}