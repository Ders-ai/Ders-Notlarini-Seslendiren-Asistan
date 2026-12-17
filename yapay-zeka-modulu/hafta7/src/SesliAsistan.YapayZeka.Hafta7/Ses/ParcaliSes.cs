using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Hafta7.Ses;

public enum ParcaDurumu { Bekliyor, Uretiliyor, Hazir, Hata }

/// <param name="Metin">Parçada okunan metin (Hafta 8: cümle vurgulama ve indirme paketi için).</param>
public record SesParcasi(int Sira, int KarakterSayisi, ParcaDurumu Durum, string? DepoAnahtari, int Deneme, string? Hata,
    string Metin = "");

/// <summary>Bir bölümün parçalı ses durumu. Kerim'in /audio/parts uç noktası bunu döndürür.</summary>
public record ParcaliSesDurumu(string Anahtar, IReadOnlyList<SesParcasi> Parcalar)
{
    public bool IlkParcaHazir => Parcalar.Count > 0 && Parcalar[0].Durum == ParcaDurumu.Hazir;
    public bool TumuHazir => Parcalar.All(p => p.Durum == ParcaDurumu.Hazir);
    public bool HataVar => Parcalar.Any(p => p.Durum == ParcaDurumu.Hata);
}

public class ParcaliSesOptions
{
    public const string SectionName = "ParcaliSes";

    /// <summary>İlk parça kısa tutulur ki çabuk üretilsin (karakter).</summary>
    public int IlkParcaUzunlugu { get; set; } = 400;

    /// <summary>Sonraki parçaların en fazla uzunluğu (Azure tek istekte ~10 dk sese izin verir).</summary>
    public int ParcaUzunlugu { get; set; } = 2000;

    /// <summary>Hata veren parça için otomatik yeniden deneme sayısı.</summary>
    public int YenidenDeneme { get; set; } = 2;

    /// <summary>Bellekte tutulan bölüm durumu sayısı (eskiler atılır).</summary>
    public int EnFazlaKayit { get; set; } = 500;
}

public interface IParcaliSesServisi
{
    /// <summary>
    /// Parçalı üretimi başlatır ve ilk parça hazır olana (ya da hata verene) kadar bekler.
    /// Diğer parçalar arka planda sırayla üretilir. Aynı metin/ses/hız için tekrar çağrılırsa mevcut durum döner.
    /// </summary>
    Task<ParcaliSesDurumu> BaslatAsync(string metin, string ses, decimal hiz, CancellationToken ct = default);

    ParcaliSesDurumu? Durum(string anahtar);

    /// <summary>Hata veren parçaları yeniden kuyruğa alır.</summary>
    ParcaliSesDurumu? YenidenDene(string anahtar);

    /// <summary>Arka plan üretiminin bitmesini bekler (testler ve kapanış için).</summary>
    Task BitmesiniBekleAsync(string anahtar);
}

/// <summary>
/// Uzun bölümlerde ilk sesin hemen çalınması: ilk parça kısa kesilir ve önce o üretilir;
/// kalan parçalar arka planda sırayla üretilip depoya yazılır. Oynatıcı parça durumlarını sorgulayıp
/// hazır olanları sırayla kuyruğa ekler.
/// </summary>
public class ParcaliSesServisi : IParcaliSesServisi
{
    private readonly Func<ITtsProvider> _tts;
    private readonly IFileStorage _depo;
    protected IFileStorage Depo => _depo;
    private readonly ParcaliSesOptions _o;
    private readonly ILogger<ParcaliSesServisi> _logger;
    private readonly ConcurrentDictionary<string, Kayit> _kayitlar = new();

    /// <summary>
    /// Servis tekil (singleton) olduğu için TTS sağlayıcısı her parça için yeniden alınır;
    /// böylece HttpClient ömrü ve yedek sağlayıcı durumu doğru çalışır.
    /// </summary>
    public ParcaliSesServisi(Func<ITtsProvider> tts, IFileStorage depo, IOptions<ParcaliSesOptions> o, ILogger<ParcaliSesServisi> logger)
    {
        _tts = tts;
        _depo = depo;
        _o = o.Value;
        _logger = logger;
    }

    public ParcaliSesServisi(ITtsProvider tts, IFileStorage depo, IOptions<ParcaliSesOptions> o, ILogger<ParcaliSesServisi> logger)
        : this(() => tts, depo, o, logger) { }

    private sealed class Kayit
    {
        public required string Anahtar { get; init; }
        public required string Ses { get; init; }
        public required decimal Hiz { get; init; }
        public required List<string> Metinler { get; init; }
        public required SesParcasi[] Parcalar { get; init; }
        public readonly object Kilit = new();
        public Task Arkaplan = Task.CompletedTask;
        public DateTimeOffset Olusturma = DateTimeOffset.UtcNow;
    }

    public static string AnahtarUret(string metin, string ses, decimal hiz)
    {
        var veri = Encoding.UTF8.GetBytes($"{metin.Trim()}\u0001{ses}\u0001{hiz:0.00}");
        return Convert.ToHexString(SHA256.HashData(veri))[..32].ToLowerInvariant();
    }

    /// <summary>İlk parçayı kısa, kalanları normal uzunlukta keser (cümle sınırlarından).</summary>
    public static List<string> Parcala(string metin, int ilkUzunluk, int parcaUzunlugu)
    {
        var cumleler = TextChunker.SplitIntoSentences(metin?.Trim() ?? "");
        if (cumleler.Count == 0) return new();

        var ilk = new StringBuilder();
        int i = 0;
        while (i < cumleler.Count && (ilk.Length == 0 || ilk.Length + 1 + cumleler[i].Length <= ilkUzunluk))
        {
            if (ilk.Length > 0) ilk.Append(TextChunker.SeparatorAfter(ilk[^1]));
            ilk.Append(cumleler[i++]);
        }

        var parcalar = new List<string>();
        // İlk cümle tek başına çok uzunsa onu da normal kurala göre böl
        if (ilk.Length > parcaUzunlugu) parcalar.AddRange(TextChunker.SplitIntoChunks(ilk.ToString(), parcaUzunlugu));
        else parcalar.Add(ilk.ToString());

        if (i < cumleler.Count)
            parcalar.AddRange(TextChunker.SplitIntoChunks(Birlestir(cumleler.Skip(i)), parcaUzunlugu));
        return parcalar.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
    }

    private static string Birlestir(IEnumerable<string> cumleler)
    {
        var sb = new StringBuilder();
        foreach (var c in cumleler)
        {
            if (sb.Length > 0) sb.Append(TextChunker.SeparatorAfter(sb[^1]));
            sb.Append(c);
        }
        return sb.ToString();
    }

    public async Task<ParcaliSesDurumu> BaslatAsync(string metin, string ses, decimal hiz, CancellationToken ct = default)
    {
        var anahtar = AnahtarUret(metin ?? "", ses, hiz);
        var yeni = false;
        var kayit = _kayitlar.GetOrAdd(anahtar, _ =>
        {
            yeni = true;
            var metinler = Parcala(metin ?? "", _o.IlkParcaUzunlugu, _o.ParcaUzunlugu);
            if (metinler.Count == 0) metinler.Add("İçerik boş.");
            return new Kayit
            {
                Anahtar = anahtar, Ses = ses, Hiz = hiz, Metinler = metinler,
                Parcalar = metinler.Select((m, i) => new SesParcasi(i, m.Length, ParcaDurumu.Bekliyor, null, 0, null, m)).ToArray()
            };
        });

        if (yeni)
        {
            Temizle();
            // İlk parça istek içinde üretilir (kullanıcı bunu bekliyor)
            try
            {
                await ParcaUretAsync(kayit, 0, ct);
            }
            catch (OperationCanceledException)
            {
                _kayitlar.TryRemove(anahtar, out _); // yarım kalan kayıt sonraki isteği kilitlemesin
                throw;
            }
            lock (kayit.Kilit)
                kayit.Arkaplan = Task.Run(() => KalanlariUretAsync(kayit));
        }
        else if (kayit.Parcalar[0].Durum is ParcaDurumu.Bekliyor or ParcaDurumu.Uretiliyor)
        {
            // Aynı bölüm için eşzamanlı ikinci istek: ilk parçayı bekle
            while (kayit.Parcalar[0].Durum is ParcaDurumu.Bekliyor or ParcaDurumu.Uretiliyor)
                await Task.Delay(50, ct);
        }

        return Anlik(kayit);
    }

    public ParcaliSesDurumu? Durum(string anahtar) => _kayitlar.TryGetValue(anahtar, out var k) ? Anlik(k) : null;

    public ParcaliSesDurumu? YenidenDene(string anahtar)
    {
        if (!_kayitlar.TryGetValue(anahtar, out var k)) return null;
        lock (k.Kilit)
        {
            for (int i = 0; i < k.Parcalar.Length; i++)
                if (k.Parcalar[i].Durum == ParcaDurumu.Hata)
                    k.Parcalar[i] = k.Parcalar[i] with { Durum = ParcaDurumu.Bekliyor, Deneme = 0, Hata = null };
            var onceki = k.Arkaplan;
            k.Arkaplan = onceki.ContinueWith(_ => KalanlariUretAsync(k), TaskScheduler.Default).Unwrap();
        }
        return Anlik(k);
    }

    public Task BitmesiniBekleAsync(string anahtar)
    {
        if (!_kayitlar.TryGetValue(anahtar, out var k)) return Task.CompletedTask;
        lock (k.Kilit) return k.Arkaplan;
    }

    private static ParcaliSesDurumu Anlik(Kayit k)
    {
        lock (k.Kilit) return new ParcaliSesDurumu(k.Anahtar, k.Parcalar.ToArray());
    }

    private async Task KalanlariUretAsync(Kayit k)
    {
        for (int i = 0; i < k.Parcalar.Length; i++)
        {
            ParcaDurumu d;
            lock (k.Kilit) d = k.Parcalar[i].Durum;
            if (d == ParcaDurumu.Bekliyor) await ParcaUretAsync(k, i, CancellationToken.None);
        }
    }

    private async Task ParcaUretAsync(Kayit k, int i, CancellationToken ct)
    {
        var deneme = 0;
        while (true)
        {
            deneme++;
            lock (k.Kilit) k.Parcalar[i] = k.Parcalar[i] with { Durum = ParcaDurumu.Uretiliyor, Deneme = deneme };
            try
            {
                var ses = await SesUretAsync(k.Anahtar, i, k.Metinler[i], k.Ses, k.Hiz, ct);
                using var akis = new MemoryStream(ses);
                var depoAnahtari = await _depo.SaveAsync(akis, $"audio/parts/{k.Anahtar}", SesUzantisi(ses), ct);
                lock (k.Kilit) k.Parcalar[i] = k.Parcalar[i] with { Durum = ParcaDurumu.Hazir, DepoAnahtari = depoAnahtari, Hata = null };
                return;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                lock (k.Kilit) k.Parcalar[i] = k.Parcalar[i] with { Durum = ParcaDurumu.Bekliyor };
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Ses parçası {Sira} üretilemedi (deneme {Deneme}).", i, deneme);
                if (deneme > _o.YenidenDeneme)
                {
                    lock (k.Kilit) k.Parcalar[i] = k.Parcalar[i] with { Durum = ParcaDurumu.Hata, Hata = "Ses üretilemedi." };
                    return;
                }
                await Task.Delay(TimeSpan.FromMilliseconds(200 * deneme), CancellationToken.None);
            }
        }
    }

    /// <summary>
    /// Bir parçanın sesini üretir. Hafta 8'deki vurgulamalı servis bunu ezerek (override)
    /// sesle birlikte cümle zamanlamasını da üretir.
    /// </summary>
    protected virtual async Task<byte[]> SesUretAsync(string anahtar, int sira, string metin, string ses, decimal hiz, CancellationToken ct)
    {
        var ssml = SsmlBuilder.BuildSsml(metin, ses, hiz);
        return await _tts().SynthesizeAsync(ssml, ses, hiz, ct);
    }

    /// <summary>Piper yedeği WAV döndürebileceği için uzantı içerikten belirlenir.</summary>
    public static string SesUzantisi(byte[] ses) =>
        ses.Length >= 4 && ses[0] == 'R' && ses[1] == 'I' && ses[2] == 'F' && ses[3] == 'F' ? ".wav" : ".mp3";

    private void Temizle()
    {
        if (_kayitlar.Count <= _o.EnFazlaKayit) return;
        foreach (var eski in _kayitlar.Values.OrderBy(k => k.Olusturma).Take(_kayitlar.Count - _o.EnFazlaKayit))
            if (eski.Arkaplan.IsCompleted) _kayitlar.TryRemove(eski.Anahtar, out _);
    }
}
