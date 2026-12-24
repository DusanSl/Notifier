using System.Net;
using System.Text;

namespace Notifier.Core.Tests;

/// <summary>
/// Server u memoriji: vraća zadati status i telo, ili uopšte ne odgovara.
/// </summary>
internal sealed class FakeServer : HttpMessageHandler
{
    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
    public string Body { get; set; } = string.Empty;
    public bool NeverResponds { get; set; }
    public Uri? LastRequestUri { get; private set; }

    public void Returns(params long[] ids)
    {
        Status = HttpStatusCode.OK;
        Body = $$"""{"count":{{ids.Length}},"itemIds":[{{string.Join(",", ids)}}],"targetUrl":"http://localhost:5170/stranica"}""";
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        LastRequestUri = request.RequestUri;

        if (NeverResponds)
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

        return new HttpResponseMessage(Status)
        {
            Content = new StringContent(Body, Encoding.UTF8, "application/json")
        };
    }
}
