using System.Text;
using System.Text.Json;
using Notifier.Core.Models;

namespace Notifier.Core.Api;

/// <summary>
/// Poziva jednu rutu zajedničkog API-ja i vraća proveren odgovor.
/// Odgovor je ograničen na 1 MB da neispravan server ne bi zagušio aplikaciju.
/// </summary>
public sealed class NotificationApiClient
{
    public const int MaxResponseBytes = 1024 * 1024;
    public const int MaxItemIds = 10_000;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly string _endpointPath;

    public NotificationApiClient(HttpClient httpClient, string endpointPath)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _endpointPath = endpointPath ?? throw new ArgumentNullException(nameof(endpointPath));
    }

    public async Task<NotificationPayload> GetNotificationsAsync(
        string baseUrl,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri))
            throw new ArgumentException("Adresa servisa nije validna.", nameof(baseUrl));

        var url = baseUri.ToString().TrimEnd('/') + _endpointPath;

        using var response = await _httpClient
            .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new NotificationApiException(
                response.StatusCode,
                $"Server je vratio {(int)response.StatusCode} {response.ReasonPhrase}.");
        }

        if (response.Content.Headers.ContentLength is > MaxResponseBytes)
            throw TooLarge();

        var json = await ReadBodyWithLimitAsync(response.Content, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(json))
            throw new JsonException("Server je vratio prazan odgovor.");

        var payload = JsonSerializer.Deserialize<NotificationPayload>(json, JsonOptions);
        if (payload?.ItemIds is null)
            throw new JsonException("Server je vratio neispravan JSON.");

        EnsureConsistent(payload);
        return payload;
    }

    private static void EnsureConsistent(NotificationPayload payload)
    {
        if (payload.Count < 0)
            throw new InvalidDataException("Server je vratio negativan count.");
        if (payload.Count > 0 && payload.ItemIds.Count == 0)
            throw new InvalidDataException("Server je vratio count > 0 bez itemIds.");
        if (payload.ItemIds.Count > MaxItemIds)
            throw new InvalidDataException("Server je vratio previše itemIds.");
    }

    private static async Task<string> ReadBodyWithLimitAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];

        while (true)
        {
            var read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
            if (read == 0)
                break;

            if (buffer.Length + read > MaxResponseBytes)
                throw TooLarge();

            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    private static InvalidDataException TooLarge() => new($"Odgovor je veći od {MaxResponseBytes} bajtova.");
}
