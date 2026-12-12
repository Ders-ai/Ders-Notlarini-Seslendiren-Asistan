using System.Text.Json;
using System.Text.Json.Serialization;

namespace SesliAsistan.YapayZeka.Hafta9.Kartlar;

/// <summary>Modelin döndürdüğü işlenmemiş kart (doğrulamadan önce).</summary>
public record HamKart(
    [property: JsonPropertyName("front")] string? Front,
    [property: JsonPropertyName("back")] string? Back,
    [property: JsonPropertyName("quote")] string? Quote);

/// <summary>
/// GenAI bilgi kartı istemi. 8. haftadaki değerlendirmede modelin arka yüze metinde geçmeyen bilgi
/// eklediği görüldü. Bu istemle üç kural getirildi:
/// 1) kaynak kısıtlama: yalnızca bölüm metninden üret, dış bilgi ekleme,
/// 2) ön yüz en fazla 12 kelime,
/// 3) arka yüzde kaynak cümleden birebir alıntı zorunlu.
/// İstem tek başına yeterli sayılmaz: <see cref="KartDogrulayici"/> aynı kuralları model cevabında da kontrol eder.
/// </summary>
public static class KartIstemi
{
    public const int OnYuzKelimeSiniri = 12;

    public static readonly string SistemIstemi = $@"Sen Türkçe ders notlarından bilgi kartı hazırlayan bir eğitim asistanısın.
KURALLAR:
1. Yalnızca verilen bölüm metninden üret, dış bilgi ekleme. Metinde geçmeyen tanım, örnek, tarih, sayı ya da isim yazma.
2. Ön yüz (front) en fazla {OnYuzKelimeSiniri} kelime olsun. Bir kavram adı ya da kısa bir soru yaz.
3. Arka yüz (back) kavramın metne dayanan kısa açıklaması olsun.
4. Her kartın quote alanına, arka yüzün dayandığı cümleyi bölüm metninden HARFİ HARFİNE kopyala. Alıntı zorunludur. Metinde birebir geçmeyen bir alıntı yazma.
5. Metin bir kavram için yeterli bilgi içermiyorsa o kavram için kart üretme.
6. Yalnızca Türkçe yaz.
7. Yalnızca şu JSON biçiminde cevap ver, başka hiçbir şey yazma:
{{""cards"":[{{""front"":""..."",""back"":""..."",""quote"":""...""}}]}}";

    public static string KullaniciIstemi(string bolumBasligi, string bolumMetni, int adet) =>
        $"Bölüm başlığı: {bolumBasligi}\n\nBölüm metni:\n\"\"\"\n{bolumMetni}\n\"\"\"\n\n" +
        $"Bu bölüm metninden en fazla {adet} bilgi kartı üret. Yalnızca bu metni kullan.";

    /// <summary>Model cevabındaki JSON'u okur. Kod bloğu (```json) içinde gelse de çalışır. Bozuksa boş liste döner.</summary>
    public static IReadOnlyList<HamKart> Cozumle(string? cevap)
    {
        if (string.IsNullOrWhiteSpace(cevap)) return [];
        int bas = cevap.IndexOf('{'), son = cevap.LastIndexOf('}');
        if (bas < 0 || son <= bas) return [];
        try
        {
            using var doc = JsonDocument.Parse(cevap[bas..(son + 1)]);
            if (!doc.RootElement.TryGetProperty("cards", out var kartlar) || kartlar.ValueKind != JsonValueKind.Array)
                return [];
            return kartlar.EnumerateArray()
                .Where(k => k.ValueKind == JsonValueKind.Object)
                .Select(k => k.Deserialize<HamKart>()!)
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
