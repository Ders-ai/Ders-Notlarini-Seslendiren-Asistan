using Microsoft.CognitiveServices.Speech;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Hafta7.Kota;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Hafta8.Vurgulama;

public record ZamanlamaliSes(byte[] Ses, SesZamanlamasi Zamanlama);

/// <summary>Sesi ve hangi cümlenin hangi anda okunduğunu birlikte üretir.</summary>
public interface IZamanlamaliTts
{
    Task<ZamanlamaliSes> SentezleAsync(string metin, string ses, decimal hiz, CancellationToken ct = default);
}

/// <summary>Azure Speech SDK çağrısını soyutlar (testlerde sahtesi kullanılır).</summary>
public interface IAzureKonusmaIstemcisi
{
    Task<(byte[] Ses, IReadOnlyList<KelimeSiniri> Sinirlar)> SentezleAsync(string ssml, CancellationToken ct);
}

/// <summary>
/// Azure Speech SDK ile sentez. REST API kelime zamanlarını vermez; SDK'nin WordBoundary olayı her kelimenin
/// seste başladığı anı bildirir. Çıktı biçimi REST sağlayıcısıyla aynıdır (24 kHz, 48 kbit/s mono MP3).
/// </summary>
public class AzureSdkKonusmaIstemcisi : IAzureKonusmaIstemcisi
{
    private readonly TtsOptions _o;

    public AzureSdkKonusmaIstemcisi(IOptions<TtsOptions> o) => _o = o.Value;

    public async Task<(byte[] Ses, IReadOnlyList<KelimeSiniri> Sinirlar)> SentezleAsync(string ssml, CancellationToken ct)
    {
        var config = SpeechConfig.FromSubscription(_o.AzureApiKey, _o.AzureRegion);
        config.SetSpeechSynthesisOutputFormat(SpeechSynthesisOutputFormat.Audio24Khz48KBitRateMonoMp3);

        var sinirlar = new List<KelimeSiniri>();
        // AudioConfig null: ses hoparlöre değil, sonuca (bellek) yazılır
        using var sentezleyici = new SpeechSynthesizer(config, null as Microsoft.CognitiveServices.Speech.Audio.AudioConfig);
        sentezleyici.WordBoundary += (_, e) =>
        {
            if (e.BoundaryType != SpeechSynthesisBoundaryType.Word) return;
            lock (sinirlar)
                sinirlar.Add(new KelimeSiniri(e.Text, (int)(e.AudioOffset / 10_000), (int)e.Duration.TotalMilliseconds));
        };

        using var kayit = ct.Register(() => _ = sentezleyici.StopSpeakingAsync());
        using var sonuc = await sentezleyici.SpeakSsmlAsync(ssml);
        ct.ThrowIfCancellationRequested();

        if (sonuc.Reason == ResultReason.SynthesizingAudioCompleted)
            return (sonuc.AudioData, sinirlar);

        var iptal = SpeechSynthesisCancellationDetails.FromResult(sonuc);
        var kota = iptal.ErrorCode == CancellationErrorCode.TooManyRequests;
        throw new SaglayiciKullanilamazException("Azure", $"Sentez iptal edildi: {iptal.ErrorCode} {iptal.ErrorDetails}", kotaDoldu: kota);
    }
}

/// <summary>
/// Önce Azure SDK (gerçek kelime zamanları); Azure anahtarı yoksa, kota dolmak üzereyse ya da hata verirse
/// mevcut yedekli TTS zinciri (Piper/mock) kullanılır ve zamanlama ses süresinden tahmin edilir.
/// </summary>
public class YedekliZamanlamaliTts : IZamanlamaliTts
{
    private readonly IAzureKonusmaIstemcisi _azure;
    private readonly Func<ITtsProvider> _yedek;
    private readonly IKotaSayaci _kota;
    private readonly Func<bool> _azureYapilandirildi;
    private readonly ILogger _logger;

    public YedekliZamanlamaliTts(IAzureKonusmaIstemcisi azure, Func<ITtsProvider> yedek, IKotaSayaci kota,
        Func<bool> azureYapilandirildi, ILogger logger)
    {
        _azure = azure;
        _yedek = yedek;
        _kota = kota;
        _azureYapilandirildi = azureYapilandirildi;
        _logger = logger;
    }

    public async Task<ZamanlamaliSes> SentezleAsync(string metin, string ses, decimal hiz, CancellationToken ct = default)
    {
        var ssml = SsmlBuilder.BuildSsml(metin, ses, hiz);
        var karakter = SsmlMetin.DuzMetin(ssml).Length;

        if (_azureYapilandirildi() && _kota.YeterliMi(KotaSayaci.Azure, karakter))
        {
            try
            {
                var (sesVerisi, sinirlar) = await _azure.SentezleAsync(ssml, ct);
                _kota.Ekle(KotaSayaci.Azure, karakter);
                var sure = SesSuresi.Milisaniye(sesVerisi);
                if (sure == 0 && sinirlar.Count > 0) sure = sinirlar[^1].SesKonumuMs + sinirlar[^1].SureMs;
                return new ZamanlamaliSes(sesVerisi, CumleZamanlayici.KelimeSinirlarindan(metin, sinirlar, sure));
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                if (ex is SaglayiciKullanilamazException { KotaDoldu: true }) _kota.DoluIsaretle(KotaSayaci.Azure);
                _logger.LogWarning(ex, "Azure SDK ile zamanlamalı sentez yapılamadı; yedek TTS ve tahmini zamanlama kullanılıyor.");
            }
        }

        var yedekSes = await _yedek().SynthesizeAsync(ssml, ses, hiz, ct);
        var sureMs = SesSuresi.Milisaniye(yedekSes);
        if (sureMs == 0) sureMs = (int)Math.Round(metin.Length / 15.0 / (double)Math.Max(0.5m, hiz) * 1000); // mock: mobildeki 15 karakter/sn tahmini
        return new ZamanlamaliSes(yedekSes, CumleZamanlayici.Tahmin(metin, sureMs));
    }
}
