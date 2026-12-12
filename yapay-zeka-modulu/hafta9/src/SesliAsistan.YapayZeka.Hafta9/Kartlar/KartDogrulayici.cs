using System.Globalization;
using System.Text.RegularExpressions;
using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Hafta9.Kartlar;

public enum KartRetNedeni
{
    Yok,
    OnYuzBos,
    OnYuzCokUzun,
    ArkaYuzBos,
    AlintiYok,
    AlintiMetindeYok,
    DisBilgi
}

public record KartDogrulamaSonucu(bool Gecerli, KartRetNedeni Neden, string Aciklama)
{
    public static readonly KartDogrulamaSonucu Tamam = new(true, KartRetNedeni.Yok, "");
}

/// <summary>
/// Modelin ürettiği kartı istemdeki kurallara göre kontrol eder. İstem modele kuralları söyler;
/// bu sınıf kurallara gerçekten uyulup uyulmadığını kod tarafında denetler.
/// </summary>
public class KartDogrulayici
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Regex Bosluk = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex Sayi = new(@"\d+(?:[.,]\d+)?", RegexOptions.Compiled);

    /// <summary>Arka yüzdeki anlamlı kelime köklerinin en az bu oranı bölüm metninde geçmelidir.</summary>
    public double EnAzKaynakOrani { get; init; } = 0.7;

    public KartDogrulamaSonucu Dogrula(HamKart kart, string bolumMetni)
    {
        var on = kart.Front?.Trim() ?? "";
        var arka = kart.Back?.Trim() ?? "";
        var alinti = kart.Quote?.Trim() ?? "";

        if (on.Length == 0) return Ret(KartRetNedeni.OnYuzBos, "Ön yüz boş.");
        int kelime = KelimeSay(on);
        if (kelime > KartIstemi.OnYuzKelimeSiniri)
            return Ret(KartRetNedeni.OnYuzCokUzun, $"Ön yüz {kelime} kelime (sınır {KartIstemi.OnYuzKelimeSiniri}).");
        if (arka.Length == 0) return Ret(KartRetNedeni.ArkaYuzBos, "Arka yüz boş.");

        if (alinti.Length == 0) return Ret(KartRetNedeni.AlintiYok, "Kaynak alıntısı yok.");
        var metinN = Normalize(bolumMetni);
        if (!metinN.Contains(Normalize(alinti), StringComparison.Ordinal))
            return Ret(KartRetNedeni.AlintiMetindeYok, "Alıntı bölüm metninde birebir geçmiyor.");

        // Dış bilgi: arka yüzde metinde olmayan sayı (tarih, yüzde vb.) ya da çok sayıda yabancı kelime
        var metinSayilari = Sayi.Matches(bolumMetni).Select(m => m.Value.Replace(',', '.')).ToHashSet();
        var yabanciSayi = Sayi.Matches(arka).Select(m => m.Value.Replace(',', '.')).FirstOrDefault(s => !metinSayilari.Contains(s));
        if (yabanciSayi is not null)
            return Ret(KartRetNedeni.DisBilgi, $"Arka yüzdeki '{yabanciSayi}' bölüm metninde geçmiyor.");

        var metinKokleri = TextRankSummarizer.TokenizeAndStem(bolumMetni);
        var arkaKokleri = TextRankSummarizer.TokenizeAndStem(arka);
        if (arkaKokleri.Count > 0)
        {
            double oran = (double)arkaKokleri.Count(metinKokleri.Contains) / arkaKokleri.Count;
            if (oran < EnAzKaynakOrani)
                return Ret(KartRetNedeni.DisBilgi, $"Arka yüzdeki kelimelerin yalnızca %{oran * 100:0}'i bölüm metninde geçiyor.");
        }
        return KartDogrulamaSonucu.Tamam;
    }

    public static int KelimeSay(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>Küçük harf, tek boşluk, tırnak ve sondaki noktalama olmadan karşılaştırma biçimi.</summary>
    internal static string Normalize(string s)
    {
        var k = s.Replace('’', '\'').Replace('‘', '\'').Replace('“', '"').Replace('”', '"')
                 .Replace("\"", "").ToLower(Tr);
        k = Bosluk.Replace(k, " ").Trim();
        return k.TrimEnd('.', '!', '?', ';', ':', ' ');
    }

    private static KartDogrulamaSonucu Ret(KartRetNedeni n, string a) => new(false, n, a);
}
