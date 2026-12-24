using Notifier.Core.Logic;

namespace Notifier.Core.Settings;

/// <summary>
/// Podešavanja koja ima svaka Notifier aplikacija. Aplikacija sa dodatnim opcijama nasleđuje
/// ovaj record i dopunjava Validate.
/// </summary>
public record NotifierSettings
{
    public const int MinIntervalSeconds = 5;
    public const int MaxIntervalSeconds = 86400;

    private readonly string _baseUrl = "http://localhost:5170";

    /// <summary>Adresa servisa, bez razmaka i bez kose crte na kraju.</summary>
    public string BaseUrl
    {
        get => _baseUrl;
        init => _baseUrl = (value ?? string.Empty).Trim().TrimEnd('/');
    }

    public int IntervalSeconds { get; init; } = 60;

    /// <summary>Poruke o greškama; prazna lista znači da su podešavanja ispravna.</summary>
    public virtual IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();

        if (UrlPolicy.ValidateServiceUrl(BaseUrl) is { } urlError)
            errors.Add(urlError);

        if (IntervalSeconds is < MinIntervalSeconds or > MaxIntervalSeconds)
            errors.Add($"Interval mora biti između {MinIntervalSeconds} i {MaxIntervalSeconds} sekundi.");

        return errors;
    }
}
