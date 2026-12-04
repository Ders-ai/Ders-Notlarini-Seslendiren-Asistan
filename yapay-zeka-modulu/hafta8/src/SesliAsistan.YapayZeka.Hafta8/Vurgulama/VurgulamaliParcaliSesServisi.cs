using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.YapayZeka.Hafta7.Ses;

namespace SesliAsistan.YapayZeka.Hafta8.Vurgulama;

public interface ICumleZamanlamaDeposu
{
    SesZamanlamasi? Zamanlama(string anahtar, int sira);
}

/// <summary>
/// Hafta 7'deki parçalı ses servisinin vurgulamalı sürümü: her parça üretilirken cümle zamanlaması da
/// hesaplanır ve parçanın yanına ".json" olarak kaydedilir. Böylece hem çevrimiçi oynatıcı hem de
/// indirme paketi aynı zamanlamayı kullanır.
/// </summary>
public class VurgulamaliParcaliSesServisi : ParcaliSesServisi, ICumleZamanlamaDeposu
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly IZamanlamaliTts _tts;
    private readonly ConcurrentDictionary<(string, int), (SesZamanlamasi Zamanlama, string? DepoAnahtari)> _zamanlamalar = new();

    public VurgulamaliParcaliSesServisi(IZamanlamaliTts tts, IFileStorage depo, IOptions<ParcaliSesOptions> o,
        ILogger<ParcaliSesServisi> logger)
        : base(() => throw new InvalidOperationException("Vurgulamalı serviste IZamanlamaliTts kullanılır."), depo, o, logger)
    {
        _tts = tts;
    }

    protected override async Task<byte[]> SesUretAsync(string anahtar, int sira, string metin, string ses, decimal hiz, CancellationToken ct)
    {
        var sonuc = await _tts.SentezleAsync(metin, ses, hiz, ct);
        string? jsonAnahtari = null;
        try
        {
            using var akis = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(sonuc.Zamanlama, Json));
            jsonAnahtari = await Depo.SaveAsync(akis, $"audio/parts/{anahtar}", ".json", ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Zamanlama dosyası yazılamasa da ses çalışmaya devam eder
        }
        _zamanlamalar[(anahtar, sira)] = (sonuc.Zamanlama, jsonAnahtari);
        return sonuc.Ses;
    }

    public SesZamanlamasi? Zamanlama(string anahtar, int sira) =>
        _zamanlamalar.TryGetValue((anahtar, sira), out var z) ? z.Zamanlama : null;

    internal string? ZamanlamaDepoAnahtari(string anahtar, int sira) =>
        _zamanlamalar.TryGetValue((anahtar, sira), out var z) ? z.DepoAnahtari : null;
}
