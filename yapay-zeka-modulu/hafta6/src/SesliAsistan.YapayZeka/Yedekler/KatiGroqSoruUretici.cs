using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Yedekler;

/// <summary>
/// Groq istemcisi. Mevcut GroqQuizGenerator hataları yutup sahte sorulara döndüğü için yedeğe geçişi
/// tetikleyemez; bu sınıf 429 ve diğer hatalarda <see cref="SaglayiciKullanilamazException"/> atar.
/// </summary>
public class KatiGroqSoruUretici : IQuizGenerator
{
    public const string Adres = "https://api.groq.com/openai/v1/chat/completions";
    private readonly HttpClient _http;
    private readonly IQuizValidator _dogrulayici;
    private readonly GroqOptions _options;
    private readonly ILogger<KatiGroqSoruUretici> _logger;

    public KatiGroqSoruUretici(HttpClient http, IQuizValidator dogrulayici, IOptions<GroqOptions> options,
        ILogger<KatiGroqSoruUretici> logger)
    {
        _http = http;
        _dogrulayici = dogrulayici;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<QuizQuestionGeneratedDto>> GenerateAsync(string sectionText, int count, CancellationToken ct = default)
        => await UretAsync(sectionText, count, null, ct);

    internal async Task<IReadOnlyList<QuizQuestionGeneratedDto>> UretAsync(string metin, int adet,
        IReadOnlyCollection<string>? haricTut, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new SaglayiciKullanilamazException("Groq", "API anahtarı tanımlı değil.");

        var govde = new
        {
            model = string.IsNullOrWhiteSpace(_options.Model) ? "llama-3.3-70b-versatile" : _options.Model,
            messages = new[]
            {
                new { role = "system", content = SoruJson.SistemIstemi },
                new { role = "user", content = SoruJson.KullaniciIstemi(metin, adet, haricTut) }
            },
            response_format = new { type = "json_object" },
            temperature = 0.3
        };

        using var istek = new HttpRequestMessage(HttpMethod.Post, Adres) { Content = JsonContent.Create(govde) };
        istek.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _options.ApiKey);

        HttpResponseMessage yanit;
        try { yanit = await _http.SendAsync(istek, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new SaglayiciKullanilamazException("Groq", "Sunucuya ulaşılamadı.", ic: ex);
        }

        using (yanit)
        {
            if (yanit.StatusCode == HttpStatusCode.TooManyRequests)
                throw new SaglayiciKullanilamazException("Groq", "Günlük/dakikalık kota doldu (429).", kotaDoldu: true);
            if (!yanit.IsSuccessStatusCode)
                throw new SaglayiciKullanilamazException("Groq", $"HTTP {(int)yanit.StatusCode}");

            string? icerik;
            try
            {
                using var doc = JsonDocument.Parse(await yanit.Content.ReadAsStringAsync(ct));
                icerik = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException)
            {
                throw new SaglayiciKullanilamazException("Groq", "Beklenmeyen yanıt biçimi.", ic: ex);
            }

            var (gecerli, elenen) = SoruJson.Cozumle(icerik, metin, _dogrulayici);
            if (elenen > 0) _logger.LogInformation("Groq: {Elenen} soru doğrulamadan geçemedi.", elenen);
            return gecerli;
        }
    }
}
