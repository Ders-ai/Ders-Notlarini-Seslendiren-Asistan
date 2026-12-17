using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Entities.Enums;
using SesliAsistan.YapayZeka.Hafta9.Kartlar;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Hafta9.Ozet;

public class GroqOzetAyarlari
{
    public const string SectionName = "GroqOzet";

    /// <summary>Bir istekte gönderilen en fazla bölüm metni. Daha uzun bölüm parçalara bölünür.</summary>
    public int ParcaKarakter { get; set; } = GroqIstek.EnFazlaMetin;

    /// <summary>Ücretsiz plan sınırı dakikada 8.000 token; tahmin hatasına pay bırakılır.</summary>
    public int DakikalikTokenSiniri { get; set; } = 7_500;

    /// <summary>Türkçe metinde bir tokenın ortalama karakter sayısı (temkinli tahmin).</summary>
    public double TokenBasinaKarakter { get; set; } = 3.0;

    /// <summary>
    /// Bir özet isteğinin Groq'ta geçirebileceği en uzun süre. Mobil istek 60 saniyede zaman aşımına uğrar;
    /// kalan süre TextRank yedeği ve veritabanı için bırakılır.
    /// </summary>
    public int ToplamSureSaniye { get; set; } = 45;

    /// <summary>Uzun bölümlerde tamamlanan parçaların bellekte tutulma süresi; sonraki istek kaldığı yerden devam eder.</summary>
    public int ParcaOnbellekDakika { get; set; } = 60;
}

public enum OzetKaynagiTuru
{
    /// <summary>Groq üretti ve cümlelerin çoğu uydurma kontrolünden geçti.</summary>
    Groq,
    /// <summary>Groq kullanılamadı ya da güvenilir özet üretemedi; TextRank kullanılmalı.</summary>
    Yedek
}

public record OzetCumlesi(string Metin, string Alinti);

public record ElenenOzetCumlesi(HamOzetCumlesi Cumle, OzetRetNedeni Neden, string Aciklama);

/// <param name="YedekNedeni">Groq özeti kullanılmadıysa nedeni (loglama ve testler için).</param>
public record GroqOzetSonucu(
    OzetKaynagiTuru Kaynak,
    string? Metin,
    IReadOnlyList<OzetCumlesi> Cumleler,
    IReadOnlyList<ElenenOzetCumlesi> Elenenler,
    string? YedekNedeni)
{
    public static GroqOzetSonucu Yedek(string neden, IReadOnlyList<ElenenOzetCumlesi>? elenenler = null) =>
        new(OzetKaynagiTuru.Yedek, null, [], elenenler ?? [], neden);
}

public interface IGroqOzetServisi
{
    /// <summary>Groq ile kaynak alıntılı özet üretir. Hata atmaz: kullanılamazsa <see cref="OzetKaynagiTuru.Yedek"/> döner.</summary>
    Task<GroqOzetSonucu> OzetleAsync(string bolumMetni, string? baslik, SummaryLength uzunluk, CancellationToken ct = default);
}

/// <summary>Uzun bölümlerde tamamlanan parçaların doğrulanmış cümleleri. Tekil kaydedilir.</summary>
public sealed class OzetParcaOnbellegi
{
    private readonly ConcurrentDictionary<string, (DateTimeOffset Bitis, IReadOnlyList<OzetCumlesi> Cumleler, int Elenen, int Toplam)> _d = new();
    private readonly TimeProvider _saat;

    public OzetParcaOnbellegi(TimeProvider? saat = null) => _saat = saat ?? TimeProvider.System;

    public bool TryGet(string anahtar, out IReadOnlyList<OzetCumlesi> cumleler, out int elenen, out int toplam)
    {
        cumleler = []; elenen = 0; toplam = 0;
        if (!_d.TryGetValue(anahtar, out var k)) return false;
        if (k.Bitis <= _saat.GetUtcNow()) { _d.TryRemove(anahtar, out _); return false; }
        (cumleler, elenen, toplam) = (k.Cumleler, k.Elenen, k.Toplam);
        return true;
    }

    public void Ekle(string anahtar, IReadOnlyList<OzetCumlesi> cumleler, int elenen, int toplam, TimeSpan sure)
    {
        var simdi = _saat.GetUtcNow();
        foreach (var eski in _d.Where(x => x.Value.Bitis <= simdi).Select(x => x.Key).ToList()) _d.TryRemove(eski, out _);
        _d[anahtar] = (simdi + sure, cumleler, elenen, toplam);
    }
}

/// <summary>
/// Groq sesli özet servisi. Kart üretimindeki yapıyı izler: istem (<see cref="OzetIstemi"/>), model
/// (<see cref="IKartModeli"/>: GroqIstek gövdesi ve kota sayacı), doğrulayıcı (<see cref="OzetDogrulayici"/>) ve yedek.
/// Anahtar yoksa, kota dolduysa, zaman aşımında, bozuk cevapta ya da cümlelerin yarısından fazlası elendiğinde
/// <see cref="OzetKaynagiTuru.Yedek"/> döner; çağıran TextRank özetini kullanır.
/// </summary>
public class GroqOzetServisi : IGroqOzetServisi
{
    private static readonly Regex MaddeIsareti = new(@"^\s*(?:[-–—•*·]+|\d+[.)])\s*", RegexOptions.Compiled);
    private static readonly Regex Parantez = new(@"\s*\(([^()]*)\)", RegexOptions.Compiled);
    private static readonly Regex Bosluk = new(@"\s+", RegexOptions.Compiled);

    private readonly IKartModeli _model;
    private readonly OzetDogrulayici _dogrulayici;
    private readonly IDakikalikTokenButcesi _butce;
    private readonly OzetParcaOnbellegi _parcalar;
    private readonly GroqOzetAyarlari _a;
    private readonly ILogger<GroqOzetServisi> _logger;

    public GroqOzetServisi(IKartModeli model, OzetDogrulayici dogrulayici, IDakikalikTokenButcesi butce,
        OzetParcaOnbellegi parcalar, IOptions<GroqOzetAyarlari> ayarlar, ILogger<GroqOzetServisi> logger)
    {
        _model = model;
        _dogrulayici = dogrulayici;
        _butce = butce;
        _parcalar = parcalar;
        _a = ayarlar.Value;
        _logger = logger;
    }

    public async Task<GroqOzetSonucu> OzetleAsync(string bolumMetni, string? baslik, SummaryLength uzunluk, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(bolumMetni)) return GroqOzetSonucu.Yedek("Bölüm metni boş.");

        var kaynak = new OzetKaynagi(bolumMetni);
        var parcalar = Parcala(bolumMetni.Trim(), Math.Max(1_000, _a.ParcaKarakter));
        var cumleler = new List<OzetCumlesi>();
        var elenenler = new List<ElenenOzetCumlesi>();
        int toplam = 0, elenen = 0;

        using var sure = CancellationTokenSource.CreateLinkedTokenSource(ct);
        sure.CancelAfter(TimeSpan.FromSeconds(_a.ToplamSureSaniye));
        var bitis = DateTimeOffset.UtcNow.AddSeconds(_a.ToplamSureSaniye);

        try
        {
            for (int p = 0; p < parcalar.Count; p++)
            {
                var anahtar = ParcaAnahtari(parcalar[p], uzunluk, parcalar.Count);
                if (_parcalar.TryGet(anahtar, out var onceki, out var oncekiElenen, out var oncekiToplam))
                {
                    cumleler.AddRange(onceki);
                    elenen += oncekiElenen;
                    toplam += oncekiToplam;
                    continue;
                }

                var kullanici = OzetIstemi.KullaniciIstemi(baslik, parcalar[p], uzunluk, parcalar.Count, p + 1);
                var token = TahminiToken(OzetIstemi.SistemIstemi.Length + kullanici.Length, uzunluk, parcalar.Count);
                var kalan = bitis - DateTimeOffset.UtcNow;
                if (kalan <= TimeSpan.Zero || !await _butce.AyirAsync(token, kalan - TimeSpan.FromSeconds(15), sure.Token))
                    return Yedek($"Dakikalık token sınırı ({_a.DakikalikTokenSiniri}) bu istekte aşılacaktı; " +
                                 $"{p}/{parcalar.Count} parça hazır, kalanlar sonraki istekte denenecek.", elenenler);

                var cevap = await _model.TamamlaAsync(OzetIstemi.SistemIstemi, kullanici, sure.Token);
                var ham = OzetIstemi.Cozumle(cevap);
                if (ham.Count == 0) return Yedek("Model cevabı çözümlenemedi (bozuk ya da boş JSON).", elenenler);

                var parcaCumleleri = new List<OzetCumlesi>();
                int parcaElenen = 0;
                foreach (var c in ham)
                {
                    var d = _dogrulayici.Dogrula(c, kaynak);
                    if (!d.Gecerli)
                    {
                        parcaElenen++;
                        elenenler.Add(new ElenenOzetCumlesi(c, d.Neden, d.Aciklama));
                        _logger.LogInformation("Özet cümlesi elendi ({Neden}): {Aciklama} Cümle: {Cumle}",
                            d.Neden, d.Aciklama, Kisa(c.Text));
                        continue;
                    }
                    parcaCumleleri.Add(new OzetCumlesi(Temizle(c.Text!), TekSatir(c.Quote!)));
                }

                toplam += ham.Count;
                elenen += parcaElenen;
                cumleler.AddRange(parcaCumleleri);
                // Yalnızca güvenilir parça saklanır; çoğu elenen parça bir sonraki istekte yeniden üretilir
                if (parcaElenen * 2 <= ham.Count)
                    _parcalar.Ekle(anahtar, parcaCumleleri, parcaElenen, ham.Count, TimeSpan.FromMinutes(_a.ParcaOnbellekDakika));
            }
        }
        catch (SaglayiciKullanilamazException ex)
        {
            return Yedek(ex.Message, elenenler);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return Yedek($"Groq {_a.ToplamSureSaniye} saniyede cevap vermedi (zaman aşımı).", elenenler);
        }

        if (toplam == 0 || cumleler.Count == 0)
            return Yedek("Doğrulamadan geçen özet cümlesi yok.", elenenler);
        if (elenen * 2 > toplam)
            return Yedek($"Özet cümlelerinin yarısından fazlası elendi ({elenen}/{toplam}).", elenenler);

        // Aynı cümle iki parçadan gelirse bir kez okunur
        var tekil = cumleler.DistinctBy(c => KartDogrulayici.Normalize(c.Metin)).ToList();
        if (elenen > 0)
            _logger.LogInformation("{Model} özeti: {Elenen}/{Toplam} cümle uydurma kontrolünden geçemedi ve çıkarıldı.",
                _model.Ad, elenen, toplam);
        return new GroqOzetSonucu(OzetKaynagiTuru.Groq, string.Join(" ", tekil.Select(c => c.Metin)), tekil, elenenler, null);
    }

    private GroqOzetSonucu Yedek(string neden, IReadOnlyList<ElenenOzetCumlesi> elenenler)
    {
        _logger.LogWarning("Groq özeti kullanılmadı, TextRank özetine dönülüyor: {Neden}", neden);
        return GroqOzetSonucu.Yedek(neden, elenenler);
    }

    /// <summary>Girdi + sistem istemi + çıktı payı (gpt-oss'un düşük seviyeli akıl yürütmesi dahil).</summary>
    private int TahminiToken(int istemKarakter, SummaryLength uzunluk, int parcaSayisi)
    {
        int girdi = (int)Math.Ceiling(istemKarakter / Math.Max(1.0, _a.TokenBasinaKarakter));
        var (_, enFazla) = OzetIstemi.ParcaCumleAraligi(uzunluk, parcaSayisi);
        // Cümle başına ~30 kelime metin + 30 kelime alıntı ≈ 120 token, akıl yürütme için 500 token pay
        return girdi + 500 + enFazla * 120;
    }

    /// <summary>Metni en fazla <paramref name="enFazla"/> karakterlik parçalara satır ya da kelime sınırından böler.</summary>
    internal static List<string> Parcala(string metin, int enFazla)
    {
        var sonuc = new List<string>();
        var kalan = metin;
        while (kalan.Length > enFazla)
        {
            var parca = GroqIstek.Kisalt(kalan, enFazla);
            sonuc.Add(parca.Trim());
            kalan = kalan[parca.Length..].TrimStart();
        }
        if (kalan.Trim().Length > 0) sonuc.Add(kalan.Trim());
        return sonuc;
    }

    private static string ParcaAnahtari(string parca, SummaryLength uzunluk, int parcaSayisi) =>
        $"{uzunluk}:{parcaSayisi}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(parca)))}";

    /// <summary>Kulakla dinlenecek cümle: madde işareti ve parantez kalmaz, tek satır, sonunda nokta.</summary>
    internal static string Temizle(string s)
    {
        var t = TekSatir(MaddeIsareti.Replace(s.Trim(), ""));
        t = Parantez.Replace(t, m => m.Groups[1].Value.Trim().Length == 0 ? "" : ", " + m.Groups[1].Value.Trim() + ",");
        t = t.Replace(",,", ",").Replace(",.", ".").Replace(" ,", ",").Trim().TrimEnd(',').Trim();
        if (t.Length > 0 && !".!?".Contains(t[^1])) t += ".";
        return t;
    }

    private static string TekSatir(string s) => Bosluk.Replace(s, " ").Trim();

    private static string Kisa(string? s) => s is null ? "" : s.Length <= 120 ? s : s[..120] + "…";
}
