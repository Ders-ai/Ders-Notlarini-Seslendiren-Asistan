using System.Text.RegularExpressions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Speech;
using SesliAsistan.Entities.Enums;
using SesliAsistan.YapayZeka.Hafta8.Ozet;

namespace SesliAsistan.YapayZeka.Hafta9.Ozet;

public class ParagrafOzetAgirliklari
{
    /// <summary>Paragrafın ilk ve son cümlesinin puanına eklenen oran (0,20 = %20 bonus).</summary>
    public double ParagrafBonusu { get; set; } = 0.20;
    /// <summary>Bölümün ilk cümlesine eklenen ağırlık (Hafta 8'den; konu genelde ilk cümlede tanımlanır).</summary>
    public double BolumIlkCumle { get; set; } = 0.6;
    /// <summary>Başlık kelimelerinin tamamını içeren cümleye eklenen ağırlık (Hafta 8'den).</summary>
    public double Baslik { get; set; } = 0.5;
}

/// <summary>
/// Hafta 9 kısa özet iyileştirmesi. Hafta 8'deki <see cref="KonumAgirlikliOzetleyici"/> yalnızca bölümün ilk
/// cümlelerini öne çıkarıyordu. Ders notlarında paragrafın ana fikri genelde ilk cümlede verilir, son cümlede de
/// toparlanır. TextRank ise kelime benzerliği yüksek olan ortadaki ayrıntı cümlelerini seçebiliyordu.
///
/// puan = (TextRank / en yüksek TextRank + bölüm ilk cümle ağırlığı + başlık ağırlığı) × (1 + paragraf bonusu)
/// Paragraf bonusu yalnızca paragrafın ilk ve son cümlesine uygulanır.
///
/// Üç uzunluk aynı sıralamadan farklı sayıda cümle aldığı için kısa özetteki her cümle orta özette,
/// orta özetteki her cümle detaylı özette de yer alır (tutarlılık).
/// </summary>
public class ParagrafAgirlikliOzetleyici : IBaslikliOzetleyici, ITextRankSummarizer
{
    private static readonly string[] BaglamOnekleri =
    [
        "bu ", "şu ", "o ", "bunlar ", "şunlar ", "onlar ", "bunun ", "şunun ", "onun ",
        "böylece ", "bu nedenle ", "bu sebeple ", "yukarıdaki ", "yukarıda belirtilen ", "söz konusu "
    ];

    private static readonly Regex BosSatir = new(@"\r?\n\s*\r?\n", RegexOptions.Compiled);
    private static readonly Regex TekSatir = new(@"\r?\n", RegexOptions.Compiled);

    private readonly ParagrafOzetAgirliklari _a;

    public ParagrafAgirlikliOzetleyici(ParagrafOzetAgirliklari? agirliklar = null)
        => _a = agirliklar ?? new ParagrafOzetAgirliklari();

    public string Summarize(string text, SummaryLength length) => Ozetle(text, null, length);

    public string Ozetle(string metin, string? baslik, SummaryLength uzunluk)
    {
        if (string.IsNullOrWhiteSpace(metin)) return string.Empty;
        var cumleler = Cumlele(metin);
        if (cumleler.Count == 0) return string.Empty;
        if (cumleler.Count == 1) return cumleler[0].Metin;

        var secilen = Sec(cumleler, baslik, uzunluk);
        return string.Join(" ", secilen.Select(i => cumleler[i].Metin));
    }

    /// <summary>Seçilen cümlelerin sıra numaraları (metindeki sırayla).</summary>
    internal IReadOnlyList<int> Sec(IReadOnlyList<ParagrafCumlesi> cumleler, string? baslik, SummaryLength uzunluk)
    {
        int n = cumleler.Count;
        var puan = Puanla(cumleler, baslik);
        double oran = uzunluk switch { SummaryLength.Short => 0.10, SummaryLength.Detailed => 0.35, _ => 0.20 };
        int hedef = Math.Min(n, Math.Max(1, (int)Math.Ceiling(n * oran)));

        var secilen = puan.Select((p, i) => (p, i)).OrderByDescending(x => x.p).ThenBy(x => x.i)
            .Take(hedef).Select(x => x.i).ToHashSet();

        // Bağlam kuralı: "Bu nedenle ..." gibi başlayan cümle tek başına anlaşılmaz, önceki cümle de eklenir.
        var genis = new HashSet<int>(secilen);
        foreach (var i in secilen)
        {
            if (i == 0 || genis.Contains(i - 1)) continue;
            var kucuk = cumleler[i].Metin.Trim().ToLowerInvariant();
            if (BaglamOnekleri.Any(o => kucuk.StartsWith(o, StringComparison.OrdinalIgnoreCase))) genis.Add(i - 1);
        }
        return genis.OrderBy(i => i).ToList();
    }

    /// <summary>Metni paragraflara, paragrafları cümlelere böler. Boş satır yoksa her satır bir paragraf sayılır.</summary>
    internal static List<ParagrafCumlesi> Cumlele(string metin)
    {
        var paragraflar = BosSatir.Split(metin.Trim());
        if (paragraflar.Length == 1) paragraflar = TekSatir.Split(metin.Trim());

        var sonuc = new List<ParagrafCumlesi>();
        int p = 0;
        foreach (var paragraf in paragraflar)
        {
            var c = TextChunker.SplitIntoSentences(paragraf.Replace('\n', ' ').Replace('\r', ' ').Trim())
                .Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            if (c.Count == 0) continue;
            for (int i = 0; i < c.Count; i++)
                sonuc.Add(new ParagrafCumlesi(c[i], p, i == 0, i == c.Count - 1));
            p++;
        }
        return sonuc;
    }

    internal double[] Puanla(IReadOnlyList<ParagrafCumlesi> cumleler, string? baslik)
    {
        int n = cumleler.Count;
        var tokenlar = cumleler.Select(c => TextRankSummarizer.TokenizeAndStem(c.Metin)).ToList();
        var tr = TextRank(tokenlar);

        var baslikKokleri = string.IsNullOrWhiteSpace(baslik)
            ? new HashSet<string>()
            : TextRankSummarizer.TokenizeAndStem(baslik);

        var enYuksek = tr.Max();
        var sonuc = new double[n];
        for (int i = 0; i < n; i++)
        {
            double temel = (enYuksek > 0 ? tr[i] / enYuksek : 0)
                           + (i == 0 ? _a.BolumIlkCumle : 0)
                           + (baslikKokleri.Count == 0 ? 0
                               : _a.Baslik * tokenlar[i].Count(baslikKokleri.Contains) / baslikKokleri.Count);
            bool sinir = cumleler[i].ParagrafBasi || cumleler[i].ParagrafSonu;
            sonuc[i] = sinir ? temel * (1 + _a.ParagrafBonusu) : temel;
        }
        return sonuc;
    }

    /// <summary>Uygulamadaki TextRankSummarizer ile aynı benzerlik ve PageRank (d = 0,85).</summary>
    private static double[] TextRank(IReadOnlyList<HashSet<string>> tokenlar)
    {
        int n = tokenlar.Count;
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
        return tr;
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

internal record ParagrafCumlesi(string Metin, int Paragraf, bool ParagrafBasi, bool ParagrafSonu);
