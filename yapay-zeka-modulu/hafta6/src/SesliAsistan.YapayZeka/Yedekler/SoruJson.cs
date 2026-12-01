using System.Text.Json;
using System.Text.RegularExpressions;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Yedekler;

/// <summary>Groq ve Ollama için ortak istem (prompt) ve JSON çözümleme/eleme kuralları.</summary>
public static class SoruJson
{
    public const string SistemIstemi = @"Sen Türkçe ders notlarından sınav sorusu hazırlayan bir eğitim asistanısın.
KURALLAR:
1. Soruları, seçenekleri ve açıklamaları YALNIZCA TÜRKÇE yaz. İngilizce kelime kullanma.
2. YALNIZCA verilen metindeki bilgilere dayan; metinde olmayan bilgi ekleme.
3. Her soruda birbirinden farklı tam 4 seçenek olsun, yalnızca biri doğru olsun.
4. correctOptionIndex 0, 1, 2 veya 3 olsun.
5. explanation alanında doğru cevabın metindeki dayanağını kısaca yaz.
6. Yalnızca şu JSON biçiminde cevap ver, başka hiçbir şey yazma:
{""questions"":[{""questionText"":""..."",""options"":[""..."",""..."",""..."",""...""],""correctOptionIndex"":0,""explanation"":""...""}]}";

    public static string KullaniciIstemi(string bolumMetni, int adet, IReadOnlyCollection<string>? haricTut = null)
    {
        var s = $"Bölüm metni:\n{bolumMetni}\n\nBu metinden {adet} adet çoktan seçmeli soru üret.";
        if (haricTut is { Count: > 0 })
            s += "\nŞu sorulardan FARKLI sorular üret:\n- " + string.Join("\n- ", haricTut);
        return s;
    }

    private static readonly HashSet<string> IngilizceIsaretler = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "what", "which", "is", "are", "of", "following", "does", "how", "why", "who", "when",
        "and", "in", "to", "a", "an", "true", "false", "correct", "answer", "according", "text"
    };

    private static readonly HashSet<string> TurkceIsaretler = new(StringComparer.OrdinalIgnoreCase)
    {
        "ve", "bir", "bu", "hangisi", "hangisidir", "nedir", "aşağıdakilerden", "değildir", "için",
        "ile", "olarak", "göre", "doğru", "yanlış", "ne", "neden", "nasıl", "kaç", "en", "da", "de"
    };

    private static readonly Regex Kelime = new(@"\p{L}+", RegexOptions.Compiled);

    /// <summary>
    /// Yerel küçük modellerin bazen İngilizce cevap vermesine karşı basit sezgisel kontrol:
    /// Türkçe'ye özgü harf yoksa ve İngilizce işaret kelimeleri Türkçe olanlardan fazlaysa İngilizce sayılır.
    /// </summary>
    public static bool IngilizceGorunuyor(string metin)
    {
        if (string.IsNullOrWhiteSpace(metin)) return false;
        var kelimeler = Kelime.Matches(metin).Select(m => m.Value).ToList();
        if (kelimeler.Count == 0) return false;
        int ing = kelimeler.Count(k => IngilizceIsaretler.Contains(k));
        int tr = kelimeler.Count(k => TurkceIsaretler.Contains(k));
        bool turkceHarf = metin.IndexOfAny("çğıöşüÇĞİÖŞÜ".ToCharArray()) >= 0;
        if (turkceHarf) return ing >= 3 && ing > tr * 2;
        return ing > tr;
    }

    /// <summary>
    /// Model çıktısını çözümler; şemaya uymayan, İngilizce görünen ya da metne dayanmayan soruları eler.
    /// Geçersiz JSON'da boş liste döner (istisna atmaz).
    /// </summary>
    public static (List<QuizQuestionGeneratedDto> Gecerli, int Elenen) Cozumle(
        string? icerik, string kaynakMetin, IQuizValidator dogrulayici)
    {
        var gecerli = new List<QuizQuestionGeneratedDto>();
        int elenen = 0;
        if (string.IsNullOrWhiteSpace(icerik)) return (gecerli, 0);

        // Model JSON'u ``` blokları içinde ya da önünde açıklamayla dönebilir
        var bas = icerik.IndexOf('{');
        var son = icerik.LastIndexOf('}');
        if (bas < 0 || son <= bas) return (gecerli, 0);

        JsonDocument doc;
        try { doc = JsonDocument.Parse(icerik[bas..(son + 1)]); }
        catch (JsonException) { return (gecerli, 0); }

        using (doc)
        {
            if (!doc.RootElement.TryGetProperty("questions", out var dizi) || dizi.ValueKind != JsonValueKind.Array)
                return (gecerli, 0);

            foreach (var q in dizi.EnumerateArray())
            {
                try
                {
                    var metin = q.GetProperty("questionText").GetString() ?? "";
                    var secenekler = q.GetProperty("options").EnumerateArray().Select(o => o.GetString() ?? "").ToList();
                    var dogru = q.GetProperty("correctOptionIndex").GetInt32();
                    var aciklama = q.TryGetProperty("explanation", out var a) && a.ValueKind == JsonValueKind.String ? a.GetString() : null;

                    if (IngilizceGorunuyor(metin + " " + string.Join(" ", secenekler))) { elenen++; continue; }

                    var dto = new QuizQuestionGeneratedDto(metin, secenekler, dogru, aciklama);
                    if (dogrulayici.ValidateQuestion(dto, kaynakMetin).IsValid) gecerli.Add(dto);
                    else elenen++;
                }
                catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException or FormatException)
                {
                    elenen++;
                }
            }
        }
        return (gecerli, elenen);
    }
}
