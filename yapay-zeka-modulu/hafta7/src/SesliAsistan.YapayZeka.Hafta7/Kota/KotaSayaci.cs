using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SesliAsistan.YapayZeka.Hafta7.Kota;

public enum KotaDonemi { Gunluk, Aylik }

public class KotaTanimi
{
    public long Sinir { get; set; }
    public KotaDonemi Donem { get; set; }
}

public class KotaOptions
{
    public const string SectionName = "Kota";

    /// <summary>Azure F0: ayda 500.000 karakter (nöral ses).</summary>
    public KotaTanimi AzureKarakter { get; set; } = new() { Sinir = 500_000, Donem = KotaDonemi.Aylik };

    /// <summary>Groq ücretsiz katman günlük istek sınırı; modele göre değişir, Groq konsolundan kontrol edin.</summary>
    public KotaTanimi GroqIstek { get; set; } = new() { Sinir = 1_000, Donem = KotaDonemi.Gunluk };

    /// <summary>Bu orana gelince log'a uyarı yazılır.</summary>
    public double UyariOrani { get; set; } = 0.80;

    /// <summary>Bu orana gelince birincil servis hiç çağrılmaz, doğrudan yedeğe geçilir (429 beklenmez).</summary>
    public double DurdurmaOrani { get; set; } = 0.98;

    /// <summary>Doluysa sayaçlar bu JSON dosyasında saklanır; uygulama yeniden başlasa da sayım kaybolmaz.</summary>
    public string? DosyaYolu { get; set; }
}

public record KotaDurumu(string Ad, long Kullanilan, long Sinir, KotaDonemi Donem, string DonemAnahtari, bool DisaridanDoldu)
{
    public double Oran => Sinir <= 0 ? 0 : (double)Kullanilan / Sinir;
}

public interface IKotaSayaci
{
    /// <summary>Bu kadar kullanım eklenirse durdurma oranı aşılır mı?</summary>
    bool YeterliMi(string ad, long miktar);
    void Ekle(string ad, long miktar);
    /// <summary>Servis 429 döndürdüyse dönem sonuna kadar dolu say.</summary>
    void DoluIsaretle(string ad);
    IReadOnlyList<KotaDurumu> Durumlar();
}

/// <summary>
/// Azure karakter ve Groq istek kullanımını dönem bazında (UTC gün/ay) sayar.
/// Sayım tahminidir: Azure'un kendi faturalandırdığı karakter sayısı biraz farklı olabilir,
/// bu yüzden durdurma oranı %100'ün altında tutulur.
/// </summary>
public class KotaSayaci : IKotaSayaci
{
    public const string Azure = "AzureKarakter";
    public const string Groq = "GroqIstek";

    private readonly KotaOptions _o;
    private readonly ILogger<KotaSayaci> _logger;
    private readonly TimeProvider _zaman;
    private readonly object _kilit = new();
    private readonly Dictionary<string, Kayit> _kayitlar = new();

    private sealed class Kayit
    {
        public string Donem { get; set; } = "";
        public long Kullanilan { get; set; }
        public bool Dolu { get; set; }
        public bool UyariVerildi { get; set; }
    }

    public KotaSayaci(IOptions<KotaOptions> o, ILogger<KotaSayaci> logger) : this(o.Value, logger, TimeProvider.System) { }

    public KotaSayaci(KotaOptions o, ILogger<KotaSayaci> logger, TimeProvider zaman)
    {
        _o = o;
        _logger = logger;
        _zaman = zaman;
        Yukle();
    }

    private KotaTanimi Tanim(string ad) => ad switch
    {
        Azure => _o.AzureKarakter,
        Groq => _o.GroqIstek,
        _ => throw new ArgumentException($"Bilinmeyen kota: {ad}")
    };

    private string DonemAnahtari(KotaDonemi d)
    {
        var simdi = _zaman.GetUtcNow();
        return d == KotaDonemi.Aylik ? simdi.ToString("yyyy-MM") : simdi.ToString("yyyy-MM-dd");
    }

    private Kayit Guncel(string ad)
    {
        var donem = DonemAnahtari(Tanim(ad).Donem);
        if (!_kayitlar.TryGetValue(ad, out var k)) _kayitlar[ad] = k = new Kayit { Donem = donem };
        if (k.Donem != donem) { k.Donem = donem; k.Kullanilan = 0; k.Dolu = false; k.UyariVerildi = false; }
        return k;
    }

    public bool YeterliMi(string ad, long miktar)
    {
        lock (_kilit)
        {
            var k = Guncel(ad);
            var sinir = Tanim(ad).Sinir;
            if (k.Dolu) return false;
            if (sinir <= 0) return true;
            return k.Kullanilan + miktar <= sinir * _o.DurdurmaOrani;
        }
    }

    public void Ekle(string ad, long miktar)
    {
        lock (_kilit)
        {
            var k = Guncel(ad);
            k.Kullanilan += Math.Max(0, miktar);
            var sinir = Tanim(ad).Sinir;
            if (sinir > 0 && !k.UyariVerildi && k.Kullanilan >= sinir * _o.UyariOrani)
            {
                k.UyariVerildi = true;
                _logger.LogWarning("{Ad} kotasının %{Yuzde:0} kadarı kullanıldı ({Kullanilan}/{Sinir}, dönem {Donem}).",
                    ad, 100.0 * k.Kullanilan / sinir, k.Kullanilan, sinir, k.Donem);
            }
            Kaydet();
        }
    }

    public void DoluIsaretle(string ad)
    {
        lock (_kilit)
        {
            var k = Guncel(ad);
            if (!k.Dolu) _logger.LogWarning("{Ad} servisi kota doldu yanıtı verdi; dönem sonuna ({Donem}) kadar yedek kullanılacak.", ad, k.Donem);
            k.Dolu = true;
            Kaydet();
        }
    }

    public IReadOnlyList<KotaDurumu> Durumlar()
    {
        lock (_kilit)
            return new[] { Azure, Groq }.Select(ad =>
            {
                var k = Guncel(ad);
                var t = Tanim(ad);
                return new KotaDurumu(ad, k.Kullanilan, t.Sinir, t.Donem, k.Donem, k.Dolu);
            }).ToList();
    }

    private record DosyaKaydi(string Ad, string Donem, long Kullanilan, bool Dolu);

    private void Kaydet()
    {
        if (string.IsNullOrWhiteSpace(_o.DosyaYolu)) return;
        try
        {
            var dizin = Path.GetDirectoryName(Path.GetFullPath(_o.DosyaYolu));
            if (!string.IsNullOrEmpty(dizin)) Directory.CreateDirectory(dizin);
            var veri = _kayitlar.Select(kv => new DosyaKaydi(kv.Key, kv.Value.Donem, kv.Value.Kullanilan, kv.Value.Dolu)).ToList();
            var gecici = _o.DosyaYolu + ".tmp";
            File.WriteAllText(gecici, JsonSerializer.Serialize(veri));
            File.Move(gecici, _o.DosyaYolu, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Kota sayaçları dosyaya yazılamadı.");
        }
    }

    private void Yukle()
    {
        if (string.IsNullOrWhiteSpace(_o.DosyaYolu) || !File.Exists(_o.DosyaYolu)) return;
        try
        {
            foreach (var d in JsonSerializer.Deserialize<List<DosyaKaydi>>(File.ReadAllText(_o.DosyaYolu)) ?? new())
                _kayitlar[d.Ad] = new Kayit { Donem = d.Donem, Kullanilan = d.Kullanilan, Dolu = d.Dolu };
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            _logger.LogWarning(ex, "Kota dosyası okunamadı; sayaçlar sıfırdan başlıyor.");
        }
    }
}
