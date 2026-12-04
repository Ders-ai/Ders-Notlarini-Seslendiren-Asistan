using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Speech;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.YapayZeka.Hafta8.Ozet;

public interface IBaslikliOzetleyici
{
    string Ozetle(string metin, string? baslik, SummaryLength uzunluk);
}

public class OzetAgirliklari
{
    /// <summary>Bölümün ilk cümlesine eklenen ağırlık (ders notlarında konu genelde ilk cümlede tanımlanır).</summary>
    public double IlkCumle { get; set; } = 0.6;
    /// <summary>2. ve 3. cümleye eklenen ağırlık.</summary>
    public double BasCumleleri { get; set; } = 0.25;
    /// <summary>Başlıktaki kelimelerin tamamını içeren cümleye eklenen ağırlık (kısmi içerenlere orantılı).</summary>
    public double Baslik { get; set; } = 0.5;
}

/// <summary>
/// TextRank + konum ve başlık ağırlığı. Uygulamadaki TextRankSummarizer ile aynı benzerlik, PageRank,
/// uzunluk oranları ve bağlam kuralı kullanılır; tek fark son puanın
/// (TextRank / en yüksek TextRank) + konum ağırlığı + başlık ağırlığı olmasıdır. Puan normalleştirildiği için
/// ağırlıklar metnin uzunluğundan bağımsız aynı etkiyi yapar; ağırlıklar 0 olursa seçim uygulamadakiyle aynıdır.
/// Kısa özette tek cümle seçildiği için bu cümlenin konuyu tanımlayan cümle olması özellikle önemlidir.
/// </summary>
public class KonumAgirlikliOzetleyici : IBaslikliOzetleyici, ITextRankSummarizer
{
    private static readonly string[] BaglamOnekleri =
    [
        "bu ", "şu ", "o ", "bunlar ", "şunlar ", "onlar ", "bunun ", "şunun ", "onun ",
        "böylece ", "bu nedenle ", "bu sebeple ", "yukarıdaki ", "yukarıda belirtilen ", "söz konusu "
    ];

    private readonly OzetAgirliklari _a;

    public KonumAgirlikliOzetleyici(OzetAgirliklari? agirliklar = null) => _a = agirliklar ?? new OzetAgirliklari();

    public string Summarize(string text, SummaryLength length) => Ozetle(text, null, length);

    public string Ozetle(string metin, string? baslik, SummaryLength uzunluk)
    {
        if (string.IsNullOrWhiteSpace(metin)) return string.Empty;
        var cumleler = TextChunker.SplitIntoSentences(metin.Trim());
        if (cumleler.Count <= 1) return metin.Trim();

        var puan = Puanla(cumleler, baslik);
        int n = cumleler.Count;
        double oran = uzunluk switch { SummaryLength.Short => 0.10, SummaryLength.Detailed => 0.35, _ => 0.20 };
        int hedef = Math.Min(n, Math.Max(1, (int)Math.Ceiling(n * oran)));

        var secilen = puan.Select((p, i) => (p, i)).OrderByDescending(x => x.p).ThenBy(x => x.i)
            .Take(hedef).Select(x => x.i).ToHashSet();

        var genis = new HashSet<int>(secilen);
        foreach (var i in secilen)
        {
            if (i == 0 || genis.Contains(i - 1)) continue;
            var kucuk = cumleler[i].Trim().ToLowerInvariant();
            if (BaglamOnekleri.Any(o => kucuk.StartsWith(o, StringComparison.OrdinalIgnoreCase))) genis.Add(i - 1);
        }
        return string.Join(" ", genis.OrderBy(i => i).Select(i => cumleler[i]));
    }

    internal double[] Puanla(IReadOnlyList<string> cumleler, string? baslik)
    {
        int n = cumleler.Count;
        var tokenlar = cumleler.Select(TextRankSummarizer.TokenizeAndStem).ToList();
        var benzerlik = new double[n, n];
        var derece = new double[n];
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                var s = Benzerlik(tokenlar[i], tokenlar[j]);
                benzerlik[i, j] = benzerlik[j, i] = s;
                derece[i] += s;
                derece[j] += s;
            }

        var tr = Enumerable.Repeat(1.0, n).ToArray();
        for (int it = 0; it < 30; it++)
        {
            var yeni = new double[n];
            double fark = 0;
            for (int i = 0; i < n; i++)
            {
                double t = 0;
                for (int j = 0; j < n; j++)
                    if (i != j && derece[j] > 0) t += benzerlik[j, i] / derece[j] * tr[j];
                yeni[i] = 0.15 + 0.85 * t;
                fark = Math.Max(fark, Math.Abs(yeni[i] - tr[i]));
            }
            tr = yeni;
            if (fark < 0.0001) break;
        }

        var baslikKokleri = string.IsNullOrWhiteSpace(baslik)
            ? new HashSet<string>()
            : TextRankSummarizer.TokenizeAndStem(baslik);

        var enYuksek = tr.Max();
        var sonuc = new double[n];
        for (int i = 0; i < n; i++)
        {
            double konum = i == 0 ? _a.IlkCumle : i <= 2 ? _a.BasCumleleri : 0;
            double bas = baslikKokleri.Count == 0 ? 0
                : _a.Baslik * tokenlar[i].Count(baslikKokleri.Contains) / baslikKokleri.Count;
            sonuc[i] = (enYuksek > 0 ? tr[i] / enYuksek : 0) + konum + bas;
        }
        return sonuc;
    }

    private static double Benzerlik(HashSet<string> a, HashSet<string> b)
    {
        if (a.Count == 0 || b.Count == 0) return 0;
        int ortak = a.Count(b.Contains);
        if (ortak == 0) return 0;
        double norm = Math.Log(a.Count) + Math.Log(b.Count);
        return norm > 0 ? ortak / norm : 0;
    }
}
