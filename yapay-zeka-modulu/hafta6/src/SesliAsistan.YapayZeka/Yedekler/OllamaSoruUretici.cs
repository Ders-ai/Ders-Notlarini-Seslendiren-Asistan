using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Yedekler;

/// <summary>
/// Yerel Ollama ile soru üretimi (POST /api/chat, format=json, stream=false).
/// Küçük yerel modeller daha sık İngilizce ya da bozuk JSON döndürdüğü için aynı doğrulama kuralları uygulanır.
/// </summary>
public class OllamaSoruUretici : IQuizGenerator
{
    private readonly HttpClient _http;
    private readonly IQuizValidator _dogrulayici;
    private readonly OllamaOptions _options;
    private readonly ILogger<OllamaSoruUretici> _logger;

    public OllamaSoruUretici(HttpClient http, IQuizValidator dogrulayici, IOptions<OllamaOptions> options,
        ILogger<OllamaSoruUretici> logger)
    {
        _http = http;
        _dogrulayici = dogrulayici;
        _options = options.Value;
        _logger = logger;
    }

    public bool Kullanilabilir => _options.Enabled;

    public Task<IReadOnlyList<QuizQuestionGeneratedDto>> GenerateAsync(string sectionText, int count, CancellationToken ct = default)
        => UretAsync(sectionText, count, null, ct);

    internal async Task<IReadOnlyList<QuizQuestionGeneratedDto>> UretAsync(string metin, int adet,
        IReadOnlyCollection<string>? haricTut, CancellationToken ct)
    {
        if (!_options.Enabled)
            throw new SaglayiciKullanilamazException("Ollama", "Ollama etkin değil.");

        var govde = new
        {
            model = _options.Model,
            stream = false,
            format = "json",
            options = new { temperature = 0.3 },
            messages = new[]
            {
                new { role = "system", content = SoruJson.SistemIstemi },
                new { role = "user", content = SoruJson.KullaniciIstemi(metin, adet, haricTut) }
            }
        };

        var adres = _options.BaseUrl.TrimEnd('/') + "/api/chat";
        HttpResponseMessage yanit;
        try { yanit = await _http.PostAsJsonAsync(adres, govde, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new SaglayiciKullanilamazException("Ollama", $"{adres} adresine ulaşılamadı.", ic: ex);
        }

        using (yanit)
        {
            if (!yanit.IsSuccessStatusCode)
                throw new SaglayiciKullanilamazException("Ollama", $"HTTP {(int)yanit.StatusCode}");

            string? icerik;
            try
            {
                using var doc = JsonDocument.Parse(await yanit.Content.ReadAsStringAsync(ct));
                icerik = doc.RootElement.GetProperty("message").GetProperty("content").GetString();
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
            {
                throw new SaglayiciKullanilamazException("Ollama", "Beklenmeyen yanıt biçimi.", ic: ex);
            }

            var (gecerli, elenen) = SoruJson.Cozumle(icerik, metin, _dogrulayici);
            if (elenen > 0) _logger.LogInformation("Ollama: {Elenen} soru elendi (İngilizce/şema/dayanak).", elenen);
            return gecerli;
        }
    }
}
