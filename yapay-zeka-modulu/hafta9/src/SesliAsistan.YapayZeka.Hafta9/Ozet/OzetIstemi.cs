using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.YapayZeka.Hafta9.Ozet;

/// <summary>Modelin döndürdüğü işlenmemiş özet cümlesi (doğrulamadan önce).</summary>
public record HamOzetCumlesi(
    [property: JsonPropertyName("text")] string? Text,
    [property: JsonPropertyName("quote")] string? Quote);

/// <summary>
/// Groq sesli özet istemi. Kart istemindeki kaynak kısıtlamayı özete uygular: yalnızca bölüm metni kullanılır ve
/// her özet cümlesi dayandığı alıntıyla gelir. İstem tek başına yeterli sayılmaz; <see cref="OzetDogrulayici"/>
/// her cümleyi kod tarafında denetler.
/// </summary>
public static class OzetIstemi
{
    /// <summary>Uzunluk başına hedef cümle aralığı. Aralıklar çakışmaz, böylece üç uzunluk belirgin biçimde ayrılır.</summary>
    public static (int EnAz, int EnFazla) CumleAraligi(SummaryLength uzunluk) => uzunluk switch
    {
        SummaryLength.Short => (2, 3),
        SummaryLength.Detailed => (10, 14),
        _ => (5, 7)
    };

    /// <summary>Bölüm parçalara bölündüyse hedef cümle sayısı parçalara paylaştırılır (her parçaya en az 1).</summary>
    public static (int EnAz, int EnFazla) ParcaCumleAraligi(SummaryLength uzunluk, int parcaSayisi)
    {
        var (enAz, enFazla) = CumleAraligi(uzunluk);
        if (parcaSayisi <= 1) return (enAz, enFazla);
        int a = Math.Max(1, (int)Math.Ceiling((double)enAz / parcaSayisi));
        int b = Math.Max(a, (int)Math.Ceiling((double)enFazla / parcaSayisi));
        return (a, b);
    }

    private static string UzunlukTarifi(SummaryLength uzunluk) => uzunluk switch
    {
        SummaryLength.Short => "Yalnızca bölümün ana fikrini ver. Ayrıntı ve örnek ekleme.",
        SummaryLength.Detailed => "Ana fikrin yanında önemli ayrıntıları, tanımları ve metindeki örnekleri de anlat.",
        _ => "Ana fikri ve en önemli birkaç noktayı anlat. Küçük ayrıntılara girme."
    };

    public const string SistemIstemi = @"Sen Türkçe ders notlarını dinlenecek kısa bir sesli özete dönüştüren bir eğitim asistanısın.
KURALLAR:
1. Yalnızca verilen bölüm metnini kullan. Dış bilgi ekleme. Metinde geçmeyen tanım, örnek, tarih, sayı, yüzde, kişi, kurum ya da kısaltma yazma.
2. Türkçe yaz. Cümleler kısa ve kulakla kolayca anlaşılır olsun; her cümle en fazla 20 kelime olsun.
3. Madde işareti, numaralı liste, parantez, tablo, emoji ya da Markdown kullanma. Düz cümleler yaz.
4. Metindeki olumsuz ifadeleri olumluya, olumlu ifadeleri olumsuza çevirme.
5. Sayıları, yüzdeleri, tarihleri, özel isimleri ve kısaltmaları metinde yazıldığı gibi yaz.
6. Her cümlenin quote alanına, o cümlenin dayandığı yeri bölüm metninden HARFİ HARFİNE kopyala. Cümlede geçen her sayı, yüzde ve tarih bu alıntıda da geçmeli. Alıntı en fazla 30 kelime olsun, araya üç nokta koyma.
7. Yalnızca şu JSON biçiminde cevap ver, başka hiçbir şey yazma:
{""sentences"":[{""text"":""..."",""quote"":""...""}]}";

    public static string KullaniciIstemi(string? bolumBasligi, string bolumMetni, SummaryLength uzunluk, int parcaSayisi = 1, int parcaNo = 1)
    {
        var (enAz, enFazla) = ParcaCumleAraligi(uzunluk, parcaSayisi);
        var parca = parcaSayisi > 1 ? $" Bu metin bölümün {parcaNo}/{parcaSayisi}. parçasıdır; yalnızca bu parçayı özetle." : "";
        var baslik = string.IsNullOrWhiteSpace(bolumBasligi) ? "" : $"Bölüm başlığı: {bolumBasligi}\n\n";
        return $"{baslik}Bölüm metni:\n\"\"\"\n{bolumMetni}\n\"\"\"\n\n" +
               $"Bu metni {enAz}-{enFazla} cümleyle özetle. {UzunlukTarifi(uzunluk)}{parca} Yalnızca bu metni kullan.";
    }

    /// <summary>Model cevabındaki JSON'u okur. Kod bloğu içinde gelse de çalışır. Bozuksa sağlam cümleleri kurtarır, hiç yoksa boş döner.</summary>
    public static IReadOnlyList<HamOzetCumlesi> Cozumle(string? cevap)
    {
        if (string.IsNullOrWhiteSpace(cevap)) return [];
        int bas = cevap.IndexOf('{'), son = cevap.LastIndexOf('}');
        if (bas < 0 || son <= bas) return [];
        try
        {
            using var doc = JsonDocument.Parse(cevap[bas..(son + 1)]);
            if (!doc.RootElement.TryGetProperty("sentences", out var cumleler) || cumleler.ValueKind != JsonValueKind.Array)
                return [];
            return cumleler.EnumerateArray()
                .Where(c => c.ValueKind == JsonValueKind.Object)
                .Select(c => c.Deserialize<HamOzetCumlesi>()!)
                .ToList();
        }
        catch (JsonException)
        {
            return TekTekCozumle(cevap);
        }
    }

    private static readonly Regex CumleNesnesi = new(@"\{[^{}]*""text""[^{}]*\}", RegexOptions.Compiled);

    private static List<HamOzetCumlesi> TekTekCozumle(string cevap)
    {
        var sonuc = new List<HamOzetCumlesi>();
        foreach (Match m in CumleNesnesi.Matches(cevap))
        {
            try
            {
                if (JsonSerializer.Deserialize<HamOzetCumlesi>(m.Value) is { } c) sonuc.Add(c);
            }
            catch (JsonException)
            {
                // Bozuk cümle atlanır
            }
        }
        return sonuc;
    }
}
