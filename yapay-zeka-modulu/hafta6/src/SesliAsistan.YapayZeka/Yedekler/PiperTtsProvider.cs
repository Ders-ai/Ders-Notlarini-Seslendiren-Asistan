using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.YapayZeka.Yedekler;

/// <summary>
/// Yerel, ücretsiz ve çevrimdışı TTS yedeği (Piper). SSML'yi düz metne çevirir,
/// hızı --length_scale ile uygular (length_scale = 1 / hız).
/// </summary>
public class PiperTtsProvider : ITtsProvider
{
    private readonly PiperOptions _options;
    private readonly IIslemCalistirici _calistirici;
    private readonly ILogger<PiperTtsProvider> _logger;

    public PiperTtsProvider(IOptions<PiperOptions> options, IIslemCalistirici calistirici, ILogger<PiperTtsProvider> logger)
    {
        _options = options.Value;
        _calistirici = calistirici;
        _logger = logger;
    }

    public bool Kullanilabilir => _options.Enabled && !string.IsNullOrWhiteSpace(_options.ModelPath);

    internal static IReadOnlyList<string> PiperArgumanlari(string modelYolu, string ciktiYolu, decimal hiz)
    {
        var guvenliHiz = Math.Clamp(hiz, 0.5m, 2.0m);
        var lengthScale = Math.Round(1m / guvenliHiz, 2);
        return new[]
        {
            "--model", modelYolu,
            "--output_file", ciktiYolu,
            "--length_scale", lengthScale.ToString("0.00", CultureInfo.InvariantCulture)
        };
    }

    /// <summary>
    /// Piper'ın WAV çıktısını MP3'e çevirir. Piper sesi kısık ürettiği için ses yüksekliği konuşma içerikleri için
    /// önerilen seviyeye (-16 LUFS, en yüksek nokta -1,5 dB) dengelenir; telefonda Azure sesleriyle benzer yükseklikte çalar.
    /// </summary>
    internal static IReadOnlyList<string> FfmpegArgumanlari(string wavYolu, string mp3Yolu) => new[]
    {
        "-y", "-loglevel", "error", "-i", wavYolu,
        "-af", "loudnorm=I=-16:TP=-1.5:LRA=11",
        "-codec:a", "libmp3lame", "-b:a", "48k", "-ac", "1", "-ar", "24000", mp3Yolu
    };

    public async Task<byte[]> SynthesizeAsync(string ssml, string voice, decimal speed, CancellationToken ct = default)
    {
        if (!Kullanilabilir)
            throw new SaglayiciKullanilamazException("Piper", "Piper etkin değil ya da model yolu tanımlı değil.");

        var metin = SsmlMetin.DuzMetin(ssml);
        if (metin.Length == 0) metin = "İçerik boş.";

        var wavYolu = Path.Combine(Path.GetTempPath(), $"piper_{Guid.NewGuid():N}.wav");
        var mp3Yolu = Path.ChangeExtension(wavYolu, ".mp3");
        var zamanAsimi = TimeSpan.FromSeconds(Math.Max(5, _options.TimeoutSeconds));
        try
        {
            IslemSonucu sonuc;
            try
            {
                sonuc = await _calistirici.CalistirAsync(_options.ExecutablePath,
                    PiperArgumanlari(_options.ModelPath, wavYolu, speed), metin, zamanAsimi, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                throw new SaglayiciKullanilamazException("Piper", "Piper çalıştırılamadı.", ic: ex);
            }

            if (sonuc.CikisKodu != 0 || !File.Exists(wavYolu))
                throw new SaglayiciKullanilamazException("Piper", $"Piper hata kodu {sonuc.CikisKodu}: {sonuc.HataCiktisi}");

            if (!string.IsNullOrWhiteSpace(_options.FfmpegPath))
            {
                try
                {
                    var donusum = await _calistirici.CalistirAsync(_options.FfmpegPath,
                        FfmpegArgumanlari(wavYolu, mp3Yolu),
                        null, zamanAsimi, ct);
                    if (donusum.CikisKodu == 0 && File.Exists(mp3Yolu))
                        return await File.ReadAllBytesAsync(mp3Yolu, ct);
                    _logger.LogWarning("ffmpeg MP3 dönüşümü başarısız ({Kod}); WAV döndürülüyor.", donusum.CikisKodu);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "ffmpeg bulunamadı; Piper çıktısı WAV olarak döndürülüyor.");
                }
            }

            return await File.ReadAllBytesAsync(wavYolu, ct);
        }
        finally
        {
            TryDelete(wavYolu);
            TryDelete(mp3Yolu);
        }
    }

    private static void TryDelete(string yol)
    {
        try { if (File.Exists(yol)) File.Delete(yol); } catch { /* geçici dosya */ }
    }
}
