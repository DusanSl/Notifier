using System.Globalization;
using System.Windows;
using Notifier.Core.Settings;

namespace Notifier.MiniBiz.Settings;

public sealed partial class SettingsWindow : Window
{
    public SettingsWindow(NotifierSettings current)
    {
        InitializeComponent();
        BaseUrlBox.Text = current.BaseUrl;
        IntervalBox.Text = current.IntervalSeconds.ToString(CultureInfo.InvariantCulture);
        Loaded += (_, _) =>
        {
            Activate();
            BaseUrlBox.Focus();
        };
    }

    /// <summary>Nova podešavanja, ili null ako je korisnik odustao.</summary>
    public NotifierSettings? Result { get; private set; }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        // Neispravan broj ostaje 0, pa ga Validate prijavi kao interval van granica.
        int.TryParse(IntervalBox.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds);

        var settings = new NotifierSettings { BaseUrl = BaseUrlBox.Text, IntervalSeconds = seconds };
        var errors = settings.Validate();

        if (errors.Count > 0)
        {
            ErrorText.Text = string.Join(Environment.NewLine, errors);
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        Result = settings;
        DialogResult = true;
    }
}
