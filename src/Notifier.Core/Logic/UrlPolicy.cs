using System.Diagnostics.CodeAnalysis;

namespace Notifier.Core.Logic;

/// <summary>
/// Provera adresa koje dolaze iz podešavanja, odgovora servera i klika na obaveštenje.
/// </summary>
public static class UrlPolicy
{
    /// <summary>
    /// Vraća null ako je adresa servisa ispravna, inače poruku za korisnika.
    /// </summary>
    public static string? ValidateServiceUrl(string? value)
    {
        if (!TryCreateSafeBrowserUri(value, out var uri))
            return "Adresa servisa mora biti validan http ili https URL.";

        if (!string.IsNullOrEmpty(uri.UserInfo))
            return "Adresa servisa ne sme da sadrži korisničko ime i lozinku.";

        if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return "Adresa servisa ne sme da sadrži query ili fragment (#).";

        return null;
    }

    /// <summary>
    /// Propušta samo http i https, da odgovor servera ne bi mogao da pokrene program ili fajl.
    /// </summary>
    public static bool TryCreateSafeBrowserUri(string? value, [NotNullWhen(true)] out Uri? uri)
    {
        uri = null;

        if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var parsed))
            return false;

        if (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)
            return false;

        uri = parsed;
        return true;
    }
}
