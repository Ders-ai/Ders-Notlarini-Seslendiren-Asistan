using System.Text.RegularExpressions;

namespace SesliAsistan.Degerlendirme;

/// <summary>
/// DefinitionMatcher'ın döndürdüğü tanımın nereden geldiğini sınıflandırır.
/// Matcher, hiçbir kalıp tutmadığında terimin geçtiği en uzun cümleyi döndürür (5. adım);
/// bu cümleler gerçek tanım olmayabileceği için tabloda ayrı gösterilir.
/// </summary>
public static class TanimKaynagi
{
    public const string Kalip = "kalip";
    public const string TerimCumlesi = "terim_gecen_cumle";
    public const string Yedek = "sabit_yedek";

    private static readonly Regex Kalipli = new(
        @"\bdenir\b|\badlandırılır\b|(?:dır|dir|dur|dür|tır|tir|tur|tür)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string Belirle(string terim, string? tanim, string metin)
    {
        if (tanim is null) return Yedek;
        // "Terim: tanım" kalıbı: tanım, satırda "terim:" sonrasından geliyorsa
        if (Regex.IsMatch(metin, $@"^{Regex.Escape(terim)}\s*:\s*{Regex.Escape(tanim.Trim())}",
                RegexOptions.IgnoreCase | RegexOptions.Multiline))
            return Kalip;
        return Kalipli.IsMatch(tanim) ? Kalip : TerimCumlesi;
    }
}
