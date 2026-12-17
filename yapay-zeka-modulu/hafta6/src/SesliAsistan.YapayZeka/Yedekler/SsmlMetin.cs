using System.Net;
using System.Text.RegularExpressions;

namespace SesliAsistan.YapayZeka.Yedekler;

/// <summary>Piper SSML anlamaz; SSML'den düz metni çıkarır.</summary>
public static class SsmlMetin
{
    private static readonly Regex Etiket = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex Bosluk = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex Ara = new(@"<break[^>]*/>", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Slayt ve tablo metinlerinde nokta olmaz; Piper uzun metni hiç duraklamadan okur. Yalnızca bu kadar uzun,
    // noktasız kısımlarda yeni madde gibi başlayan satırların önüne nokta konur. Normal paragraflar değişmez.
    private const int EnAzDurakAraligi = 80;
    private static readonly Regex NoktasizUzun = new(@"[^.!?…]{400,}", RegexOptions.Compiled);
    private static readonly Regex MaddeBasi = new(@"(?<=[^\s:;,])[^\S\n]*\n\s*(?=[•\-–*]?\s*[A-ZÇĞİÖŞÜ0-9])", RegexOptions.Compiled);

    public static string DuzMetin(string ssmlVeyaMetin)
    {
        if (string.IsNullOrWhiteSpace(ssmlVeyaMetin)) return string.Empty;
        var s = Ara.Replace(ssmlVeyaMetin, ". ");
        s = Etiket.Replace(s, " ");
        s = WebUtility.HtmlDecode(s);
        s = NoktasizUzun.Replace(s, m => DurakEkle(m.Value));
        s = Bosluk.Replace(s, " ").Trim();
        // "Başlık. . Metin" gibi çift noktaları sadeleştir
        s = Regex.Replace(s, @"\.\s*(\.\s*)+", ". ");
        return s.Trim();
    }

    private static string DurakEkle(string metin)
    {
        var son = 0;
        return MaddeBasi.Replace(metin, m =>
        {
            if (m.Index - son < EnAzDurakAraligi) return " ";
            son = m.Index;
            return ". ";
        });
    }
}
