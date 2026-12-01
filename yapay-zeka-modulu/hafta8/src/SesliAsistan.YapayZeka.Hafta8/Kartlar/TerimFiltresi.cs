using System.Globalization;
using System.Text.RegularExpressions;
using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Hafta8.Kartlar;

/// <summary>
/// Anahtar terim çıkarıcının ürettiği, terim olmayan adayları eler:
/// - Fiil çekimleri ve zarf-fiiller ("çalışırken", "inceleyelim", "kullanılarak", "gösterilmektedir")
/// - Ders notunun kendisini anlatan genel kelimeler ("ders", "hafta", "notları", "konuyu")
/// Çok kelimeli terimde son kelime fiil ise ("özelliklerini inceleyelim") terim elenir.
/// </summary>
public class TerimFiltresi : IKeyTermExtractor
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly Regex FiilEki = new(
        "(?:" + string.Join("|",
            "[ıiuü]rken", "[ae]rken", "iken",                 // -ken (çalışırken, okurken); "değişken" elenmez
            "[ae]l[ıi]m",                                       // -elim/-alım (inceleyelim)
            "[ıiuü]yor(?:[ıiuü]z|sunuz|lar|du|sa)?",           // -iyor (gösteriyor)
            "m[ae]kt[ae](?:d[ıi]r|yd[ıi])?",                   // -mekte(dir)
            "m[ae]k",                                           // -mek/-mak (mastar)
            "[ae]r[ae]k",                                       // -erek/-arak
            "[ae]c[ae]k(?:t[ıi]r)?",                            // -ecek/-acak
            "m[ıiuü]şt[ıiuü]r",                                 // -miştir ("mantık", "matematik" elenmesin diye -dık/-tık yok)
            "l[ae]r[ıi]m[ıi]z",                                 // -lerimiz
            "[dt][ıiuü]r",                                      // ek-fiil -dır/-tir ("biçimidir"); terim ek-fiil almaz
            "[ıiuü]n[ıiuü]z", "[ıiuü]yor[ıiuü]z")
        + ")$", RegexOptions.Compiled);

    // Kısa kelimelerde yanlış eşleşmeyi önlemek için en az bu uzunluktaki kelimelere fiil kuralı uygulanır
    private const int FiilKuraliEnAzUzunluk = 6;

    // Geniş zaman (-ır/-ir/-ur/-ür): yalnızca uzun kelimelerde ("karşılaştırır", "dönüştürür");
    // "zincir" gibi kısa isimler elenmesin diye
    private static readonly Regex GenisZaman = new("[^aeıioöuü][ıiuü]r$", RegexOptions.Compiled);
    private const int GenisZamanEnAzUzunluk = 9;

    private static readonly HashSet<string> GenelKelimeler = new(StringComparer.OrdinalIgnoreCase)
    {
        "ders", "dersi", "dersin", "dersleri", "hafta", "haftası", "not", "notu", "notları", "notlar",
        "konu", "konusu", "konuyu", "konular", "konuları", "bölüm", "bölümü", "bölümde", "örnek", "örneği",
        "örnekler", "şekil", "şekilde", "tablo", "tabloda", "özellik", "özellikleri", "özelliklerini",
        "öğrenci", "öğrenciler", "giriş", "sonuç", "özet", "üniversite", "üniversitesi", "sayfa", "soru", "sorular",
        "şimdi", "önemli", "genel", "farklı", "çeşitli", "temel", "yeni", "aynı", "ilk", "son"
    };

    private readonly IKeyTermExtractor _ic;

    public TerimFiltresi(IKeyTermExtractor ic) => _ic = ic;

    public IReadOnlyList<KeyTerm> ExtractKeyTerms(string text, string? title = null,
        IReadOnlyList<string>? boldTerms = null, int maxTerms = 15)
    {
        // Elenecekler yüzünden liste kısalmasın diye fazladan aday istenir
        var adaylar = _ic.ExtractKeyTerms(text, title, boldTerms, maxTerms * 2);
        var kalin = new HashSet<string>(boldTerms ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        return adaylar.Where(t => kalin.Contains(t.Term) || TerimMi(t.Term)).Take(maxTerms).ToList();
    }

    internal static bool FiilMi(string kelime) =>
        (kelime.Length >= FiilKuraliEnAzUzunluk && FiilEki.IsMatch(kelime)) ||
        (kelime.Length >= GenisZamanEnAzUzunluk && GenisZaman.IsMatch(kelime));

    public static bool TerimMi(string terim)
    {
        if (string.IsNullOrWhiteSpace(terim)) return false;
        var kelimeler = Regex.Split(terim.Trim().ToLower(Tr), @"[^\p{L}0-9]+").Where(k => k.Length > 0).ToList();
        if (kelimeler.Count == 0) return false;
        if (kelimeler.All(GenelKelimeler.Contains)) return false;
        // Çok kelimeli terimin herhangi bir kelimesi fiilse ("çalışırken diziler") terim değildir
        if (kelimeler.Any(FiilMi)) return false;
        // Çok kelimeli terimde genel kelime terimi bozar ("biçimidir öğrenciler", "konuyu çalışırken")
        if (kelimeler.Count > 1 && kelimeler.Any(GenelKelimeler.Contains)) return false;
        return true;
    }
}
