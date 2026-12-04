using System.Text.Json.Serialization;
using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Hafta8.Vurgulama;

/// <summary>Bir cümlenin seste okunduğu zaman aralığı. JSON adları mobil uygulamanın kullanımına göredir.</summary>
public record CumleZamani(
    [property: JsonPropertyName("index")] int Sira,
    [property: JsonPropertyName("text")] string Cumle,
    [property: JsonPropertyName("startMs")] int BaslangicMs,
    [property: JsonPropertyName("endMs")] int BitisMs);

/// <param name="Tahmini">true ise zamanlar Azure kelime sınırlarından değil, ses süresinden tahmin edildi (Piper/mock).</param>
public record SesZamanlamasi(
    [property: JsonPropertyName("sentences")] IReadOnlyList<CumleZamani> Cumleler,
    [property: JsonPropertyName("durationMs")] int SureMs,
    [property: JsonPropertyName("estimated")] bool Tahmini)
{
    /// <summary>Oynatıcının o anki konumunda okunan cümle (yoksa -1).</summary>
    public int CumleBul(int konumMs)
    {
        for (int i = 0; i < Cumleler.Count; i++)
            if (konumMs >= Cumleler[i].BaslangicMs && konumMs < Cumleler[i].BitisMs) return i;
        return Cumleler.Count > 0 && konumMs >= Cumleler[^1].BitisMs ? Cumleler.Count - 1 : -1;
    }
}

/// <summary>Azure'un bildirdiği bir kelime: kelimenin kendisi ve seste başladığı an.</summary>
public record KelimeSiniri(string Kelime, int SesKonumuMs, int SureMs);

public static class CumleZamanlayici
{
    /// <summary>Tahminde her cümle sonundaki kısa duraklamanın karakter karşılığı.</summary>
    internal const int DuraklamaKarakteri = 6;

    /// <summary>
    /// Azure kelime sınırlarını cümlelere eşler. Kelimeler metinde sırayla aranır; SSML içindeki
    /// konum bilgisine güvenilmediği için eşleme kelimenin kendisi üzerinden yapılır.
    /// </summary>
    public static SesZamanlamasi KelimeSinirlarindan(string metin, IReadOnlyList<KelimeSiniri> sinirlar, int toplamSureMs)
    {
        var cumleler = TextChunker.SplitIntoSentences(metin ?? "");
        if (cumleler.Count == 0) return new SesZamanlamasi(Array.Empty<CumleZamani>(), toplamSureMs, false);
        if (sinirlar.Count == 0) return Tahmin(metin!, toplamSureMs);

        // Cümlelerin metindeki karakter aralıkları
        var araliklar = new List<(int Bas, int Son)>();
        int imlec = 0;
        foreach (var c in cumleler)
        {
            var bas = metin!.IndexOf(c, imlec, StringComparison.Ordinal);
            if (bas < 0) bas = imlec;
            araliklar.Add((bas, bas + c.Length));
            imlec = bas + c.Length;
        }

        // Her kelimenin metindeki konumu → hangi cümle
        var ilkSes = Enumerable.Repeat(-1, cumleler.Count).ToArray();
        var sonSes = Enumerable.Repeat(-1, cumleler.Count).ToArray();
        int arama = 0;
        foreach (var s in sinirlar)
        {
            if (string.IsNullOrWhiteSpace(s.Kelime)) continue;
            var konum = metin!.IndexOf(s.Kelime, arama, StringComparison.OrdinalIgnoreCase);
            if (konum < 0) continue; // normalleştirilmiş sayı vb. metinde birebir yok; atla
            arama = konum + s.Kelime.Length;
            var ci = araliklar.FindIndex(a => konum >= a.Bas && konum < a.Son);
            if (ci < 0) continue;
            if (ilkSes[ci] < 0) ilkSes[ci] = s.SesKonumuMs;
            sonSes[ci] = Math.Max(sonSes[ci], s.SesKonumuMs + s.SureMs);
        }

        // Eşleşmeyen cümlelerin başlangıcını komşulardan doldur
        var baslangic = new int[cumleler.Count];
        for (int i = 0; i < cumleler.Count; i++)
            baslangic[i] = ilkSes[i] >= 0 ? ilkSes[i] : (i == 0 ? 0 : Math.Max(baslangic[i - 1], sonSes[i - 1]));
        baslangic[0] = 0; // oynatıcı ilk cümleyi sesin başından itibaren vurgular

        var sonuc = new List<CumleZamani>();
        for (int i = 0; i < cumleler.Count; i++)
        {
            var bitis = i + 1 < cumleler.Count ? Math.Max(baslangic[i], baslangic[i + 1]) : Math.Max(toplamSureMs, baslangic[i]);
            sonuc.Add(new CumleZamani(i, cumleler[i], baslangic[i], bitis));
        }
        return new SesZamanlamasi(sonuc, toplamSureMs, false);
    }

    /// <summary>
    /// Kelime sınırı yoksa (Piper/mock): toplam ses süresi cümlelere karakter sayısı
    /// (+ cümle sonu duraklaması) oranında dağıtılır.
    /// </summary>
    public static SesZamanlamasi Tahmin(string metin, int toplamSureMs)
    {
        var cumleler = TextChunker.SplitIntoSentences(metin ?? "");
        if (cumleler.Count == 0) return new SesZamanlamasi(Array.Empty<CumleZamani>(), toplamSureMs, true);
        double toplamAgirlik = cumleler.Sum(c => c.Length + DuraklamaKarakteri);
        var sonuc = new List<CumleZamani>();
        double birikim = 0;
        for (int i = 0; i < cumleler.Count; i++)
        {
            var bas = (int)Math.Round(toplamSureMs * birikim / toplamAgirlik);
            birikim += cumleler[i].Length + DuraklamaKarakteri;
            var son = i == cumleler.Count - 1 ? toplamSureMs : (int)Math.Round(toplamSureMs * birikim / toplamAgirlik);
            sonuc.Add(new CumleZamani(i, cumleler[i], bas, son));
        }
        return new SesZamanlamasi(sonuc, toplamSureMs, true);
    }
}
