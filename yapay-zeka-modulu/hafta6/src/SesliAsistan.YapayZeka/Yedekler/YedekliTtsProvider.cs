using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Yedekler;

/// <summary>
/// Azure → Piper → Mock zinciri. Azure kotası (429) dolduğunda ya da Azure'a ulaşılamadığında
/// Piper'a geçer ve belirlenen bekleme süresi boyunca Azure'u yeniden denemez.
/// </summary>
public class YedekliTtsProvider : ITtsProvider
{
    private readonly ITtsProvider _birincil;
    private readonly ITtsProvider _yedek;
    private readonly Func<bool> _birincilYapilandirildi;
    private readonly Func<bool> _yedekKullanilabilir;
    private readonly TimeSpan _bekleme;
    private readonly ILogger _logger;
    private readonly TimeProvider _zaman;

    // Tüm istekler arasında paylaşılır (servis scoped/transient olsa da)
    private static long _birincilKapaliBitisTicks;

    public YedekliTtsProvider(
        AzureSpeechTtsProvider azure,
        PiperTtsProvider piper,
        IOptions<TtsOptions> tts,
        IOptions<YedekDavranisOptions> davranis,
        ILogger<YedekliTtsProvider> logger)
        : this(azure, piper,
              () => !string.IsNullOrWhiteSpace(tts.Value.AzureApiKey),
              () => piper.Kullanilabilir,
              TimeSpan.FromMinutes(davranis.Value.BirincilBeklemeDakika),
              logger, TimeProvider.System)
    { }

    public YedekliTtsProvider(ITtsProvider birincil, ITtsProvider yedek, Func<bool> birincilYapilandirildi,
        Func<bool> yedekKullanilabilir, TimeSpan bekleme, ILogger logger, TimeProvider zaman)
    {
        _birincil = birincil;
        _yedek = yedek;
        _birincilYapilandirildi = birincilYapilandirildi;
        _yedekKullanilabilir = yedekKullanilabilir;
        _bekleme = bekleme;
        _logger = logger;
        _zaman = zaman;
    }

    internal static void DurumuSifirla() => Interlocked.Exchange(ref _birincilKapaliBitisTicks, 0);

    private bool BirincilBeklemede =>
        _zaman.GetUtcNow().UtcTicks < Interlocked.Read(ref _birincilKapaliBitisTicks);

    public async Task<byte[]> SynthesizeAsync(string ssml, string voice, decimal speed, CancellationToken ct = default)
    {
        // Azure anahtarı yoksa Azure sınıfı sessizce sahte ses döndürür; Piper varsa onu tercih et.
        // Piper açık ama bu makinede kurulu değilse (ör. Docker dışında dotnet run) sahte sese düşülür.
        if (!_birincilYapilandirildi() && _yedekKullanilabilir())
        {
            try
            {
                return await _yedek.SynthesizeAsync(ssml, voice, speed, ct);
            }
            catch (SaglayiciKullanilamazException ex)
            {
                _logger.LogWarning(ex, "Piper çalıştırılamadı ve Azure anahtarı yok; sahte ses kullanılıyor.");
                return await _birincil.SynthesizeAsync(ssml, voice, speed, ct);
            }
        }

        if (!BirincilBeklemede)
        {
            try
            {
                return await _birincil.SynthesizeAsync(ssml, voice, speed, ct);
            }
            catch (Exception ex) when (YedegeGecilmeli(ex, ct))
            {
                Interlocked.Exchange(ref _birincilKapaliBitisTicks, (_zaman.GetUtcNow() + _bekleme).UtcTicks);
                _logger.LogWarning(ex, "Azure TTS kullanılamıyor; {Dakika} dk boyunca Piper yedeğine geçiliyor.", _bekleme.TotalMinutes);
                if (!_yedekKullanilabilir()) throw;
            }
        }
        else if (!_yedekKullanilabilir())
        {
            // Yedek yoksa beklemeyi yok say ve birincili dene
            return await _birincil.SynthesizeAsync(ssml, voice, speed, ct);
        }

        return await _yedek.SynthesizeAsync(ssml, voice, speed, ct);
    }

    private static bool YedegeGecilmeli(Exception ex, CancellationToken ct) => ex switch
    {
        OperationCanceledException when ct.IsCancellationRequested => false,
        BusinessValidationException => true,   // Azure 429 sonrası ve servis hataları
        HttpRequestException => true,
        TaskCanceledException => true,         // HttpClient zaman aşımı
        TimeoutException => true,
        SaglayiciKullanilamazException => true,
        _ => false
    };
}
