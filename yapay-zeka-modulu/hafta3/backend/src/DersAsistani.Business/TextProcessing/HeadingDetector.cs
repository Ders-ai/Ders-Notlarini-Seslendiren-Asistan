using System.Globalization;
using System.Text.RegularExpressions;

namespace DersAsistani.Business.TextProcessing;

/// <summary>
/// Başlık tespiti için sezgisel kurallar.
/// <list type="bullet">
/// <item>Word: paragraf stil kimliği (Heading1, Türkçe Word'de "Balk1") → seviye.</item>
/// <item>PDF: stil bilgisi olmadığından "1.", "2.3", "3.1.2)" gibi numaralı satırlar → seviye.</item>
/// </list>
/// </summary>
public static partial class HeadingDetector
{
    /// <summary>Başlık sayılabilecek bir satırın en fazla uzunluğu (karakter).</summary>
    public const int MaxHeadingLength = 120;

    private const int MaxHeadingWords = 14;
    private const int MaxNumberSegments = 6;

    // "1. Giriş", "2.3 Yöntem", "3.1.2) Bulgular", "4 Sonuç" (numara + boşluk + büyük harf / rakam ile başlayan metin)
    [GeneratedRegex(@"^(?<num>\d{1,2}(?:\.\d{1,2}){0,5})(?:\.|\))?\s+(?<title>\p{Lu}.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex NumberedHeadingRegex();

    // Heading1, Heading 2, heading3, Balk1 (Türkçe Word), Başlık1, Baslik 2
    [GeneratedRegex(@"^(?:heading|balk|başlık|baslik)\s*(?<level>[1-9])$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HeadingStyleRegex();

    /// <summary>
    /// PDF satırı numaralı bir başlıksa seviyesini döndürür ("2.3 Yöntem" → 2), değilse null.
    /// Cümle gibi biten (nokta, virgül, iki nokta) veya çok uzun satırlar başlık sayılmaz.
    /// </summary>
    public static int? GetNumberedHeadingLevel(string line)
    {
        var text = line.Trim();
        if (text.Length is 0 or > MaxHeadingLength)
            return null;

        var match = NumberedHeadingRegex().Match(text);
        if (!match.Success)
            return null;

        var title = match.Groups["title"].Value.Trim();
        if (title.Length < 2 || title[^1] is '.' or ',' or ';' or ':')
            return null;
        if (title.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > MaxHeadingWords)
            return null;

        var segments = match.Groups["num"].Value.Split('.');
        if (segments.Length > MaxNumberSegments)
            return null;
        // "2024 Yılında ..." gibi yıl ile başlayan cümleleri elemek için ilk numara en fazla 2 hanelidir (regex);
        // "0. Bölüm" gibi sıfırla başlayanlar başlık sayılmaz.
        if (int.Parse(segments[0], CultureInfo.InvariantCulture) == 0)
            return null;

        return segments.Length;
    }

    /// <summary>Word paragraf stil kimliğinden başlık seviyesi ("Heading2" / "Balk2" → 2). Başlık değilse null.</summary>
    public static int? GetStyleHeadingLevel(string? styleId)
    {
        if (string.IsNullOrWhiteSpace(styleId))
            return null;

        var id = styleId.Trim();
        if (id.Equals("Title", StringComparison.OrdinalIgnoreCase) || id.Equals("KonuBal", StringComparison.OrdinalIgnoreCase))
            return 1;

        var match = HeadingStyleRegex().Match(id);
        return match.Success ? int.Parse(match.Groups["level"].Value, CultureInfo.InvariantCulture) : null;
    }

    /// <summary>Word anahat düzeyi (0 tabanlı, 9 = gövde metni) → başlık seviyesi.</summary>
    public static int? FromOutlineLevel(int? outlineLevel) =>
        outlineLevel is >= 0 and <= 8 ? outlineLevel + 1 : null;
}
