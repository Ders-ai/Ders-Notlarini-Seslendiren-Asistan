using System.Net;
using System.Text.RegularExpressions;

namespace SesliAsistan.YapayZeka.Yedekler;

/// <summary>Piper SSML anlamaz; SSML'den düz metni çıkarır.</summary>
public static class SsmlMetin
{
    private static readonly Regex Etiket = new("<[^>]+>", RegexOptions.Compiled);
    private static readonly Regex Bosluk = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex Ara = new(@"<break[^>]*/>", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string DuzMetin(string ssmlVeyaMetin)
    {
        if (string.IsNullOrWhiteSpace(ssmlVeyaMetin)) return string.Empty;
        var s = Ara.Replace(ssmlVeyaMetin, ". ");
        s = Etiket.Replace(s, " ");
        s = WebUtility.HtmlDecode(s);
        s = Bosluk.Replace(s, " ").Trim();
        // "Başlık. . Metin" gibi çift noktaları sadeleştir
        s = Regex.Replace(s, @"\.\s*(\.\s*)+", ". ");
        return s.Trim();
    }
}
