using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Options;
using SesliAsistan.YapayZeka.Hafta7.Kota;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Hafta9.Kartlar;

/// <summary>Kart istemini bir dil modeline gönderen soyutlama. Testlerde sahte modelle değiştirilir.</summary>
public interface IKartModeli
{
    string Ad { get; }
    /// <summary>Modelin ham metin cevabını döndürür. Servis kullanılamazsa <see cref="SaglayiciKullanilamazException"/> atar.</summary>
    Task<string?> TamamlaAsync(string sistemIstemi, string kullaniciIstemi, CancellationToken ct = default);
}

/// <summary>
/// Groq (OpenAI uyumlu) sohbet API'si. Hafta 6'daki KatiGroqSoruUretici ile aynı hata davranışı
/// ve Hafta 7'deki kota sayacı kullanılır. Kaynak kısıtlı üretim için sıcaklık düşük (0,2) tutulur.
/// </summary>
public class GroqKartModeli : IKartModeli
{
    public const string Adres = "https://api.groq.com/openai/v1/chat/completions";
    /// <summary>Groq llama-3.3-70b-versatile modelini 16 Ağustos 2026'da kapattı (HTTP 404); önerilen yerine geçen model.</summary>
    public const string VarsayilanModel = "openai/gpt-oss-120b";
    private readonly HttpClient _http;
    private readonly GroqOptions _options;
    private readonly IKotaSayaci? _kota;

    public GroqKartModeli(HttpClient http, IOptions<GroqOptions> options, IKotaSayaci? kota = null)
    {
        _http = http;
        _options = options.Value;
        _kota = kota;
    }

    public string Ad => "Groq";

    public async Task<string?> TamamlaAsync(string sistemIstemi, string kullaniciIstemi, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new SaglayiciKullanilamazException(Ad, "API anahtarı tanımlı değil.");
        if (_kota is not null && !_kota.YeterliMi(KotaSayaci.Groq, 1))
            throw new SaglayiciKullanilamazException(Ad, "Günlük istek kotası dolmak üzere.", kotaDoldu: true);

        var govde = new
        {
            model = string.IsNullOrWhiteSpace(_options.Model) ? VarsayilanModel : _options.Model,
            messages = new[]
            {
                new { role = "system", content = sistemIstemi },
                new { role = "user", content = kullaniciIstemi }
            },
            response_format = new { type = "json_object" },
            temperature = 0.2
        };

        using var istek = new HttpRequestMessage(HttpMethod.Post, Adres) { Content = JsonContent.Create(govde) };
        istek.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _options.ApiKey);

        HttpResponseMessage yanit;
        try { yanit = await _http.SendAsync(istek, ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new SaglayiciKullanilamazException(Ad, "Sunucuya ulaşılamadı.", ic: ex);
        }

        using (yanit)
        {
            _kota?.Ekle(KotaSayaci.Groq, 1);
            if (yanit.StatusCode == HttpStatusCode.TooManyRequests)
            {
                _kota?.DoluIsaretle(KotaSayaci.Groq);
                throw new SaglayiciKullanilamazException(Ad, "Günlük/dakikalık kota doldu (429).", kotaDoldu: true);
            }
            if (!yanit.IsSuccessStatusCode)
                throw new SaglayiciKullanilamazException(Ad, $"HTTP {(int)yanit.StatusCode}");
            try
            {
                using var doc = JsonDocument.Parse(await yanit.Content.ReadAsStringAsync(ct));
                return doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException)
            {
                throw new SaglayiciKullanilamazException(Ad, "Beklenmeyen yanıt biçimi.", ic: ex);
            }
        }
    }
}
