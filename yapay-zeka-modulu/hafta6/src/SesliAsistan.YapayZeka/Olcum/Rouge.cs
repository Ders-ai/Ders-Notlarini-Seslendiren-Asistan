using System.Globalization;
using System.Text.RegularExpressions;
using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Olcum;

public record RougeSkoru(double Kesinlik, double Duyarlilik, double F1);

/// <summary>
/// ROUGE-1 (tek kelime örtüşmesi) ve ROUGE-L (en uzun ortak alt dizi) hesapları.
/// Türkçe eklemeli bir dil olduğu için isteğe bağlı olarak kelimeler F5 kökü ile karşılaştırılır
/// ("hücrenin" ile "hücre" eşleşir).
/// </summary>
public static class Rouge
{
    private static readonly Regex Kelime = new(@"[\p{L}\p{Nd}]+", RegexOptions.Compiled);
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public static IReadOnlyList<string> Parcala(string metin, bool kok)
    {
        if (string.IsNullOrWhiteSpace(metin)) return Array.Empty<string>();
        return Kelime.Matches(metin.ToLower(Tr))
            .Select(m => kok ? KeyTermExtractor.GetF5Stem(m.Value) : m.Value)
            .ToList();
    }

    public static RougeSkoru Rouge1(string aday, string referans, bool kok = true)
        => Rouge1(Parcala(aday, kok), Parcala(referans, kok));

    public static RougeSkoru Rouge1(IReadOnlyList<string> aday, IReadOnlyList<string> referans)
    {
        if (aday.Count == 0 || referans.Count == 0) return new RougeSkoru(0, 0, 0);
        var refSay = referans.GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
        var adaySay = aday.GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
        int ortak = adaySay.Sum(kv => refSay.TryGetValue(kv.Key, out var r) ? Math.Min(kv.Value, r) : 0);
        return Skor(ortak, aday.Count, referans.Count);
    }

    public static RougeSkoru RougeL(string aday, string referans, bool kok = true)
        => RougeL(Parcala(aday, kok), Parcala(referans, kok));

    public static RougeSkoru RougeL(IReadOnlyList<string> aday, IReadOnlyList<string> referans)
    {
        if (aday.Count == 0 || referans.Count == 0) return new RougeSkoru(0, 0, 0);
        return Skor(Lcs(aday, referans), aday.Count, referans.Count);
    }

    internal static int Lcs(IReadOnlyList<string> a, IReadOnlyList<string> b)
    {
        var onceki = new int[b.Count + 1];
        var simdiki = new int[b.Count + 1];
        for (int i = 1; i <= a.Count; i++)
        {
            for (int j = 1; j <= b.Count; j++)
                simdiki[j] = a[i - 1] == b[j - 1] ? onceki[j - 1] + 1 : Math.Max(onceki[j], simdiki[j - 1]);
            (onceki, simdiki) = (simdiki, onceki);
            Array.Clear(simdiki);
        }
        return onceki[b.Count];
    }

    private static RougeSkoru Skor(int ortak, int adayUzunluk, int refUzunluk)
    {
        if (ortak == 0) return new RougeSkoru(0, 0, 0);
        double p = (double)ortak / adayUzunluk;
        double r = (double)ortak / refUzunluk;
        return new RougeSkoru(p, r, 2 * p * r / (p + r));
    }
}
