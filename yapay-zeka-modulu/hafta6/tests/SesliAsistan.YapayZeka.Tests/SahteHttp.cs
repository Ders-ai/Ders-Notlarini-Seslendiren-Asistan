using System.Net;
using System.Text;

namespace SesliAsistan.YapayZeka.Tests;

internal sealed class SahteHttp : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _yanit;
    public List<string> Govdeler { get; } = new();
    public SahteHttp(Func<HttpRequestMessage, HttpResponseMessage> yanit) => _yanit = yanit;

    public static SahteHttp Json(string json, HttpStatusCode kod = HttpStatusCode.OK)
        => new(_ => new HttpResponseMessage(kod) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (request.Content is not null) Govdeler.Add(await request.Content.ReadAsStringAsync(ct));
        return _yanit(request);
    }
}
